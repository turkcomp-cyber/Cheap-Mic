using System;
using System.Collections.Generic;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace Overdrive {
internal class Endpoint {
    public string Name,Id,Adapter;
    internal Endpoint(string name,string id,string adapter){Name=name;Id=id;Adapter=adapter;}
    public Endpoint(MMDevice d){Name=d.FriendlyName;Id=d.ID;Adapter=d.DeviceFriendlyName??"";}
    public override string ToString(){return Name;}
}
internal class Routes {
    public List<Endpoint> Mics=new List<Endpoint>();
    public Endpoint Send, Receive;
    public string DefaultMic;
    static string Default(MMDeviceEnumerator e,DataFlow f){
        try{using(var d=e.GetDefaultAudioEndpoint(f,Role.Console))return d.ID;}catch{return "";}
    }
    public bool CablePresent;
    public bool Ready{get{return Send!=null && Receive!=null;}}
    Endpoint vbIn,vbOut,vacIn,vacOut;
    // Never join endpoints from different drivers, or two different VAC lines.
    internal void Add(Endpoint item,bool capture){
        string s=item.Name.ToLowerInvariant().Replace((char)160,' ');
        // Endpoint names are editable in Windows. Check the adapter separately.
        string adapter=System.Text.RegularExpressions.Regex.Replace(item.Adapter.Trim().ToLowerInvariant(),@"^\d+\s*-\s*","");
        bool vb=adapter=="vb-audio virtual cable";
        bool vac=adapter=="virtual audio cable";
        if(vb || vac)CablePresent=true;
        if(vb){
            if(capture)vbOut=item;
            else if(!s.Contains("16ch") && !s.Contains("16 ch"))vbIn=item;
        }else if(vac){
            if(System.Text.RegularExpressions.Regex.IsMatch(s,@"(?<!\d)1\s*\((?:\d+\s*-\s*)?virtual audio cable")){
                if(capture)vacOut=item;else vacIn=item;
            }
        }else if(capture)Mics.Add(item);
        if(vbIn!=null && vbOut!=null){Send=vbIn;Receive=vbOut;}
        else if(vacIn!=null && vacOut!=null){Send=vacIn;Receive=vacOut;}
    }
    internal Routes(bool empty){}
    public Routes(){
        using(var e=new MMDeviceEnumerator()){
            DefaultMic=Default(e,DataFlow.Capture);
            foreach(var dev in e.EnumerateAudioEndPoints(DataFlow.All,DeviceState.Disabled|DeviceState.Unplugged)){
                using(dev){
                    string adapter=dev.DeviceFriendlyName??"";
                    if(adapter.EndsWith("Virtual Audio Cable",StringComparison.OrdinalIgnoreCase) ||
                       adapter.EndsWith("VB-Audio Virtual Cable",StringComparison.OrdinalIgnoreCase))CablePresent=true;
                }
            }
            foreach(var dev in e.EnumerateAudioEndPoints(DataFlow.All,DeviceState.Active)){
                using(dev)Add(new Endpoint(dev),dev.DataFlow==DataFlow.Capture);
            }
        }
    }
    public static Endpoint Choose(List<Endpoint> candidates,string saved,string preferred){
        Endpoint item=candidates.Find(d=>d.Id==saved); if(item!=null)return item;
        List<Endpoint> physical=candidates.FindAll(d=>!d.Name.ToLowerInvariant().Contains("voicemod") && !d.Name.ToLowerInvariant().Contains("steam streaming"));
        if(physical.Count==0)physical=candidates;
        return physical.Find(d=>d.Id==preferred)??(physical.Count>0?physical[0]:null);
    }
}
// Keep the stream close to 20 ms of queued voice even when USB and virtual
// devices have independent clocks. Return zeros if a device stops delivering.
internal sealed class VoiceQueue:IWaveProvider {
    readonly WaveFormat fmt=WaveFormat.CreateIeeeFloatWaveFormat(48000,2);
    public WaveFormat WaveFormat{get{return fmt;}}
    readonly float[] ring=new float[16384];
    int read,count;
    double fraction;
    bool primed;
    bool closed;
    internal void Close(){
        lock(ring){closed=true;Array.Clear(ring,0,ring.Length);read=count=0;fraction=0;primed=false;}
    }
    public void Write(float[] block,int n) {
        lock(ring){
            if(closed)return;
            for(int i=0;i<n;i++){
                ring[(read+count)&16383]=block[i];
                if(count==16384)read=(read+1)&16383;else ++count;
            }
            if(count>4800){read=(read+count-1440)&16383;count=1440;fraction=0;}
        }
    }
    public int Read(byte[] buffer,int offset,int length){
        lock(ring){
            if(!primed && count>=Math.Max(1440,length/8+16))primed=true;
            double step=1+Math.Max(-.004,Math.Min(.004,(count-1440)*.0000015));
            int end=offset+length;
            while(primed && offset+8<=end && count>2){
                float s=(float)(ring[read]*(1-fraction)+ring[(read+1)&16383]*fraction);
                FloatBytes.Write(buffer,offset,s);FloatBytes.Write(buffer,offset+4,s);
                offset+=8;fraction+=step;int skip=(int)fraction;fraction-=skip;
                read=(read+skip)&16383;count-=skip;
            }
            if(offset<end){Array.Clear(buffer,offset,end-offset);primed=false;fraction=0;}
            return length;
        }
    }
}
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
internal struct FloatBytes {
    [System.Runtime.InteropServices.FieldOffset(0)] public float Value;
    [System.Runtime.InteropServices.FieldOffset(0)] public byte B0;
    [System.Runtime.InteropServices.FieldOffset(1)] public byte B1;
    [System.Runtime.InteropServices.FieldOffset(2)] public byte B2;
    [System.Runtime.InteropServices.FieldOffset(3)] public byte B3;
    public static void Write(byte[] dst,int i,float x){
        var v=new FloatBytes{Value=x}; dst[i]=v.B0;dst[i+1]=v.B1;dst[i+2]=v.B2;dst[i+3]=v.B3;
    }
}
internal sealed class AudioLink:IDisposable {
    public volatile Patch Settings;
    public volatile string Error;
    public volatile int LastData;
    public volatile float Peak,Heat;
    readonly Processor dsp=new Processor();
    readonly VoiceQueue queue=new VoiceQueue();
    readonly float[] part=new float[480];
    WasapiCapture cap;
    WasapiOut output;
    volatile bool closing;
    public AudioLink(Patch p){Settings=p;LastData=Environment.TickCount;}
    public void Report(Processor d){Peak=Math.Max(Peak,d.Output);Heat=Math.Max(Heat,d.Overload);}
    static WasapiOut Open(Endpoint endpoint,IWaveProvider source){
        using(var devices=new MMDeviceEnumerator())
        using(var d=devices.GetDevice(endpoint.Id)){
            if(d.DataFlow!=DataFlow.Render || d.State!=DeviceState.Active ||
               d.DeviceFriendlyName!=endpoint.Adapter || d.FriendlyName!=endpoint.Name)
                throw new InvalidOperationException("Virtual output disconnected. Refresh the device list.");
            var result=new WasapiOut(d,AudioClientShareMode.Shared,true,30);
            try{result.Init(source);return result;}catch{result.Dispose();throw;}
        }
    }
    public void Start(Endpoint input,Endpoint cable){
        if(input==null || cable==null)throw new InvalidOperationException("Select a microphone and enable a virtual input.");
        output=Open(cable,queue);
        output.PlaybackStopped+=(s,e)=>{if(!closing)Error="Virtual output disconnected. Refresh the device list.";};
        output.Play();
        using(var devices=new MMDeviceEnumerator())
        using(var d=devices.GetDevice(input.Id)){
            if(d.DataFlow!=DataFlow.Capture || d.State!=DeviceState.Active ||
               d.DeviceFriendlyName!=input.Adapter || d.FriendlyName!=input.Name)
                throw new InvalidOperationException("Microphone disconnected or unavailable.");
            cap=new WasapiCapture(d,true,30);
            cap.WaveFormat=WaveFormat.CreateIeeeFloatWaveFormat(48000,1);
            cap.DataAvailable+=Capture;
            cap.RecordingStopped+=(s,e)=>{if(!closing && cap==s)Error="Microphone disconnected or unavailable.";};
            cap.StartRecording();
        }
    }
    // Synchronize with Stop, including a callback already in flight at session lock.
    readonly object captureGate=new object();
    internal void Capture(object sender,WaveInEventArgs e){
        lock(captureGate){
            if(closing)return;
            LastData=Environment.TickCount;
            try{
                for(int pos=0;!closing && pos<e.BytesRecorded;pos+=part.Length*4){
                    int n=Math.Min((e.BytesRecorded-pos)/4,part.Length);
                    Buffer.BlockCopy(e.Buffer,pos,part,0,n*4);
                    dsp.Run(part,n,Settings);
                    Report(dsp);
                    queue.Write(part,n);
                }
            }finally{Array.Clear(part,0,part.Length);}
        }
    }
    internal void Silence(){
        closing=true;
        queue.Close();
        lock(captureGate){
            Array.Clear(part,0,part.Length);
            dsp.ClearHistory();
            Peak=Heat=0;
        }
    }
    public void Dispose(){
        Silence();
        if(cap!=null){cap.DataAvailable-=Capture;try{cap.Dispose();}catch{}cap=null;}
        if(output!=null){try{output.Dispose();}catch{}output=null;}
    }
}
}

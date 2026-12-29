using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Overdrive;

// No UAC, driver changes, mic capture or audio playback. Run in a disposable build directory.
class SafetyTests {
    static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static void CheckRoutes(){
        var r=new Routes(true);
        string vb="VB-Audio Virtual Cable",vac="Virtual Audio Cable";
        r.Add(new Endpoint("CABLE Input (VB-Audio Virtual Cable)","speaker","Sound Card"),false);
        r.Add(new Endpoint("CABLE Output (VB-Audio Virtual Cable)","c",vb),true);
        r.Add(new Endpoint("CABLE In 16ch (VB-Audio Virtual Cable)","16",vb),false);
        r.Add(new Endpoint("Line 1 (Virtual Audio Cable)","send",vac),false);
        r.Add(new Endpoint("Line 11 (Virtual Audio Cable)","wrong",vac),true);
        Assert(!r.Ready,"Mismatched endpoints");
        r.Add(new Endpoint("Line 1 (Virtual Audio Cable)","recv",vac),true);
        Assert(r.Send.Id=="send" && r.Receive.Id=="recv","VAC pairing");
        r.Add(new Endpoint("CABLE Input (VB-Audio Virtual Cable)","input",vb),false);
        Assert(r.Ready && r.Send.Id=="input" && r.Receive.Id=="c","VB pairing");
        Console.WriteLine("PASS routing, renamed speakers, wrong line and 16ch exclusion");
    }
    static void CheckAudio(){
        var samples=new float[480];
        var proc=new Processor();
        var q=new VoiceQueue();
        var scratch=new byte[3840];
        for(int i=0;i<300;i++){
            for(int j=0;j<samples.Length;j++)samples[j]=(float)Math.Sin(j*.02)*3;
            samples[2]=float.NaN;samples[3]=float.PositiveInfinity;
            proc.Run(samples,samples.Length,new Patch(99,99,12,100,i>80));
            Assert(samples.All(x=>Math.Abs(x)<=.681f),"Output out of bounds");
            q.Write(samples,samples.Length);
        }
        q.Read(scratch,0,scratch.Length);
        Assert(scratch.Any(b=>b!=0),"No output");
        q.Close();q.Write(samples,samples.Length);q.Read(scratch,0,scratch.Length);
        Assert(scratch.All(b=>b==0),"Audio after stop");
        Console.WriteLine("PASS synthetic signal, invalid samples, peak limit and silence after stop");
    }
    static void CheckStop(){
        var p=new Patch(66,76,0,72,true);
        var signal=Enumerable.Range(0,4800).Select(i=>(float)Math.Sin(i*.04)).ToArray();
        var bytes=new byte[signal.Length*4];
        Buffer.BlockCopy(signal,0,bytes,0,bytes.Length);
        var block=new NAudio.Wave.WaveInEventArgs(bytes,bytes.Length);
        using(var link=new AudioLink(p)){
            link.Capture(null,block);
            Assert(link.Peak>0,"Synthetic callback");
            var field=typeof(AudioLink).GetField("part",BindingFlags.NonPublic|BindingFlags.Instance);
            var work=(float[])field.GetValue(link);
            Assert(work.All(x=>x==0),"Temporary voice buffer");
            var callback=System.Threading.Tasks.Task.Run(delegate{
                for(int i=0;i<8;i++)link.Capture(null,block);
            });
            link.Silence();
            Assert(callback.Wait(5000),"Stop timeout");
            link.Capture(null,block);
            Assert(link.Peak==0 && link.Heat==0 && work.All(x=>x==0),"Late callback");
        }
        var processor=new Processor();
        var first=(float[])signal.Clone();
        processor.Run(first,first.Length,p);
        processor.ClearHistory();
        Assert(processor.Output==0 && processor.Overload==0,"Meter reset");
        processor.Run(signal,signal.Length,p);
        Assert(first.SequenceEqual(signal),"Filter history retained");
        Console.WriteLine("PASS audio buffer cleanup, late callback and filter reset");
    }
    static void CheckIsolation(){
        var routes=new Routes(true);
        routes.Add(new Endpoint("USB microphone","mic","USB"),true);
        routes.Add(new Endpoint("Speakers","speakers","Realtek"),false);
        Assert(!routes.Ready && routes.Send==null && routes.Receive==null,"Output fallback");
        Assert(CableDownload.Allowed(routes,false),"No offer on missing cable");
        Assert(!CableDownload.Allowed(routes,true) && !CableDownload.Allowed(null,false),"Invalid state");
        routes.Add(new Endpoint("Line 1 (Virtual Audio Cable)","only","Virtual Audio Cable"),false);
        Assert(!CableDownload.Allowed(routes,false),"Cable partly available");
        var root=Assembly.GetExecutingAssembly();
        var search=root.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
        Assert(search!=null && search.Paths==DllImportSearchPath.System32,"Native library search path");
        Assert(root.GetType("Overdrive.Package")==null && root.GetType("Overdrive.DriverSetup")==null,"Driver installation code");
        Assert(!root.GetManifestResourceNames().Any(n=>n.EndsWith(".zip") || n.EndsWith(".sys") || n.EndsWith(".exe")),"Driver payload");
        foreach(var f in new[]{"App.cs","Audio.cs","Dsp.cs","Main.xaml"})
            foreach(string token in new[]{"Process.Start","ProcessStartInfo","runas","setup64","DriverSetup","ZipArchive","Microsoft.Win32.Registry","WebClient","HttpClient","System.Net"})
                Assert(File.ReadAllText(f).IndexOf(token,StringComparison.OrdinalIgnoreCase)<0,f+" contains "+token);
        foreach(string token in new[]{"Process.Start","ProcessStartInfo","runas","setup64","ZipArchive","ExtractToDirectory"})
            Assert(File.ReadAllText("CableDownload.cs").IndexOf(token,StringComparison.OrdinalIgnoreCase)<0,"Unexpected installer");
        var bad=new byte[1385091];
        try{CableDownload.Save(new MemoryStream(bad),"invalid.zip",System.Threading.CancellationToken.None,null).GetAwaiter().GetResult();throw new Exception("Invalid file accepted");}
        catch(InvalidDataException){}
        try{CableDownload.Save(new MemoryStream(bad),"cancel.zip",new System.Threading.CancellationToken(true),null).GetAwaiter().GetResult();throw new Exception("Cancel ignored");}
        catch(OperationCanceledException){}
        routes.Add(new Endpoint("Line 1 (Virtual Audio Cable)","recv","Virtual Audio Cable"),true);
        Assert(routes.Ready && !CableDownload.Allowed(routes,false),"Duplicate cable prompt");
        Console.WriteLine("PASS missing cable, partial cable, invalid archive and cancellation");
        Console.WriteLine("PASS no driver launcher, package, or physical output fallback");
        var devices=new Routes();
        Console.WriteLine("Existing compatible endpoint pair: "+devices.Ready);
    }
    [STAThread] static void Main(){
        try{
            CheckIsolation();CheckRoutes();CheckAudio();CheckStop();
            foreach(string name in new[]{"Main.xaml"}){
                using(var f=File.OpenRead(name)){
                    var win=(Window)System.Windows.Markup.XamlReader.Load(f);
                    Assert(win.FindName("Start") is Button && win.FindName("Mic") is Button,"XAML");
                    var gate=(FrameworkElement)win.FindName("Gate");
                    var mixer=(FrameworkElement)win.FindName("Mixer");
                    foreach(bool partial in new[]{false,true}){
                        PanelUI.SetGate(win,false,partial);
                        Assert(gate.Visibility==Visibility.Visible && mixer.Visibility==Visibility.Collapsed,"Cable gate");
                    }
                    PanelUI.SetGate(win,true,true);
                    Assert(gate.Visibility==Visibility.Collapsed && mixer.Visibility==Visibility.Visible,"Cable ready");
                    Console.WriteLine("PASS required cable UI");
                    win.Close();
                }
            }
            Console.WriteLine("PASS EN UI source");
        }catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
    }
}

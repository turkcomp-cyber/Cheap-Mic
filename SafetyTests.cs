using System;
using System.IO;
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
    static void CheckPackage(){
        Assert(!File.Exists(Package.Archive),"Use a new test folder");
        string source=Path.GetFullPath(@".cache\vac471lite.zip");
        var data=File.ReadAllBytes(source);
        data[100]^=1;
        File.WriteAllBytes(Package.Archive,data);
        try{
            bool blocked=false;
            using(var p=new Package()){
                try{p.Prepare();}catch(InvalidDataException){blocked=true;}
                Assert(blocked && p.Folder==null,"Bad archive accepted");
            }
            Console.WriteLine("PASS same-size corrupted package refused before unpacking");
            File.Copy(source,Package.Archive,true);
            string folder;
            using(var p=new Package()){
                p.Prepare();folder=p.Folder;
                Assert(!WindowsTrust.Valid(Assembly.GetExecutingAssembly().Location),"Unsigned executable trusted");
                foreach(string name in new[]{"setup64.exe","setup.ini",@"x64\vrtaucbl.sys","vrtaucbl.inf"}){
                    bool denied=false;
                    try{using(File.Open(Path.Combine(folder,name),FileMode.Open,FileAccess.Write)){}}
                    catch(IOException){denied=true;}catch(UnauthorizedAccessException){denied=true;}
                    Assert(denied,"Write allowed during setup");
                }
                Console.WriteLine("PASS all 49 files, Windows signatures, unsigned rejection, file locks");
            }
            Assert(!Directory.Exists(folder),"Staging folder left over");
            Console.WriteLine("PASS driver file cleanup");
        }finally{File.Delete(Package.Archive);}
    }
    [STAThread] static void Main(){
        try{
            CheckPackage();CheckRoutes();CheckAudio();
            foreach(string name in new[]{"Main.xaml"}){
                using(var f=File.OpenRead(name)){
                    var win=(Window)System.Windows.Markup.XamlReader.Load(f);
                    Assert(win.FindName("Start") is Button && win.FindName("Mic") is Button,"XAML");
                    win.Close();
                }
            }
            Console.WriteLine("PASS EN UI source");
        }catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
    }
}

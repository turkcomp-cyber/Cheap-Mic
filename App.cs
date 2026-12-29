using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Collections.Generic;
[assembly: AssemblyTitle("Cheap Mic")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: AssemblyVersion("2.5.0.0")]
namespace Overdrive {
class Boot {
    internal static Stream Asset(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    static Assembly Load(object sender,ResolveEventArgs args) {
        string name=new AssemblyName(args.Name).Name;
        if(name!="NAudio.Core" && name!="NAudio.Wasapi")return null;
        using(Stream f=Asset(name+".dll")){
            byte[] b=new byte[f.Length];int n=0;
            while(n<b.Length){int k=f.Read(b,n,b.Length-n);if(k==0)throw new EndOfStreamException();n+=k;}
            return Assembly.Load(b);
        }
    }
    [STAThread] static void Main(string[] args) {
        if(new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
           .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)){
            if(args.Length==0)MessageBox.Show("Run the app as a standard user without administrator rights.","Cheap Mic");
            Environment.ExitCode=4;return;
        }
        AppDomain.CurrentDomain.AssemblyResolve+=Load;

        if(args.Length!=0){Environment.ExitCode=2;return;}
        bool created;
        using(var mutex=new Mutex(true,"Local\\PeregruzMic_48_10",out created)){
            if(!created){MessageBox.Show("Cheap Mic is already running. Close its window before starting this version.","Cheap Mic");return;}
            try{Run();}catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Cheap Mic");}
        }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(){
        var app=new Application();var panel=new PanelUI();
        app.Run(panel.Win);
    }
}
class PanelUI {
    public Window Win;
    Button B(string n){return (Button)Win.FindName(n);}
    TextBlock T(string n){return (TextBlock)Win.FindName(n);}
    Slider S(string n){return (Slider)Win.FindName(n);}
    static Brush Paint(string color){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(color);b.Freeze();return b;}
    readonly Brush accent=Paint("#FF7057"),gray=Paint("#292A2F"),dark=Paint("#1B1110"),white=Paint("#F3F3F4"),mint=Paint("#86DFC3"),muted=Paint("#B6B6BE"),pink=Paint("#FFAC99");
    readonly Brush[] palette={Paint("#9D5146"),Paint("#FF7057"),Paint("#FFC3AD"),Paint("#88D6C0"),Paint("#48494E")};
    readonly Rectangle[] bars=new Rectangle[73];
    Routes devices;
    Endpoint mic;
    volatile AudioLink link;
    bool effect=true,hotkey,updating;
    bool Live {get{return link!=null;}}
    double peak;
    IntPtr handle;
    string micID="";
    readonly string config=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CheapMic","settings.txt");
    DispatcherTimer timer=new DispatcherTimer();
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int val,int size);
    public PanelUI(){
        using(var file=Boot.Asset("Main.xaml"))Win=(Window)XamlReader.Load(file);
        double ratio=Math.Min(1,Math.Min((SystemParameters.WorkArea.Height-12)/743,(SystemParameters.WorkArea.Width-12)/808));
        Win.Width=792*ratio+16; Win.Height=703*ratio+40;
        var c=(Canvas)Win.FindName("Wave");
        for(int i=0;i<bars.Length;i++){
            var r=bars[i]=new Rectangle{Width=3,RadiusX=1.5,RadiusY=1.5};
            Canvas.SetLeft(r,i*5);c.Children.Add(r);
        }
        Preset(66,76);S("Vol").Value=72;
        try{
            string[] lines=new string[0];
            if(File.Exists(config))using(var input=File.OpenRead(config)){
                if(input.Length>4096)throw new InvalidDataException();
                using(var reader=new StreamReader(input))
                    lines=reader.ReadToEnd().Replace("\r","").Split('\n');
            }
            if(lines.Length>=6){
                S("Drive").Value=int.Parse(lines[0]); S("Dirt").Value=int.Parse(lines[1]);
                S("Trim").Value=int.Parse(lines[2]); S("Vol").Value=int.Parse(lines[3]);
                effect=lines[4]=="1";micID=lines[5];
            }
        }catch{}
        foreach(string n in new[]{"Drive","Dirt","Trim","Vol"})S(n).ValueChanged+=delegate{if(!updating)UpdatePatch();};
        B("Light").Click+=delegate{Preset(32,28);};
        B("Bad").Click+=delegate{Preset(66,76);};
        B("Extreme").Click+=delegate{Preset(99,99);};
        B("Reset").Click+=delegate{S("Trim").Value=0;S("Vol").Value=72;Preset(66,76);};
        B("Switch").Click+=delegate{Toggle();};
        B("Refresh").Click+=delegate{Scan();};
        B("RetryCable").Click+=delegate{Scan();};
        B("ExitApp").Click+=delegate{Win.Close();};
        B("Start").Click+=delegate{if(download!=null){download.Cancel();return;}if(Live)Stop("Microphone stopped.");
            else if(!CableOk){Scan();if(CableDownload.Allowed(devices,Live))OfferCable();}
            else Begin();};
        B("Mic").Click+=delegate{SelectMic();};
        B("Help").Click+=delegate{Help();};
        Win.SourceInitialized+=delegate{
            handle=new WindowInteropHelper(Win).Handle;
            int v=1;try{DwmSetWindowAttribute(handle,20,ref v,4);}catch{}
            HwndSource.FromHwnd(handle).AddHook(Hook);
            hotkey=RegisterHotKey(handle,85,0x4003,0x42);
            if(!hotkey)T("Shortcut").Text="Shortcut in use";
        };
        Microsoft.Win32.SystemEvents.SessionSwitch+=OnSession;
        Microsoft.Win32.SystemEvents.PowerModeChanged+=OnPower;
        Win.Closed+=delegate{
            Microsoft.Win32.SystemEvents.SessionSwitch-=OnSession;
            Microsoft.Win32.SystemEvents.PowerModeChanged-=OnPower;
        };
        Win.Closed+=delegate{timer.Stop();if(hotkey)UnregisterHotKey(handle,85);if(link!=null)link.Dispose();Save();};
        timer.Interval=TimeSpan.FromMilliseconds(33);timer.Tick+=delegate{Tick();};

        Win.Closed+=delegate{closed=true;if(download!=null)download.Cancel();};
        Win.ContentRendered+=FirstRender;
        Win.Activated+=delegate{
            if(shown && !closed && !Live && !CableOk && !promptOpen && download==null)Scan();
        };
        Scan();UpdatePatch();timer.Start();
    }
    bool shown,promptOpen;
    void FirstRender(object sender,EventArgs args){
        Win.ContentRendered-=FirstRender;
        shown=true;
        if(CableDownload.Allowed(devices,Live))OfferCable();
    }
    void StopForPrivacy(){
        var active=link;
        if(active==null)return;
        active.Silence();
        if(!Win.Dispatcher.HasShutdownStarted)Win.Dispatcher.BeginInvoke(new Action(delegate{
            if(link==active)Stop("Transmission stopped. Start the microphone again to resume.");
        }));
    }
    void OnSession(object sender,Microsoft.Win32.SessionSwitchEventArgs args){
        if(args.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock ||
           args.Reason==Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect ||
           args.Reason==Microsoft.Win32.SessionSwitchReason.RemoteDisconnect)StopForPrivacy();
    }
    void OnPower(object sender,Microsoft.Win32.PowerModeChangedEventArgs args){
        if(args.Mode==Microsoft.Win32.PowerModes.Suspend || args.Mode==Microsoft.Win32.PowerModes.Resume)StopForPrivacy();
    }
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x312 && wp.ToInt32()==85){Toggle();handled=true;}return IntPtr.Zero;
    }
    void Save(){
        try{Directory.CreateDirectory(System.IO.Path.GetDirectoryName(config));
            string temp=config+"."+Guid.NewGuid().ToString("N");
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(f))
                foreach(string line in new[]{S("Drive").Value.ToString(),S("Dirt").Value.ToString(),S("Trim").Value.ToString(),S("Vol").Value.ToString(),effect?"1":"0",micID,""})writer.WriteLine(line);
            try{if(File.Exists(config))File.Replace(temp,config,null);else File.Move(temp,config);}
            finally{File.Delete(temp);}
        }catch{}
    }
    void Toggle(){effect=!effect;UpdatePatch();}
    void Preset(int drive,int dirt){updating=true;effect=true;S("Drive").Value=drive;S("Dirt").Value=dirt;updating=false;UpdatePatch();}
    Patch Current(){return new Patch((int)S("Drive").Value,(int)S("Dirt").Value,(int)S("Trim").Value,(int)S("Vol").Value,effect);}
    void UpdatePatch(){
        if(link!=null)link.Settings=Current();
        foreach(string n in new[]{"Drive","Dirt","Vol"})T(n+"Val").Text=S(n).Value+" %";
        T("TrimVal").Text=S("Trim").Value.ToString("+0;-0;0")+" dB";
        foreach(string n in new[]{"Light","Bad","Extreme"}){
            int d=n=="Light"?32:n=="Bad"?66:99;
            bool chosen=S("Drive").Value==d && S("Dirt").Value==(d==32?28:d==66?76:99);
            B(n).Background=chosen?Paint("#59342D"):gray;B(n).Foreground=chosen?pink:white;
        }
        T("EffectState").Text=effect?"On":"Off";
        T("EffectState").Foreground=effect?pink:muted;
        ((Border)Win.FindName("Hero")).Background=effect?Paint("#38231F"):Paint("#202727");
        ((Border)Win.FindName("Rail")).Background=effect?accent:muted;
        ((Ellipse)Win.FindName("Knob")).HorizontalAlignment=effect?HorizontalAlignment.Right:HorizontalAlignment.Left;
        if(!Live)IdleWave();
        if(Live)Hint(effect?"The effect is live. You can minimize this window.":"Your unprocessed voice is live. Click Stop to end transmission.");
    }
    void IdleWave(){
        for(int i=0;i<bars.Length;i++){
            double x=i-36;
            double shape=Math.Exp(-x*x/69)+.57*Math.Exp(-(x+17)*(x+17)/36)+.65*Math.Exp(-(x-18)*(x-18)/47);
            Bar(i,3+47*shape*(.28+.72*Math.Abs(Math.Cos(.83*i))),effect?palette[0]:palette[4]);
        }
        T("Db").Text="−∞ dB";T("MeterName").Text="Output level";
    }
    void Bar(int i,double h,Brush brush){bars[i].Height=h;Canvas.SetTop(bars[i],26-h*.5);bars[i].Fill=brush;}
    void Hint(string msg,bool error=false){T("Hint").Text=msg;T("Hint").ToolTip=msg;T("Hint").Foreground=error?pink:muted;}
    bool CableOk{get{return devices!=null && devices.Send!=null && devices.Receive!=null;}}
    void Scan(){
        try{
            devices=new Routes();
            mic=Routes.Choose(devices.Mics,micID,devices.DefaultMic);
            if(micID!="" && mic!=null && mic.Id!=micID)mic=null;
            ReadyHint();
        }catch(Exception e){devices=null;mic=null;Hint("Could not list audio devices. "+e.Message,true);}
        Controls();
    }
    void ReadyHint(){
        if(mic==null && CableOk)Hint("Select a working microphone and check microphone access in Windows.",true);
        else if(CableDownload.Allowed(devices,Live))Hint("Download VAC Lite or enable a compatible cable.",true);
        else if(!CableOk)Hint("Enable an existing VB-CABLE or VAC Line 1, then refresh the devices.",true);
        else Hint("Start the microphone, then choose the input shown above in your call settings.");
    }
    internal static void SetGate(Window window,bool ready,bool partial){
        ((FrameworkElement)window.FindName("Mixer")).Visibility=ready?Visibility.Visible:Visibility.Collapsed;
        ((FrameworkElement)window.FindName("Gate")).Visibility=ready?Visibility.Collapsed:Visibility.Visible;
        ((TextBlock)window.FindName("GateInfo")).Text=partial?
            "A cable is already installed. Enable both its playback and recording devices in Windows, then click Check connection.":
            "1. Confirm the download of VAC Lite from software.muzychenko.net.\n2. Extract the ZIP in Downloads and install the driver separately.\n3. Return to Cheap Mic. We will check the connection automatically.";
    }
    void Controls(){
        SetGate(Win,CableOk,devices!=null && devices.CablePresent);
        B("RetryCable").IsEnabled=download==null;

        T("MicName").Text=mic!=null?mic.Name:"Select a microphone";
        T("CableName").Text=CableOk?devices.Receive.Name:"No virtual microphone found";
        T("CableName").ToolTip=T("CableName").Text;T("CableName").Foreground=CableOk?mint:pink;
        B("Mic").IsEnabled=!Live && devices!=null;
        B("Refresh").IsEnabled=!Live;
        B("Start").IsEnabled=Live || !CableOk || mic!=null;
        B("Start").Content=Live?"Stop":CableOk?"Start microphone":CableDownload.Allowed(devices,Live)?"Download virtual cable":"Check connection";
        B("Start").Background=Live?mint:accent;
        T("State").Text=Live?"Live":"Stopped";
        ((Ellipse)Win.FindName("Lamp")).Fill=Live?mint:muted;
        Win.Title="Cheap Mic 2.5  •  "+T("State").Text;
    }
    void SelectMic(){
        var target=B("Mic");
        var menu=new ContextMenu{PlacementTarget=target,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,MinWidth=target.ActualWidth,FontSize=14};
        foreach(var d in devices.Mics){
            var item=new MenuItem{Header=d.Name,IsChecked=d==mic,Padding=new Thickness(7)};
            item.Click+=delegate{
                mic=d;micID=d.Id;Controls();Save();ReadyHint();
            };
            menu.Items.Add(item);
        }
        if(menu.Items.Count==0){Hint("No devices found. Connect a microphone and refresh the list.",true);return;}
        menu.IsOpen=true;
    }
    void Begin(){
        try{
            var active=new Routes();
            if(!CableOk || mic==null || !active.Mics.Exists(m=>m.Id==mic.Id && m.Name==mic.Name)
              || !active.Ready || active.Send.Id!=devices.Send.Id || active.Receive.Id!=devices.Receive.Id){
                Scan();Hint("Devices changed. Check your selection and start the microphone again.",true);return;
            }
            micID=mic.Id;
            Save();peak=0;link=new AudioLink(Current());
            link.Start(mic,devices.Send);
            Controls();UpdatePatch();
            for(int i=0;i<bars.Length;i++)Bar(i,3,palette[4]);
        }catch(Exception e){Stop("Check microphone access and your selected devices. "+e.GetBaseException().Message,true);}
    }
    void Stop(string msg,bool error=false){
        if(link!=null){link.Dispose();link=null;}
        Controls();IdleWave();Hint(msg,error);
    }
    void Tick(){
        if(link==null)return;
        if(link.Error!=null){var error=link.Error;Stop(error,true);Scan();Hint(error,true);return;}
        if(unchecked(Environment.TickCount-link.LastData)>3500){Stop("No microphone signal. Refresh the device list.",true);return;}
        double now=link.Peak,heat=link.Heat;link.Peak=link.Heat=0;
        peak=Math.Max(now,peak*.88);
        double db=20*Math.Log10(Math.Max(peak,.00001));
        T("Db").Text=db< -65?"−∞ dB":db.ToString("0.0")+" dB";
        T("MeterName").Text=heat>.65 && effect?"Overload":"Output level";
        for(int i=0;i<bars.Length-1;i++)Bar(i,bars[i+1].Height,bars[i+1].Fill);
        Bar(bars.Length-1,3+48*Math.Min(1,Math.Pow(now,.55)),now<.002?palette[4]:!effect?palette[3]:heat>.65?palette[2]:palette[1]);
    }
    CancellationTokenSource download;
    bool closed;
    void OfferCable(){
        if(promptOpen)return;
        promptOpen=true;
        try{ConfirmCable();}finally{promptOpen=false;}
    }
    void ConfirmCable(){
        if(closed || Live || download!=null || devices==null || CableOk)return;
        if(!CableDownload.Allowed(devices,Live)){
            ExplainCable();
            return;
        }
        try{
            string path=System.IO.Path.GetFullPath(CableDownload.Destination());
            if(File.Exists(path)){
                if(!CableDownload.Present(path))throw new InvalidDataException();
                Hint("VAC Lite is already in Downloads. Install the driver separately.");
                SavedCable(path);
                return;
            }
            string warning="Cheap Mic needs a virtual audio cable to work.\nDownload Virtual Audio Cable Lite 4.71 (ZIP, 1.32 MB)?\n\n"+
                CableDownload.Url+"\n\n"+path+"\n\n"+
                "This third-party audio driver is for private home use without income generation. The download starts if you agree. Installation is manual. The microphone will stay off.";
            if(MessageBox.Show(Win,warning,"Virtual cable download",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){
                Hint("A cable is required to start the microphone.");return;
            }
            Scan();
            if(!closed && CableDownload.Allowed(devices,Live))DownloadCable(path);
        }catch(InvalidDataException){Hint("The existing vac471lite.zip failed verification. Do not open it.",true);}
        catch(Exception){Hint("Check access to your Windows Downloads folder.",true);}
    }
    async void DownloadCable(string path){
        var current=download=new CancellationTokenSource();
        B("Start").Content="Cancel download";
        B("RetryCable").IsEnabled=B("Refresh").IsEnabled=B("Mic").IsEnabled=B("Help").IsEnabled=false;
        Hint("Downloading the VAC Lite virtual cable…");
        var progress=new Progress<int>(delegate(int p){
            if(!closed && download==current && !current.IsCancellationRequested)
                Hint("Downloading the VAC Lite virtual cable… "+p+" %");
        });
        try{
            await CableDownload.Fetch(path,current.Token,progress);
            if(!closed){Hint("ZIP verified and saved to Downloads.");SavedCable(path);}
        }catch(Exception e){
            if(!closed){
                if(current.IsCancellationRequested)Hint("A cable is required to start the microphone.");
                else if(e is InvalidDataException)Hint("Verification failed. No file saved.",true);
                else Hint("Download failed. Check your network and Downloads folder.",true);
            }
        }finally{
            download=null;current.Dispose();
            if(!closed){B("Help").IsEnabled=true;Controls();}
        }
    }
    void SavedCable(string path){
        MessageBox.Show(Win,"The ZIP was verified with SHA-256 and saved.\n\n"+path+
            "\n\nExtract the ZIP and install VAC Lite separately. Then return to Cheap Mic or click Check connection. Your microphone will stay off until you start it.",
            "Virtual cable",MessageBoxButton.OK,MessageBoxImage.Information);
    }

    const string CableInfo="This version never installs drivers. Enable both ends of an existing VB-CABLE or VAC Line 1 in Windows Sound settings, then refresh the device list. Without a compatible input, the microphone stays off.";
    void ExplainCable(){
        MessageBox.Show(Win,CableInfo,"Virtual microphone",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    void Help(){
        if(!CableOk){ExplainCable();return;}
        string name=devices.Receive.Name;
        MessageBox.Show(Win,
            "1. Select your microphone and a preset. Click Start microphone. You can minimize the window.\n\n"+
            "2. Open Voice and Video in Discord or the audio settings in your calling app. Select this input device\n\n"+name+"\n\n"+
            "3. Keep your headphones as the output. If the crackle disappears, try disabling noise suppression.\n\n"+
            "Ctrl + Alt + B toggles the effect. Click Stop to end transmission.\n\n"+
            CableInfo,
            "Microphone setup",MessageBoxButton.OK,MessageBoxImage.Information);
    }
}
}

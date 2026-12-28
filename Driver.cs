using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace Overdrive {
internal static class DriverSetup {
    // 0 = usable, 1 = installable, 2 = a VAC installation needs attention.
    internal static int State(){
        var route=new Routes();
        if(route.Ready)return 0;
        if(route.VacPresent)return 2;
        using(var service=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\vrtaucbl"))
        using(var current=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\VirtualAudioCable_83ed7f0e")){
            return service==null && current==null?1:2;
        }
    }
    internal static void Offer(){
        try{
            int state=State();
            if(state==0)return;
            if(state==2){
                MessageBox.Show("Virtual Audio Cable is already installed. Enable both Line 1 devices in Windows sound settings and refresh the list. If you just installed the driver, restart Windows.","Cheap Mic");
                return;
            }
            if(!File.Exists(Package.Archive)){
                MessageBox.Show("Run Cheap-Mic-Setup-EN.exe to install the app with the virtual microphone package.","Cheap Mic");
                return;
            }
            if(MessageBox.Show("Install a virtual microphone for Discord and calls?\n\nThis installer includes Virtual Audio Cable Lite 4.71 by Eugene Muzychenko. This separate driver is for private home use without income generation only.\n\nWindows will ask for administrator approval. Review the license in the VAC Lite installer. Select Line 1 (Virtual Audio Cable) as your input in calls.\n\nWindows may change your default devices. Check your microphone and headphones in Sound settings. Uninstalling the app leaves the driver installed.",
                "Cheap Mic  •  Virtual microphone",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            var before=new Routes();
            using(var package=new Package()){
                try{package.Prepare();}
                catch(Exception){
                    MessageBox.Show("VAC Lite file or signature verification failed. Driver setup was blocked. Check your connection and the package.","Cheap Mic");
                    return;
                }
                var info=new ProcessStartInfo(package.Setup){
                    WorkingDirectory=package.Folder,UseShellExecute=true,Verb="runas"
                };
                using(var proc=Process.Start(info)){
                    if(proc==null)throw new InvalidOperationException("Could not start VAC Lite setup.");
                    proc.WaitForExit();
                    if(proc.ExitCode!=0){
                        MessageBox.Show("VAC Lite setup did not finish. Check your devices and Windows sound settings.","Cheap Mic");
                        return;
                    }
                }
            }
            var after=new Routes();
            for(int i=0;i<8 && !after.Ready;i++){Thread.Sleep(500);after=new Routes();}
            if(before.DefaultMic!=after.DefaultMic || before.DefaultSound!=after.DefaultSound)
                MessageBox.Show("Windows changed your default device. Check your microphone and headphones in System → Sound.","Cheap Mic");
            if(after.Ready)return;
            MessageBox.Show("Virtual input not found yet. If you installed the driver, restart Windows. If you canceled the installer, you can open it again in Cheap Mic.","Cheap Mic");
        }catch(System.ComponentModel.Win32Exception e){
            if(e.NativeErrorCode!=1223)MessageBox.Show(e.Message,"Cheap Mic");
        }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"Cheap Mic");}
    }
}
}

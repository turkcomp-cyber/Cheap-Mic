using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Threading;
using System.Threading.Tasks;

namespace Overdrive {
internal static class CableDownload {
    internal const string Url="https://software.muzychenko.net/freeware/vac471lite.zip";
    const string Digest="1ED42A7E763BF6237438FB62191AE88B2922F014B37658B29D7801D72C9D5357";
    const int Size=1385091;
    [DllImport("shell32.dll",ExactSpelling=true)]
    static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr attr,uint mode,uint flags,IntPtr template);
    internal static string Destination(){
        var id=new Guid("374DE290-123F-4565-9164-39C4925E467B");
        IntPtr p;
        Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out p));
        try{return Path.Combine(Marshal.PtrToStringUni(p),"vac471lite.zip");}
        finally{Marshal.FreeCoTaskMem(p);}
    }
    static bool Valid(Stream file){
        if(file.Length!=Size)return false;
        file.Position=0;
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")==Digest;
    }
    internal static bool Present(string path){
        if(!File.Exists(path))return false;
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
        using(var f=File.OpenRead(path))return Valid(f);
    }
    // Keep the Internet zone on the ZIP. Fail closed on filesystems without named streams.
    static void MarkInternet(string file){
        using(var h=CreateFileW(file+":Zone.Identifier",0x40000000,0,IntPtr.Zero,1,0,IntPtr.Zero)){
            if(h.IsInvalid)throw new IOException("Zone.Identifier");
            using(var stream=new FileStream(h,FileAccess.Write))
            using(var writer=new StreamWriter(stream,System.Text.Encoding.ASCII))
                writer.Write("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl="+Url+"\r\n");
        }
    }
    internal static bool Allowed(Routes routes,bool live){
        return !live && routes!=null && !routes.Ready && !routes.CablePresent;
    }
    internal static async Task Fetch(string dest,CancellationToken cancel,IProgress<int> progress){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
        using(var client=new HttpClient(handler))
        using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
            deadline.CancelAfter(TimeSpan.FromSeconds(60));
            using(var reply=await client.GetAsync(Url,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false)){
                if(reply.StatusCode!=HttpStatusCode.OK ||
                   (reply.Content.Headers.ContentLength.HasValue && reply.Content.Headers.ContentLength.Value!=Size))
                    throw new InvalidDataException();
                using(var input=await reply.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using(deadline.Token.Register(input.Dispose)){
                    await Save(input,dest,deadline.Token,progress).ConfigureAwait(false);
                }
            }
        }
    }
    internal static async Task Save(Stream input,string dest,CancellationToken token,IProgress<int> progress){
        var block=new byte[32768];
        using(var data=new MemoryStream(Size)){
            int n,previous=-1;
            while((n=await input.ReadAsync(block,0,block.Length,token).ConfigureAwait(false))!=0){
                token.ThrowIfCancellationRequested();
                if(data.Length+n>Size)throw new InvalidDataException();
                data.Write(block,0,n);
                int percent=(int)(data.Length*100/Size);
                if(progress!=null && percent!=previous)progress.Report(percent);
                previous=percent;
            }
            if(!Valid(data))throw new InvalidDataException();
            token.ThrowIfCancellationRequested();
            string temp=dest+"."+Guid.NewGuid().ToString("N")+".part";
            bool created=false;
            try{
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;data.WriteTo(file);
                }
                MarkInternet(temp);
                using(var check=File.OpenRead(temp))if(!Valid(check))throw new InvalidDataException();
                token.ThrowIfCancellationRequested();
                File.Move(temp,dest);
                created=false;
                // Only report success after checking the final path.
                if(!Present(dest))throw new InvalidDataException();
            }finally{if(created)File.Delete(temp);}
        }
    }
}
}

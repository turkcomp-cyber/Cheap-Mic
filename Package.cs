using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace Overdrive {
// Fixed vendor package for both builds. No URLs, command line paths or keys supplied by the user.
internal sealed class Package : IDisposable {
    const string ZipHash="1ED42A7E763BF6237438FB62191AE88B2922F014B37658B29D7801D72C9D5357";
    const string ExeHash="5D5CAE815DF9EA895C8E7EEF48FD361803D8827C7C941B30642F53AEAA10CFFB";
    readonly List<string> dirs=new List<string>(), files=new List<string>();
    readonly List<IDisposable> locks=new List<IDisposable>();
    readonly SecurityIdentifier user=WindowsIdentity.GetCurrent().User;
    internal string Folder { get; private set; }
    internal string Setup {get{return Path.Combine(Folder,"setup64.exe");}}
    internal static string Archive {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"vac471lite.zip");}}

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateDirectoryW(string name,IntPtr security);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string name,uint access,uint sharing,IntPtr attrs,uint mode,uint flags,IntPtr template);
    static void Require(bool ok){if(!ok)throw new InvalidDataException("VAC Lite");}
    static string Hash(Stream stream){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    static void Regular(string name){
        Require((File.GetAttributes(name)&FileAttributes.ReparsePoint)==0);
    }
    void Access(string dir,bool writable){
        var acl=new DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        var inherit=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
        foreach(var sid in new[]{new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),
                               new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),user}){
            var rights=(!writable && sid.Equals(user))?FileSystemRights.ReadAndExecute:FileSystemRights.FullControl;
            acl.AddAccessRule(new FileSystemAccessRule(sid,rights,inherit,PropagationFlags.None,AccessControlType.Allow));
        }
        Directory.SetAccessControl(dir,acl);
    }
    void NewDir(string path){
        Require(CreateDirectoryW(path,IntPtr.Zero));
        // OPEN_EXISTING, BACKUP_SEMANTICS | OPEN_REPARSE_POINT. Deny rename/delete.
        var handle=CreateFileW(path,0x80,3,IntPtr.Zero,3,0x02200000,IntPtr.Zero);
        locks.Add(handle);
        Require(!handle.IsInvalid);
        Regular(path);
        dirs.Add(path);
        Access(path,true);
    }
    internal void Prepare(){
        Require(Folder==null);
        var expected=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        using(var stream=File.OpenRead(Archive)){
            Require(stream.Length==1385091 && Hash(stream)==ZipHash);
            stream.Position=0;
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            Require(root.Length>3 && new DriveInfo(Path.GetPathRoot(root)).DriveType==DriveType.Fixed);
            for(var parent=new DirectoryInfo(root);parent!=null;parent=parent.Parent)Regular(parent.FullName);
            Folder=Path.Combine(root,"Peregruz-VAC-"+Guid.NewGuid().ToString("N"));
            NewDir(Folder);
            foreach(string name in new[]{"x86","x64","arm64","tools"})NewDir(Path.Combine(Folder,name));
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
                foreach(var entry in zip.Entries){
                    if(entry.Name=="")continue;
                    string path=Path.GetFullPath(Path.Combine(Folder,entry.FullName));
                    Require(dirs.Contains(Path.GetDirectoryName(path)) && entry.Name.IndexOf(':')<0);
                    using(var input=entry.Open())expected.Add(path,Hash(input));
                    using(var dest=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        files.Add(path);
                        using(var input=entry.Open())input.CopyTo(dest);
                    }
                }
            }
        }
        Require(files.Count==49 && expected[Setup]==ExeHash);
        foreach(string dir in dirs)Access(dir,false);
        foreach(string path in files){
            Regular(path);
            // Keep the same files open read-only through the entire vendor wizard.
            var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            locks.Add(file);
            Require(Hash(file)==expected[path]);
        }
        foreach(string dir in dirs)foreach(string path in Directory.GetFileSystemEntries(dir))
            Require(expected.ContainsKey(path)||dirs.Contains(path));
        foreach(string name in new[]{"setup64.exe","vrtaucbl.cat",@"x64\vrtaucbl.sys",@"x86\vrtaucbl.sys",@"arm64\vrtaucbl.sys"})
            Require(WindowsTrust.Valid(Path.Combine(Folder,name)));
    }
    public void Dispose(){
        foreach(var item in locks)item.Dispose();
        locks.Clear();
        // Only touch our own files. Never recursively remove unexpected content.
        try{
            foreach(string dir in dirs){Regular(dir);Access(dir,true);}
            foreach(string path in files)File.Delete(path);
            for(int i=dirs.Count-1;i>=0;i--)Directory.Delete(dirs[i],false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
        dirs.Clear(); files.Clear();
    }
}
internal static class WindowsTrust {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfo {public uint size; public string path; public IntPtr handle,subject;}
    [StructLayout(LayoutKind.Sequential)]
    struct TrustData {
        public uint size; public IntPtr policy,sip;
        public uint ui,revocation,choice; public IntPtr file;
        public uint action; public IntPtr state,url;
        public uint flags,context; public IntPtr signatureSettings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
    internal static bool Valid(string path){
        Guid action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        var f=new FileInfo{size=(uint)Marshal.SizeOf(typeof(FileInfo)),path=path};
        var d=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,
            revocation=1,flags=0x80,action=1,file=Marshal.AllocHGlobal((int)f.size)};
        try{
            Marshal.StructureToPtr(f,d.file,false);
            try{return WinVerifyTrust(new IntPtr(-1),ref action,ref d)==0;}
            finally{d.action=2;WinVerifyTrust(new IntPtr(-1),ref action,ref d);}
        }finally{Marshal.DestroyStructure(d.file,typeof(FileInfo));Marshal.FreeHGlobal(d.file);}
    }
}
}

using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

class BuildTools {
    static string Digest(Stream file){
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
    }
    static string Digest(string path){
        using(var file=File.OpenRead(path))return Digest(file);
    }
    static void Prepare(string id){
        string dll,packageHash,dllHash;
        switch(id){
            case "naudio.core":
                dll="NAudio.Core.dll";
                packageHash="794645DBFD30E4880663D52D9D9224D55C301FA54228FF623C95D572C7887347";
                dllHash="FCF493FC47A2F478A65303886B975FBDBF714CBB1F2D79F7FCE97E4BB16B01A8";
                break;
            case "naudio.wasapi":
                dll="NAudio.Wasapi.dll";
                packageHash="C8396B8DBAB86A2619EDFD9158BEAF18C21CB86677099B5594950FD8651B9D1A";
                dllHash="618EF0E49D64E7A66DFE64BBF6AE81705B9D9683D8A9F321E5C3024D666BDF82";
                break;
            default: throw new InvalidDataException("Unknown dependency");
        }
        var zip=Path.Combine(".cache",id+".zip");
        if(!File.Exists(zip)){
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            string url="https://api.nuget.org/v3-flatcontainer/"+id+"/2.2.1/"+id+".2.2.1.nupkg";
            using(var web=new WebClient()){
                var data=web.DownloadData(url);
                using(var input=new MemoryStream(data))
                    if(Digest(input)!=packageHash)throw new InvalidDataException("Package checksum: "+id);
                using(var target=new FileStream(zip,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    target.Write(data,0,data.Length);
            }
        }
        // Read the same file handle that passed verification. Ignore other archive entries.
        using(var file=File.OpenRead(zip)){
            if(Digest(file)!=packageHash)throw new InvalidDataException("Package checksum: "+id);
            file.Position=0;
            using(var archive=new ZipArchive(file,ZipArchiveMode.Read)){
                string member="lib/netstandard2.0/"+dll;
                var entry=archive.GetEntry(member);
                if(entry==null)throw new InvalidDataException(member);
                using(var input=entry.Open())
                    if(Digest(input)!=dllHash)throw new InvalidDataException("DLL checksum: "+dll);
                string path=Path.Combine(".cache",id,member);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if(!File.Exists(path))entry.ExtractToFile(path,false);
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || Digest(path)!=dllHash)
                    throw new InvalidDataException("Untrusted cached DLL: "+dll);
            }
        }
    }
    static int Main(string[] args){
        try{
            if(args.Length==1 && args[0].EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
                string path=args[0];
                File.WriteAllText(path+".sha256",Digest(path).ToLowerInvariant()+"  "+Path.GetFileName(path)+"\r\n");
                return 0;
            }
            if(args.Length!=0)throw new ArgumentException();
            Prepare("naudio.core");
            Prepare("naudio.wasapi");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}

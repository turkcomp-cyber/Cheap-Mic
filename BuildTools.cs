using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

class BuildTools {
    static string Digest(string path){
        using(var file=File.OpenRead(path))
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
    }
    static int Main(string[] args){
        try{
            if(args.Length==1){
                string path=args[0];
                File.WriteAllText(path+".sha256",Digest(path).ToLowerInvariant()+"  "+Path.GetFileName(path)+"\r\n");
                return 0;
            }
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            string zip=Path.Combine(".cache",args[0]+".zip");
            if(!File.Exists(zip)){
                Console.WriteLine("Downloading {0}",args[0]);
                using(var web=new WebClient())web.DownloadFile(args[1],zip+".part");
                if(Digest(zip+".part")!=args[2])throw new InvalidDataException("Checksum mismatch: "+zip);
                File.Move(zip+".part",zip);
            }
            if(Digest(zip)!=args[2])throw new InvalidDataException("Checksum mismatch: "+zip);
            if(args[0]=="vac471lite")return 0;
            string root=Path.GetFullPath(Path.Combine(".cache",args[0]))+Path.DirectorySeparatorChar;
            using(var archive=ZipFile.OpenRead(zip)){
                foreach(var e in archive.Entries){
                    string file=Path.GetFullPath(Path.Combine(root,e.FullName));
                    if(!file.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(file);
                    if(e.Name.Length==0)continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    e.ExtractToFile(file,true);
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}

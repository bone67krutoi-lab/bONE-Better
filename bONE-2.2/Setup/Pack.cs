using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Linq;

class Pack {
 static ZipArchive dst;
 static HashSet<string> seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 static List<string> hashes=new List<string>();
 static void Add(string group,string rel,Stream input){
    rel=rel.Replace('\\','/');
    if(!seen.Add(rel))return;
    if(rel.IndexOfAny(new[]{':','\t','\n','\r'})>=0||rel.Split('/').Any(piece=>piece==".."||piece==".")||rel.StartsWith("/"))throw new Exception(rel);
    string ext=Path.GetExtension(rel).ToLowerInvariant();
    var level=new[]{".zip",".jpg",".png",".gz"}.Contains(ext)?CompressionLevel.NoCompression:CompressionLevel.Fastest;
    using(var s=dst.CreateEntry(group+"/"+rel,level).Open())
    using(var sha=SHA256.Create()){
        var buf=new byte[65536];int n;
        while((n=input.Read(buf,0,buf.Length))>0){sha.TransformBlock(buf,0,n,buf,0);s.Write(buf,0,n);}
        sha.TransformFinalBlock(buf,0,0);
        hashes.Add(BitConverter.ToString(sha.Hash).Replace("-","")+"\t"+group+"/"+rel);
    }
 }
 static void Local(string root,string group,string rel){
    string f=Path.Combine(root,rel);
    if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException(rel);
    using(var r=File.OpenRead(f))Add(group,rel,r);
 }
 static void Tree(string root,string group,string dir,params string[] extensions){
    foreach(var f in Directory.EnumerateFiles(Path.Combine(root,dir),"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
        if(!extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))continue;
        Local(root,group,f.Substring(root.Length+1));
    }
 }
 static void Archive(string file,string group){
    using(var ar=ZipFile.OpenRead(file))foreach(var e in ar.Entries){
        if(e.Name=="")continue;
        string rel=e.FullName;
        if(group=="kit"&&(rel=="README.txt"||rel=="changelog.txt"||rel.StartsWith("LICENSE-")))rel="BepInEx/WSM-ModKit/docs/"+rel;
        using(var s=e.Open())Add(group,rel,s);
    }
 }
 static void Main(string[] a){
    string stub=a[0],file=a[1],game=a[2],base21=a[3],kit=a[4],iam=a[5],dll=a[6];
    using(var outp=new FileStream(file,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
        using(var s=File.OpenRead(stub))s.CopyTo(outp);
        using(dst=new ZipArchive(outp,ZipArchiveMode.Create,true,Encoding.UTF8)){
            Archive(base21,"mod");
            var seasons=a[7];
            var badges=Path.Combine(Path.GetDirectoryName(seasons),"ClubBadges");
            foreach(var name in new[]{"Team Falcons.png","Falcons Esports.png","Team Vitality.png","Vitality Esports.png"})
                using(var stream=File.OpenRead(Path.Combine(badges,name)))Add("mod","BepInEx/emskin/teamlogos/"+name,stream);
            foreach(var name in new[]{"Season2026.emdb","iamgri mod (no iamgri Team) — VRS 2026-12-22 HLTV 26DADD34.emdb"})
                using(var stream=File.OpenRead(Path.Combine(seasons,name)))Add("mod","BepInEx/plugins/IamgriBetter/Seasons/"+name,stream);
            using(var src=File.OpenRead(dll))Add("mod","BepInEx/plugins/IamgriBetter/Bone22.dll",src);
            Tree(game,"mod","BepInEx/plugins/Bone.Faceit",".png",".jpg",".ttf",".bundle");
            Tree(iam,"iam","BepInEx",".png",".txt",".tsv",".jpg",".dll",".emdb",".ttf",".otf",".json",".csv",".zip",".bundle",".bytes",".ogg",".webp",".xml",".asset",".wav",".bin",".gz",".png32",".dat",".md",".mp3");
            foreach(var doc in Directory.GetFiles(iam,"*.md"))using(var s=File.OpenRead(doc))Add("iam","BepInEx/emskin/docs/"+Path.GetFileName(doc),s);
            var sw="BepInEx/emskin/swap/";
            foreach(string name in new[]{"jerseys.zip","photos.tsv","src.tsv","regions.tsv","version.txt","faces/faces.tsv"})Local(game,"mod",sw+name);
            foreach(string part in new[]{"bodies","heads","faces/heads","faces/full"})Tree(game,"mod",sw+part,".png",".jpg");
            // Include only indexed kit assets. No Steam Workshop trees or per-save files.
            var roster=new HashSet<string>(File.ReadLines(Path.Combine(game,sw+"players.tsv")).Skip(1).Select(line=>line.Split('\t')[0]),StringComparer.OrdinalIgnoreCase);
            foreach(string f in Directory.GetFiles(Path.Combine(game,"BepInEx/emskin/photos"),"*.png")){
                if(roster.Contains(Path.GetFileNameWithoutExtension(f)))Local(game,"mod","BepInEx/emskin/photos/"+Path.GetFileName(f));
            }
            Archive(kit,"kit");
            using(var w=new StreamWriter(dst.CreateEntry("contents.sha256").Open(),new UTF8Encoding(false)))foreach(var h in hashes)w.WriteLine(h);
        }
        outp.Flush();outp.Position=0;
        using(var sha=SHA256.Create()){var hash=sha.ComputeHash(outp);outp.Write(hash,0,hash.Length);}
        Console.WriteLine("Package {0} entries, {1:N0} bytes",seen.Count,outp.Length);
    }
 }
}
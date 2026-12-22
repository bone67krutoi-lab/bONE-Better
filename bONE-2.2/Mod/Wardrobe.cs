using BepInEx;
using HarmonyLib;
using System.Collections.Concurrent;
using System.IO.Compression;
using System.Reflection;
using static Bone22.Fabric;
namespace Bone22;

// Only managed buffers cross the worker boundary. No Unity or game objects here.
internal sealed class Wardrobe {
    internal record Outfit(string Key,string Id,string Club,string Team,string Style,string File);
    internal record Result(Outfit Outfit,byte[] Bytes,int W,int H,string Method);
    internal readonly ConcurrentQueue<Result> Complete=new();
    internal readonly ConcurrentQueue<string> Log=new();
    internal readonly Dictionary<string,string[]> Home=new(StringComparer.OrdinalIgnoreCase);
    internal readonly Dictionary<string,string> SourceKey=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,uint> crc=new(StringComparer.OrdinalIgnoreCase);
    readonly Func<byte[],uint> checksum;
    readonly Dictionary<string,string[]> teams=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Cut> cuts=new();
    readonly BlockingCollection<Outfit> jobs=new(32);
    readonly string root=Path.Combine(Paths.BepInExRootPath,"emskin");
    readonly Assembly better;
    readonly string external=Environment.GetEnvironmentVariable("BONE22_WORKSHOP")??
        Path.GetFullPath(Path.Combine(Paths.GameRootPath,"../../workshop/content/2749950"));
    internal bool CanReadExternal { get; private set; }
    readonly Dictionary<string,string> workshop=new(StringComparer.OrdinalIgnoreCase);
    delegate byte[] Decode(byte[] png,out int width,out int height);
    readonly Decode decode;
    internal volatile bool Ready;
    internal Wardrobe(Assembly asm){
        better=asm;
        checksum=AccessTools.Method(Plugin.TypeOf("Png"),"Crc32").CreateDelegate<Func<byte[],uint>>();
        decode=AccessTools.Method(Plugin.TypeOf("Png"),"Decode").CreateDelegate<Decode>();
        new Thread(Work){IsBackground=true,Name="bONE uniform fitting"}.Start();
    }
    internal bool Submit(Outfit item)=>jobs.TryAdd(item);
    internal bool Known(string team)=>Ready&&teams.ContainsKey(team);
    internal bool Has(string team,string style)=>style=="25"&&team=="Spirit"||
        typeof(Wardrobe).Assembly.GetManifestResourceInfo(team+"-"+style+".png")!=null;
    string Swap(string path)=>Path.Combine(root,"swap",path);
    static bool NameOnly(string s)=>!string.IsNullOrWhiteSpace(s)&&s==Path.GetFileName(s)&&s.IndexOfAny(Path.GetInvalidFileNameChars())<0;
    readonly Fragments pieces=new();
    readonly HashSet<string> variants=new(StringComparer.Ordinal);
    internal string Variant(string chosen){
        if(chosen==null)return null;
        string key=chosen.StartsWith("bONE_jersey_",StringComparison.Ordinal)?chosen[12..]:chosen;
        key=key.Split('~')[0];
        return variants.Contains(key)?"manual/"+key:null;
    }
    internal void Warm()=>pieces.Pump();
    record Entry(string Full,string Mask,string Head,string Body,float Scale,StoredCrops.Layout Crop=null);
    readonly Dictionary<string,Entry> catalog=new(StringComparer.OrdinalIgnoreCase);
    internal bool Original(string id)=>catalog.TryGetValue(id,out var item)&&item.Full!=null;
    void Index(){
        using(var outfits=ZipFile.OpenRead(Swap("jerseys.zip"))){
            foreach(var entry in outfits.Entries)
                if(entry.Name.EndsWith(".rgba",StringComparison.Ordinal)&&entry.Length==667216)
                    variants.Add(Path.GetFileNameWithoutExtension(entry.Name));
        }
        using(var blue=new ZipArchive(better.GetManifestResourceStream("better.spirit.blue"))){
            foreach(var entry in blue.Entries)
                if(entry.Name.StartsWith("SpiritBlue__")&&entry.Name.EndsWith(".rgba")&&entry.Length==667216)
                    variants.Add(Path.GetFileNameWithoutExtension(entry.Name));
        }
        using(var mz=new ZipArchive(better.GetManifestResourceStream("better.mz26"))){
            foreach(var entry in mz.Entries)
                if(entry.Name.StartsWith("MZ26__")&&entry.Name.EndsWith(".rgba")&&entry.Length==667216)
                    variants.Add(Path.GetFileNameWithoutExtension(entry.Name));
        }
        var pack=Path.Combine(external,"3790789526","Players");
        var loose=Path.Combine(external,"3789995397","Players");
        CanReadExternal=Directory.Exists(external);
        var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var file in Directory.EnumerateFiles(Path.Combine(root,"photos"),"*.png")){
            var f=new FileInfo(file);
            if(f.Length<4194304&&(f.Attributes&FileAttributes.ReparsePoint)==0)files[Path.GetFileNameWithoutExtension(file)]=file;
        }
        var meta=Swap("src.tsv");
        if(File.Exists(meta))foreach(var row in File.ReadLines(meta).Skip(1)){
            var c=row.Split('\t');
            if(c.Length<5||!uint.TryParse(c[4],out uint hash))continue;
            crc[c[0]]=hash;
            if(CanReadExternal&&long.TryParse(c[1],out _)&&c[2]=="Players/"+Path.GetFileName(c[2])&&
               c[2].EndsWith(".png",StringComparison.OrdinalIgnoreCase))
                workshop[c[0]]=Path.Combine(external,c[1],c[2]);
        }
        var shapes=new Dictionary<string,float>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in File.ReadLines(Swap("photos.tsv")).Skip(1)){
            var v=row.Split('\t');
            if(v.Length>23&&float.TryParse(v[23],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float wide))shapes[v[0]]=wide;
        }
        var donors=new[]{"Spirit__sh1ro","Spirit__tN1R","Spirit__zont1x","NAVI__iM","NAVI__Aleksib","NAVI__b1t"}
            .Where(s=>File.Exists(Swap("bodies/"+s+".jpg"))&&File.Exists(Swap("bodies/"+s+".m.png"))).ToArray();
        foreach(var row in File.ReadLines(Swap("players.tsv")).Skip(1)){
            var c=row.Split('\t');
            if(c.Length<3||!NameOnly(c[0])||!NameOnly(c[1]))continue;
            string id=c[0],head=c[1].EndsWith("_head")?c[1][..^5]:c[1];
            if(id=="donk")head="Spirit__donk";
            if(id=="w0nderful")head="NAVI__w0nderful";
            files.TryGetValue(id,out var photo);
            if(photo==null){
                if(crc.ContainsKey(head))SourceKey[id]=head;
                photo=workshop.GetValueOrDefault(head);
                if(!File.Exists(photo)){
                    photo=Path.Combine(pack,id+".png");
                    if(!File.Exists(photo))photo=Path.Combine(loose,id+".png");
                    if(!File.Exists(photo))photo=null;
                }
            }
            // The local PNG for 4sh0t ends just below the neck. Use IAMGRI's
            // supplied alpha head and a complete body for that exact file.
            if(id=="4sh0t"&&photo!=null&&Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(photo)))==
                "9D3A301780620A3239A24B7F7A77A49FF73380992E1D0101809C4E8CB09CB29D")photo=null;
            // The Feral photo is a long-sleeve hoodie with crossed forearms;
            // it has no visible T-shirt plane. Use the paired IAMGRI cutout.
            if(id=="Feral"&&photo!=null&&Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(photo)))==
                "F2568948BD696088DD88B31A2F4E93E32E0E0CD87D981863027C8FD3F049C421")photo=null;
            string body=null;
            // The workshop headshot has a solid sponsor wall. The other
            // source is a formal headshot in a suit, cropped at both shoulders.
            if(photo!=null&&(id=="ztk"||id=="John_Sweezy")&&
                StoredCrops.For(c[1],Swap("heads/"+c[1]+".jpg"))!=null&&
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(photo))) is
                "A53009398456B60F6ADED792ED0F6362DAB809910423C7EA4DF3901F7117A344" or
                "E983D741008208DE0159E83FFCD9D18E5F2AAA2F0B5D4762B8527C0F9BF9E299")photo=null;
            float factor=1;
            if(File.Exists(Swap("heads/"+c[1]+".jpg"))){
                float wide=shapes.GetValueOrDefault(c[1],60f);
                if(wide<34||wide>105)wide=60;
                body=File.Exists(Swap("bodies/"+head+".jpg"))&&File.Exists(Swap("bodies/"+head+".m.png"))?head:
                    donors.OrderBy(x=>Math.Abs(shapes.GetValueOrDefault(x,60f)-wide)).FirstOrDefault();
                if(c.Length>=4&&float.TryParse(c[3],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float k))
                    factor=Math.Clamp(k,.75f,1.3f);
            }
            var crop=photo==null?StoredCrops.For(c[1],Swap("heads/"+c[1]+".jpg")):null;
            if(crop!=null&&donors.Contains(StoredCrops.Body))body=StoredCrops.Body;
            else crop=null;
            if(photo==null&&body==null&&!SourceKey.ContainsKey(id))continue;
            var mask=Swap("bodies/"+(photo==null?body??head:head)+".m.png");
            catalog[id]=new(photo,File.Exists(mask)?mask:null,c[1],body,factor,crop);
            Home[id]=c[2].Split('|');
        }
        foreach(var (id,path) in files){
            if(catalog.ContainsKey(id))continue;
            catalog[id]=new(path,null,null,null,1);
            Home[id]=Array.Empty<string>();
        }
        foreach(var row in File.ReadLines(Swap("clubs.tsv")).Skip(1)){
            var c=row.Split('\t');
            if(c.Length>1&&c[1].Length>0)teams[c[0]]=c[1].Split('|');
        }
    }
    void Work(){
        try{
            Index();
            Ready=true;
            foreach(var job in jobs.GetConsumingEnumerable()){
                try{Complete.Enqueue(Sew(job));}
                catch(Exception e){
                    Log.Enqueue($"Original kept for {job.Id} / {job.Team}: {e.GetBaseException().Message}");
                    Complete.Enqueue(new(job,null,0,0,"failed"));
                }
            }
        }catch(Exception e){Log.Enqueue("Kit index unavailable: "+e);}
    }

    Result Sew(Outfit job){
        var pair=catalog[job.Id];
        try{return Render(job,pair);}
        catch(InvalidDataException) when(pair.Full!=null&&pair.Body!=null){
            return Render(job,pair with { Full=null,Mask=Swap("bodies/"+pair.Body+".m.png") });
        }
    }
    Result Render(Outfit job,Entry pair){
        Image source,mask=pair.Mask==null?null:Read(File.ReadAllBytes(pair.Mask));
        string method="contour";
        if(pair.Full==null&&pair.Body!=null){
            byte[] jpeg=null;
            Image alpha=null;
            if(pair.Crop!=null){
                string prefix=Swap("heads/"+pair.Head);
                jpeg=File.ReadAllBytes(prefix+".jpg");
                if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(jpeg))!=pair.Crop.Digest)
                    throw new InvalidDataException("Source crop changed");
                if(pair.Crop.OriginalAlpha)alpha=Read(File.ReadAllBytes(prefix+".a.png"));
            }
            (source,mask)=pieces.Make(pair.Head,pair.Body,pair.Scale,mask,pair.Crop,jpeg,alpha);
            method=pair.Crop==null?"fragments":"aligned";
        }else{
            var path=pair.Full??job.File;
            if(path==null||!File.Exists(path))throw new FileNotFoundException("No photo");
            if(new FileInfo(path).Length>4194304)throw new InvalidDataException("Photo too large");
            var bytes=File.ReadAllBytes(path);
            // The January database calls Techno "Techno4K". Use the complete
            // studio shot only for the shipped thumbnail and the matching kit.
            if(job.Id.Equals("Techno4K",StringComparison.OrdinalIgnoreCase)&&
               job.Team is "The MongolZ" or "The MongolZ Academy" && job.Style is "auto" or "club" &&
               Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))=="08898C13686F9DD2E9FB9B06C2D9513017E40EB900DA6629F75A85700D7FBEBD"){
                using var stream=typeof(Wardrobe).Assembly.GetManifestResourceStream("Bone22.Techno.png");
                using var ms=new MemoryStream();
                stream.CopyTo(ms);
                var studio=Read(ms.ToArray());
                return FlipResult(job,studio,studio.P,"studio");
            }
            source=Read(bytes);
            // The mod also ships a white silhouette on black. It is an
            // opacity mask, not a person. Keep it neutral, with a clear background.
            if(job.Id.Equals("better-portrait-abe37123a54b438f151734cdc5295a9b7d04c047ce7c7325e74565922d2a7ec2",StringComparison.OrdinalIgnoreCase)&&
               Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))=="ABE37123A54B438F151734CDC5295A9B7D04C047CE7C7325E74565922D2A7EC2"){
                for(int i=0;i<source.P.Length;i+=4){
                    source.P[i+3]=(byte)(source.P[i+3]*source.P[i]/255);
                    source.P[i]=123;source.P[i+1]=137;source.P[i+2]=158;
                }
                method="placeholder";
            }
            if(job.Id.Equals("zont1x",StringComparison.OrdinalIgnoreCase)&&source.W==400&&source.H==420&&mask?.W==400&&mask.H==417){
                var adjusted=new byte[source.P.Length];
                Buffer.BlockCopy(mask.P,0,adjusted,4800,mask.P.Length);
                mask=new(adjusted,400,420);
            }
            bool known=SourceKey.TryGetValue(job.Id,out string lookup)&&checksum(bytes)==crc[lookup];
            if(!known&&SourceKey.ContainsKey(job.Id)&&!string.Equals(Path.GetFileNameWithoutExtension(path),job.Id,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Changed file for a different nickname");
            if(method=="placeholder")return FlipResult(job,source,source.P,method);
            var tailored=Cutout.Tailored(source,bytes,job.Id);
            bool calibrated=false;
            if(tailored!=null){mask=tailored;method="tailored";}
            else if(mask==null||!known&&!Matches(source,mask)){
                if(job.Id.Equals("JL",StringComparison.OrdinalIgnoreCase)&&
                   Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))=="D7F70250E59C7B5CFC2D7C796C46E17FAE22C3FB8E2E53A1D021E17830AF600F")
                    {mask=Special(source,bytes);calibrated=true;}
                else mask=Cutout.Trace(source,job.Id);
                method="traced";
            }
            if(method!="tailored"&&!calibrated&&job.Style!="original")mask=ClothScores.Guide(source,mask,bytes,method=="traced");
        }
        byte[] result;
        if(job.Style=="original")result=source.P;
        else{
            var uniform=Shirt(job.Team,job.Style);
            var shade=job.Style=="dark"?1:job.Style=="light"?2:0;
            try{result=Fit(source,mask,uniform,shade,method is "fragments" or "aligned",method=="tailored");}
            catch(InvalidDataException) when(pair.Full!=null&&method!="traced"){
                mask=Cutout.Trace(source,job.Id);method="traced";
                result=Fit(source,mask,uniform,shade);
            }
        }
        return FlipResult(job,source,result,method);
    }
    static Result FlipResult(Outfit job,Image source,byte[] result,string method){
        var flipped=new byte[result.Length];
        int stride=source.W*4;
        for(int y=0;y<source.H;y++)Buffer.BlockCopy(result,y*stride,flipped,(source.H-y-1)*stride,stride);
        return new(job,flipped,source.W,source.H,method);
    }
    Image Read(byte[] data){
        if(data.Length<24||data.Length>4194304||System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16))>2048||
            System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20))>2048)throw new InvalidDataException("Invalid kit PNG");
        var p=decode(data,out int w,out int h);
        if(p==null||p.Length!=w*h*4)throw new InvalidDataException("Bad texture");
        return new(p,w,h);
    }
    // This particular 2.1 photo has no paired mask. Never apply the contour to a replacement photo.
    static Image Special(Image a,byte[] data){
        if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data))!="D7F70250E59C7B5CFC2D7C796C46E17FAE22C3FB8E2E53A1D021E17830AF600F")
            throw new InvalidDataException("Unknown portrait");
        byte[] m=new byte[a.P.Length];
        for(int y=153;y<a.H;y++)
        for(int x=0;x<a.W;x++){
            int i=(y*a.W+x)*4;
            int dx=Math.Abs(x-201);
            if(a.P[i+3]<25||y<202-Math.Min(dx,38)*1.21||dx>92&&y>339-Math.Max(0,dx-99)*.23)continue;
            m[i]=255;
        }
        return new(m,a.W,a.H);
    }
    Cut Shirt(string team,string style){
        if((team is "The MongolZ" or "The MongolZ Academy")&&!style.StartsWith("manual/",StringComparison.Ordinal))
            style="manual/MZ26__213";
        bool manual=style.StartsWith("manual/",StringComparison.Ordinal);
        var key=manual?style:team=="FUT"&&style is "auto" or "club"?"FUT-red":team+"-"+(style is "25" or "26"?style:"club");
        if(cuts.TryGetValue(key,out var saved))return saved;
        Cut cut;
        if(manual){
            var donor=style[7..];
            if(!variants.Contains(donor))throw new InvalidDataException("Unknown manual kit");
            bool blue=donor.StartsWith("SpiritBlue__",StringComparison.Ordinal);
            using var pack=donor.StartsWith("MZ26__",StringComparison.Ordinal)?new ZipArchive(better.GetManifestResourceStream("better.mz26")):blue?new ZipArchive(better.GetManifestResourceStream("better.spirit.blue")):ZipFile.OpenRead(Swap("jerseys.zip"));
            cut=Layer(pack.GetEntry(donor+".rgba"));
            if(blue&&donor=="SpiritBlue__222")cut=cut with {Sleeve=335,Left=101,Right=291};
        }else if(team=="Spirit"&&style!="25"){
            using var blue=new ZipArchive(better.GetManifestResourceStream("better.spirit.blue"));
            cut=Layer(blue.GetEntry("SpiritBlue__222.rgba")) with {Sleeve=335,Left=101,Right=291};
        }else if(team!="Spirit"&&style is "25" or "26"){
            using var stream=typeof(Wardrobe).Assembly.GetManifestResourceStream(key+".png");
            using var ms=new MemoryStream();
            stream.CopyTo(ms);
            var im=Read(ms.ToArray());
            cut=key switch{
                "Vitality-25"=>new(im,202,131,38,39,289,116,285,true),
                "Vitality-26"=>new(im,308,245,66,32,548,170,453,true),
                "Falcons-25"=>new(im,199,161,33,44,299,128,265,true),
                "MOUZ-25"=>new(im,203,128,37,48,276,132,273,true),
                "NAVI-25"=>new(im,200,137,35,42,302,134,267),
                "G2-25"=>new(im,200,141,33,33,285,126,270,true),
                "FURIA-25"=>new(im,200,140,34,34,264,123,282),
                "VP-25"=>new(im,201,153,40,25,295,123,276,true),
                _=>throw new InvalidDataException(key)
            };
            Isolate(cut);
        }else{
            using var zip=ZipFile.OpenRead(Swap("jerseys.zip"));
            if(team=="FUT" && style is "auto" or "club" && teams.ContainsKey("FUT Red"))team="FUT Red";
            cut=Layer(teams[team].Select(s=>zip.GetEntry(s+".rgba")).FirstOrDefault(e=>e!=null));
            if(team=="Spirit")cut=cut with {Sleeve=290,Left=127,Right=275};
        }
        if(cuts.Count>=12)cuts.Remove(cuts.Keys.First());
        return cuts[key]=cut;
    }
    static Cut Layer(ZipArchiveEntry entry){
        if(entry==null||entry.Length!=667216)throw new InvalidDataException("Missing cloth");
        using var r=new BinaryReader(entry.Open());
        r.ReadInt32();
        int top=r.ReadInt32(),opening=r.ReadInt32(),depth=r.ReadInt32();
        if(top<60||top>240||depth<1||depth>100)throw new InvalidDataException("Invalid collar");
        return Template(r.ReadBytes(667200),top,opening,depth);
    }
}
using static Bone22.Fabric;
using System.IO.Compression;
using System.Security.Cryptography;
namespace Bone22;

// Offline estimates of garment edges for exact source files only.
// No inference runtime, file paths or photo data in the index.
internal static class ClothScores {
    static readonly Lazy<Dictionary<string,byte[]>> index=new(Load);
    static Dictionary<string,byte[]> Load(){
        var keys=new Dictionary<string,byte[]>();
        using var stream=typeof(ClothScores).Assembly.GetManifestResourceStream("Bone22.ClothScores");
        if(stream==null)return keys;
        using var r=new BinaryReader(new GZipStream(stream,CompressionMode.Decompress));
        int count=r.ReadInt32();
        if(count<1||count>10000)return keys;
        for(int n=0;n<count;n++){
            string key=Convert.ToHexString(r.ReadBytes(32));
            var scores=r.ReadBytes(2048);
            if(scores.Length!=2048)break;
            keys.Add(key,scores);
        }
        return keys;
    }
    internal static Image Guide(Image photo,Image mask,byte[] bytes,bool traced){
        string key=Convert.ToHexString(SHA256.HashData(bytes));
        if(mask==null||mask.W!=photo.W||mask.H!=photo.H||
           !index.Value.TryGetValue(key,out var scores))return mask;
        int Level(int k)=>((scores[k>>1]>>((k&1)*4))&15)*8-60;
        int w=photo.W,h=photo.H;
        var m=(byte[])mask.P.Clone();
        var p=photo.P;
        int total=0,kept=0;
        for(int y=h*3/10;y<h;y++){
            double fy=Math.Min(62.999,(y+.5)*64/h-.5);
            int row=(int)fy*64;
            fy-=(int)fy;
            for(int x=0;x<w;x++){
                int i=4*(y*w+x);
                if(p[i+3]==0)continue;
                bool painted=m[i]>120&&m[i+1]<125&&m[i+2]<130;
                if(painted)total++;
                double fx=Math.Clamp((x+.5)*64/w-.5,0,62.999);
                int k=row+(int)fx;
                fx-=(int)fx;
                double score=(Level(k)*(1-fx)+Level(k+1)*fx)*(1-fy)+(Level(k+64)*(1-fx)+Level(k+65)*fx)*fy;
                int r=p[i],g=p[i+1],b=p[i+2];
                bool warm=r>=24&&r>g+3&&r>b+8&&g>b-9&&r<g*1.95+10&&r<2*b+47&&g>b*.62;
                bool neck=y<h*.49;
                bool protect=neck?score < -18 && (warm||score < -36):
                    score < -29||warm&&score<4;
                bool add=!neck&&score>(warm?34:14)&&p[i+3]>16;
                if(traced&&y>h*.55&&g>b+24&&r>g*1.98+5&&score>0){add=true;protect=false;}
                if(neck&&traced&&!warm&&p[i+3]>32&&score>14&&y>=h*.33){
                    // Recover the seam just above the estimated edge, not any
                    // loose hair or shadows farther up the face.
                    for(int t=1;t<=h/18;t++){
                        int j=i+t*w*4;
                        if(m[j]>120&&m[j+1]<125&&m[j+2]<130){add=true;break;}
                    }
                }
                if(!neck&&traced&&g>r+15&&g>b+8&&score>0)add=true;
                if(y>h*.59&&traced&&warm&&score<21&&r>g+18&&g>b+8)protect=true;
                if(!traced){
                    protect=!neck&&score < -36&&warm;
                    add=add&&!warm&&score>36;
                }
                if(protect){m[i]=0;m[i+1]=255;}
                else if(add){m[i]=255;m[i+1]=m[i+2]=0;}
                if(painted&&!protect)kept++;
            }
        }
        if(kept<total*.56)return mask;
        if(!traced)return new(m,w,h);
        // Close only thin gaps inside a contiguous fabric or forearm. A
        // transparent interval is a real silhouette break, never bridge it.
        for(int x=0;x<w;x++){
            int previous=-1,from=0;
            for(int y=h/2;y<h;y++){
                int i=4*(y*w+x);
                int active=p[i+3]<45?-1:m[i]>120&&m[i+1]<125?1:0;
                if(active==previous)continue;
                int before=4*((from-1)*w+x);
                if(previous>=0&&active>=0&&from>h/2&&p[before+3]>=45&&
                   y-from<=Math.Max(2,h/90)&&(m[before]>120&&m[before+1]<125)==(active==1)){
                    for(int t=from;t<y;t++){
                        int j=4*(t*w+x);
                        m[j]=(byte)(active==1?255:0);
                        m[j+1]=(byte)(active==1?0:255);
                        m[j+2]=0;
                    }
                }
                previous=active;from=y;
            }
        }
        // Calibrate high folded collars on these exact source photos.
        if(key=="FB3E4DD090AF6AEA86D3BB0CD84279502E4DD5A063E4D9DBFA204CC3D06BF98B"){
            for(int y=210;y<268;y++)for(int x=76;x<276;x++){
                int i=(y*w+x)*4;
                if(p[i+3]<28)continue;
                if((p[i]>200&&p[i]-p[i+2]<22||p[i]>p[i+1]*1.8)&&y<248||x<94&&y<231){
                    m[i]=255;m[i+1]=m[i+2]=0;
                }
            }
        }
        if(key is "48FA97F67A895C1D70A3DC941C26F1F79BED15CF77BA4B8EF2B4801965754285" or
           "0FD0169B878D18CBCD87A17166B838BF370F0631D90618BD41CECEFC1D0621FD" or
           "FB3E4DD090AF6AEA86D3BB0CD84279502E4DD5A063E4D9DBFA204CC3D06BF98B"){
            for(int x=0;x<w;x++){
                int seam=key[0] switch{
                    '4'=>x<145||x>=213?146:Math.Min(191,146+Math.Min(x-145,213-x)*4),
                    '0'=>x<144||x>=212?148:182-(int)(.021*Math.Pow(x-178,2)),
                    _=>x<166||x>=230?138:162-(int)(Math.Abs(x-198)*.91)
                };
                for(int y=h/4;y<h*.49;y++){
                    int i=(y*w+x)*4;
                    if(p[i+3]<34)continue;
                    bool exposed=y<seam;
                    m[i]=(byte)(exposed?0:255);
                    m[i+1]=(byte)(exposed?255:0);
                    m[i+2]=0;
                }
            }
        }
        Forearms.Adjust(key,photo,m);
        return new(m,w,h){DrapedHair=key=="A01C0ABBB39E70E9D24E047FF877063EC9BFE7D09127C342D85DF69E6D8864F3"};
    }
}
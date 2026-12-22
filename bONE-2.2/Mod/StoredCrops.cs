using static Bone22.Fabric;
namespace Bone22;

// Some old JPEG cutouts include a second person, the background or an
// oversized transparent margin. The shipped landmarks then move the shirt
// outside the frame. Use source-space scanlines only for those exact files.
// Render into a new buffer. Never modify PhotoSwap's shared picture cache.
internal static class StoredCrops {
    internal const string Body="NAVI__iM";
    internal record Layout(string Digest,int Width,int Height,int Center,int Jaw,int Neck,int Last,bool OriginalAlpha,int JawLeft,int JawRight,params (int Y,int L,int R)[] Rows);
    static readonly Dictionary<string,Layout> layouts=new(StringComparer.Ordinal){
        ["nesto"]=new("6640A3A193155386B95A93BF19351FE1EE30A83C798200017BD126D5FB89CFF4",789,314,432,232,416,251,false,32,22,
            (12,407,445),(23,388,482),(43,373,522),(74,362,545),(100,361,559),(119,366,540),(133,366,526),(151,365,520),(179,384,507),(190,373,495),(211,369,489),(224,370,476),(236,371,458),(247,367,438),(263,368,430)),
        ["Kunana"]=new("FAEF13DF1151610EBBF152142EF5F7BADB2F90E17D9F1E960F6E81553B529B40",1013,440,578,354,576,368,false,29,33,
            (45,550,577),(51,524,590),(72,487,647),(103,471,675),(154,461,690),(198,456,705),(228,451,708),(254,458,701),(278,468,681),(291,470,663),(315,480,663),(346,492,660),(371,503,624),(379,515,612),(390,549,568)),
        ["Oath"]=new("CB1DA084F685CC1165E8DB3A3B31006485CE23134C3A4ED9A8700C043E36DDF8",635,235,295,179,292,190,false,22,22,
            (9,279,310),(18,256,331),(37,240,348),(61,227,357),(96,224,362),(118,232,354),(130,256,338),(145,261,335),(156,267,322),(167,263,319),(179,267,318),(190,271,310)),
        ["nkl"]=new("CA9F1BCB26F255CFAB175B440709DAAEF75ABDA90D9F6D9953C4DBA0F60C9AF5",237,213,122,144,119,164,false,29,25,
            (30,116,130),(34,101,141),(46,89,155),(62,82,161),(81,83,161),(88,76,168),(106,80,164),(114,86,158),(130,92,148),(144,93,145),(158,92,144),(164,96,142)),
        ["__ztk"]=new("379AF82B9D29AE86FF2AA739F73183BBB7AE8EAFA580D97C36C7C18D9A33ACAC",200,200,99,167,96,179,false,31,26,
            (9,94,114),(15,76,131),(35,61,142),(51,53,149),(87,55,145),(91,46,145),(113,51,143),(121,56,143),(143,59,137),(155,62,131),(167,67,126),(179,81,114)),
        ["John_Sweezy"]=new("83184562D79E1E7E8E944BDDA0C71DC60AC0CB629030B5E47C561C8E23C0C77B",215,260,106,191,100,213,true,39,39,
            (4,0,214),(191,0,214),(213,0,214)),
        ["abiraju"]=new("7EBAAE0C0F4F782CCB26DF777AB6A5CE21F2695EBEEB607E489B5707632ACF77",427,285,251,215,257,236,false,36,33,
            (58,247,269),(61,231,283),(68,212,296),(80,204,306),(97,198,315),(119,196,319),(139,198,317),(154,200,308),(174,202,303),(194,213,289),(207,218,285),(215,230,282),(224,241,281),(236,240,272)),
        ["HighKitty"]=new("99F7B9B28C38F849A51FCF4ED49FC8A27FDC092FD154043AF6DEC5A9EB5F0D84",353,296,199,230,203,248,false,36,29,
            (108,173,187),(112,153,198),(125,136,211),(147,125,222),(164,120,225),(184,125,226),(191,121,222),(196,124,218),(199,131,216),(205,133,221),(213,136,222),(221,141,224),(226,146,227),(230,153,226),(234,173,224),(238,179,223),(248,184,221),(254,193,215)),
        ["juliano"]=new("F801060ED3CC61C6B59BA7B5B09A68F3D9CBC3EA7498E801926BBE4835AC30D2",220,282,106,131,105,155,true,58,58,
            (4,0,219),(131,0,219),(155,0,219)),
        ["Kame"]=new("E3B762593C079F8AA376F75DC7FD7D6D2A37AEB97F191293BBD300992261CF5E",311,486,160,320,158,418,true,27,30,
            (8,0,310),(320,0,310),(418,0,310)),
        ["Kat"]=new("1E219ECF420D42E548A6BB830A364990B4EB5E8BECF9CB28980D84F24474BD7E",144,219,61,89,61,105,false,59,61,
            (13,55,72),(17,47,82),(28,34,93),(49,24,98),(71,17,101),(86,12,105),(96,9,108),(105,7,111)),
        ["KQLY"]=new("98B5EB6EC71130CE794E70E28EF940FD98F91920C9BB54A1D2C0BEB02C3726DA",173,200,86,129,84,153,false,31,34,
            (20,71,81),(25,57,99),(36,48,119),(49,43,130),(67,42,137),(84,47,132),(91,48,137),(97,46,136),(107,44,132),(119,49,133),(127,56,126),(136,57,109),(153,62,107)),
        ["sf"]=new("6E9DAB6C1B4970A782070A0F288373B7BF73E4B3DAD016230B8E769832502CD6",264,271,102,240,111,245,false,38,19,
            (49,70,94),(54,53,112),(70,33,133),(86,18,146),(111,9,162),(129,7,168),(151,5,170),(170,16,167),(189,10,160),(199,19,155),(213,21,145),(224,28,139),(240,40,130),(253,42,121),(267,47,113)),
        ["Terryyy"]=new("CC803680B68421445C3EC310EBC5A05802B2FAD608011262B4E6E99B07C672AF",367,330,268,262,274,286,false,31,27,
            (124,241,266),(130,222,286),(145,205,301),(168,192,319),(186,190,325),(202,193,322),(214,198,325),(230,207,317),(245,219,312),(259,230,305),(264,240,299),(271,243,302),(286,252,304))
    };
    internal static Layout For(string name,string path){
        if(!layouts.TryGetValue(name,out var layout)||!File.Exists(path))return null;
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)))==layout.Digest?layout:null;
    }

    internal static Image Place(Image head,Image body,Image mask,Layout shape){
        if(head.W!=shape.Width||head.H!=shape.Height||body.W!=400||body.H!=417||body.W!=mask.W||body.H!=mask.H)
            throw new InvalidDataException($"Unexpected fragment resolution {head.W}x{head.H} expected {shape.Width}x{shape.Height} on {body.W}x{body.H} mask {mask.W}x{mask.H}");
        var dst=(byte[])body.P.Clone();
        // Discard the unused JPEG edge colour under transparent pixels.
        for(int i=0;i<dst.Length;i+=4)if(dst[i+3]==0)dst[i]=dst[i+1]=dst[i+2]=0;
        var rows=shape.Rows;
        bool side=shape.Width==353;
        int jaw=shape.Width switch {789=>143,1013=>140,635=>142,200=>141,215=>128,_=>side?138:133};
        float scale=(shape.Jaw-rows[0].Y)/(float)(jaw-9);
        int next=1;
        for(int y=9;y<=196;y++){
            float lower=Math.Clamp((y-jaw)/(float)(149-jaw),0,1);
            float sy=y<jaw?rows[0].Y+(y-9)*scale:shape.Jaw+Math.Min(1,(y-jaw)/(float)((shape.Width==635?155:174)-jaw))*(shape.Last-shape.Jaw);
            while(next<rows.Length-1&&rows[next].Y<sy)next++;
            var a=rows[next-1];var b=rows[next];
            float t=(sy-a.Y)/(b.Y-a.Y);
            float left=a.L+(b.L-a.L)*t,right=a.R+(b.R-a.R)*t;
            int y0=(int)sy;
            float v=sy-y0;
            for(int x=85;x<320;x++){
                int i=4*(y*body.W+x);
                if(y>=149&&mask.P[i+2]<10)continue;
                float sx=shape.Center+(x-202)*scale;
                if(shape.Width==789){
                    float shift=Math.Clamp((y-77)/61f,0,1);
                    sx+=shift*(415-shape.Center);
                }
                
                float center=Math.Clamp((float)shape.Neck,left+1,right-1);
                float atNeck=center+(x-202)*Math.Min(scale*.62f,Math.Min(center-left,right-center)/37f);
                // Do not magnify the beard or flare the ends of the hair while
                // mapping the skin to the collar. Only warp the central strip.
                int distance=Math.Abs(x-202);
                bool hair=shape.JawLeft>45;
                float mix=hair?Math.Clamp((42-distance)/10f,0,1):1;
                sx+=lower*mix*(atNeck-sx);
                if(sx<0||sx>=head.W-1||sx<left||sx>right)continue;
                float coverage=Math.Clamp(Math.Min(sx-left,right-sx)/scale+.35f,0,1);
                int x0=(int)sx;
                float u=sx-x0;
                int j=(y0*head.W+x0)*4;
                float Sample(int index){
                    int k=j+index,n=k+head.W*4;
                    var p=head.P;
                    return (1-v)*(p[k]*(1-u)+p[k+4]*u)+v*(p[n]*(1-u)+p[n+4]*u);
                }
                if(shape.OriginalAlpha)coverage*=Sample(3)/255f;
                if(y>=jaw){
                    int extent=x<202?shape.JawLeft:shape.JawRight;
                    float blend=hair?Math.Clamp((y-142)/7f,0,1):lower;
                    float limit=extent+(33-extent)*blend;
                    coverage*=Math.Clamp(limit-distance+.5f,0,1);
                }
                if(coverage<=0)continue;
                if(y>=149)coverage*=mask.P[i+2]/255f;
                float baseWeight=dst[i+3]/255f*(1-coverage);
                float alpha=coverage+baseWeight;
                for(int c=0;c<3;c++)dst[i+c]=(byte)Math.Clamp((int)MathF.Round((coverage*Sample(c)+baseWeight*dst[i+c])/alpha),0,255);
                dst[i+3]=(byte)MathF.Round(255*alpha);
            }
        }
        return new(dst,body.W,body.H);
    }
}
using static Bone22.Fabric;
namespace Bone22;

// Rebuild the cloth mask for the actual photo when the shipped mask belongs
// to another season. Do not estimate any head placement on a full portrait.
internal static class Cutout {
    // Calibrated against the exact local image, never against a nickname alone.
    internal static Image Tailored(Image photo,byte[] raw,string name){
        if(name.Equals("0zMAS",StringComparison.OrdinalIgnoreCase)&&photo.W==563&&photo.H==586&&
           Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw))=="84490C3A5451A792CF1234F945DC6EC6134C03CE6D2AC4086E77B913B8C635C3"){
            var cover=Trace(photo,name);
            for(int y=305;y<=435;y++)for(int x=92;x<475;x++){
                int i=(y*photo.W+x)*4;
                if(photo.P[i+3]==0)continue;
                if(x>310&&y<336&&photo.P[i]<photo.P[i+1]+68&&photo.P[i+2]<85){cover.P[i]=255;continue;}
                int r=photo.P[i],g=photo.P[i+1],b=photo.P[i+2];
                if(y>=335&&y<416&&x<167||r>85&&r>g+6&&r>b+8||(x-244)*(x-244)*.26+(y-331)*(y-331)<=99||x>=228&&x<253&&y>=331&&y<=375)cover.P[i]=0;
                else if(y>=336&&y<347&&r<50&&b>r&&x<345)cover.P[i]=255;
            }
            return cover;
        }
        if(photo.W!=400||photo.H!=417||name.ToLowerInvariant() is not ("pr" or "b1t" or "kyousuke" or "910"))return null;
        int kind=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw)) switch{
            "E818C60FCB2E47ACED65FF00EED957CFFD87F20AEAC57B5FF335B248AFF101E3"=>1,
            "6BCF2CD73FC4AC6A5FC79EEDE7852FDF9182D2741D604700829DCBA6C6C18ACD"=>2,
            "CA641044931BA030086CC2F839B41A3294054413880F0D3792EAD6790A7AC4C9"=>3,
            "FC8E7023D60B4D8797F6BF37B25C72E5A76FAEA236A1ABE7D9864C8D85E8E6DE"=>4,
            _=>0
        };
        if(kind==0)return null;
        int w=photo.W;
        var pixels=new byte[photo.P.Length];
        for(int y=125;y<photo.H;y++)for(int x=0;x<w;x++){
            int i=(y*w+x)*4;
            if(photo.P[i+3]==0)continue;
            bool cloth;
            if(kind==1){
                int dx=Math.Abs(x-201);
                int seam=x<201?144:146;
                if(dx<=34)seam=(int)(176-16*Math.Pow(dx/30d,1.3));
                bool red=photo.P[i]>photo.P[i+1]*1.65&&photo.P[i+1]<65&&photo.P[i]>58;
                if(dx>=26&&dx<39&&y<178&&y>=132&&red)seam=y;
                bool inBody=x>=125-Math.Max(y-321,0)*.155&&x<=279+Math.Max(y-331,0)*.102;
                int r=photo.P[i],g=photo.P[i+1],b=photo.P[i+2];
                bool maroon=r>g*1.62+6&&b>g*.63&&r>b+8;
                double cuff=(x<201?279:283)-.004*Math.Pow(dx-98,2);
                cloth=(y>=seam||y>=130&&dx>=17&&y>=169-Math.Max(0,dx-19)*1.6&&maroon)&&(inBody||y<=cuff||y>340||dx>62&&y>=275&&dx<=82&&maroon&&b>g*1.3);
            }else if(kind==4){
                int dx=Math.Abs(x-200);
                int seam=dx<34?(int)(164-27*Math.Pow(dx/34d,1.35)):129;
                bool torso=x>=121-(y-291)*.07&&x<=278+(y-287)*.056;
                bool skin=photo.P[i]>photo.P[i+1]+12&&photo.P[i+1]>22&&photo.P[i+2]>12;
                cloth=y>=seam&&(y<275+.21*(134-dx)||torso);
                if(y>270&&y<=288&&x>=92&&x<=119)cloth=y<=281+(x-92)*.26;
                if(dx<=34&&y<=164&&skin)cloth=false;
                if(dx>74&&y>(x<180?282:276)&&skin&&photo.P[i+2]>26&&photo.P[i+2]>photo.P[i+1]*.43)cloth=false;
            }else if(kind==2){
                int dx=Math.Abs(x-199);
                int seam=dx<34?(int)(191-1.18*dx):148;
                int left=(int)(115-.065*(y-330)),right=(int)(280+.085*(y-330));
                cloth=y>=seam&&((x>=left&&x<=right)||y<(x<199?322:330)-.006*Math.Pow(dx-92,2));
            }else{
                int dx=Math.Abs(x-198);
                int seam=dx<38?(int)(201-40*Math.Pow(dx/38d,2.4)):157;
                if(dx>=28&&y<176&&photo.P[i+1]>87&&photo.P[i+2]<photo.P[i+1]*.75)seam=154;
                bool torso=dx<94-8*Math.Sin(Math.Clamp((y-304)/115d,0,1)*Math.PI);
                cloth=y>=seam&&(torso||y<308-.36*(dx-88));
            }
            if(cloth)pixels[i]=255;
        }
        return new(pixels,w,photo.H);
    }
    internal static Image Trace(Image photo,string id){
        var rgba=photo.P;
        int w=photo.W,h=photo.H;
        if(w<100||h<160)throw new InvalidDataException("Tiny source");
        int[] lo=new int[h],hi=new int[h];
        var pixels=new byte[rgba.Length];
        int top=h,span=0;
        for(int y=0;y<h;y++){
            int l=0,r=w-1;
            while(l<w&&rgba[(w*y+l)*4+3]<120)l++;
            while(r>l&&rgba[(w*y+r)*4+3]<120)r--;
            lo[y]=l;hi[y]=r;
            if(r-l>w*.06)top=Math.Min(top,y);
            if(y>h*.4)span=Math.Max(span,r-l);
        }
        if(top>h*.38||span<w*.35)throw new InvalidDataException("No bust silhouette");
        int H=h-top;
        int neck=top+H/3;
        double best=double.MaxValue;
        // The narrowest stable span below the cheeks with flaring shoulders below it.
        for(int y=top+H/4;y<top+H*.47;y++){
            int dy=H/11;
            int width=hi[y]-lo[y];
            if(width<.075*w||width>.43*w)continue;
            double cost=width+.35*Math.Abs(y-top-H*.345)-.32*(hi[y+dy]-lo[y+dy]);
            if(cost<best){best=cost;neck=y;}
        }
        int cx=Math.Clamp((lo[neck]+hi[neck])/2,w*35/100,w*65/100);
        int half=Math.Clamp((hi[neck]-lo[neck])/2,w/17,w/8);
        int start=Math.Clamp(neck+H/80,h/4,h*49/100);
        // Where the source photo shows a collar, follow the skin boundary rather than a fixed V.
        bool Skin(int i){
            int r=rgba[i],g=rgba[i+1],b=rgba[i+2];
            return r>=52&&r-g>=7&&r>b+8&&g>23&&b>12&&g>=b-14&&
                r-g<Math.Min(99,g*.82+19)&&r<2.1*b+26&&rgba[i+3]>35;
        }
        int end=start+H/15;
        for(int y=start;y<Math.Min(h/2+H/20,start+H/7);y++){
            int n=0;
            for(int x=cx-w/55;x<=cx+w/55;x++)if(Skin(4*(y*w+x)))n++;
            if(n>=w/62)end=y+1;
        }
        end=Math.Clamp(end,start+H/38,start+H/9);
        bool pr=id.Equals("PR",StringComparison.OrdinalIgnoreCase)&&w==400&&h==417;
        if(pr){cx=202;start=134;end=181;half=33;}
        int[] boundary=new int[w];
        for(int x=0;x<w;x++){
            double t=Math.Clamp(Math.Abs(x-cx)/(double)half,0,1);
            int y0=(int)Math.Round(start+(end-start)*(1-Math.Pow(t,1.8)));
            if(Math.Abs(x-cx)<half*1.17){
                int y=Math.Max(start-H/35,y0-H/23);
                int max=Math.Min(end+H/80,y0+H/23);
                for(;y<max;y++){
                    int i=(y*w+x)*4;
                    if(Skin(i)&&Skin(i-4*w))y0=y+1;
                }
            }
            boundary[x]=y0;
        }
        // Keep connected forearms, including crossed arms. Do not classify a red or
        // yellow printed logo as skin merely because of a single warm pixel.
        var flags=new byte[w*h];
        var queue=new Queue<int>();
        for(int y=h*49/100;y<h;y++)for(int x=1;x<w-1;x++){
            int k=y*w+x;
            int i=k*4;
            if(!Skin(i)||rgba[i]-rgba[i+1]<15||rgba[i+1]>185&&rgba[i]-rgba[i+1]<25)continue;
            flags[k]=1;
            if(y>h*.55&&(x-lo[y]<w*.09||hi[y]-x<w*.09||y==h-1&&Math.Abs(x-cx)>w*.19)){
                flags[k]=2;queue.Enqueue(k);
            }
        }
        void Mark(int at){
            if((uint)at<(uint)flags.Length&&flags[at]==1){flags[at]=2;queue.Enqueue(at);}
        }
        while(queue.TryDequeue(out int k)){Mark(k-1);Mark(k+1);Mark(k-w);Mark(k+w);}
        // Keep watch straps and tattoo gaps between two forearms intact.
        for(int y=h/2;y<h*9/10;y++){
            int l=-1,filled=0;
            for(int x=0;x<w;x++){
                int k=y*w+x;
                if(flags[k]!=2)continue;
                if(l>=0&&x-l<w*.11&&filled>w*.05)
                    for(int j=l+1;j<x;j++)flags[y*w+j]=2;
                l=x;filled++;
            }
        }
        // Stop a skin-coloured jersey from swallowing the entire torso.
        bool beige=flags.Count(v=>v==2)>span*h*.16;
        for(int y=Math.Max(h/4,start-H/32);y<h;y++){
            for(int x=0;x<w;x++){
                int k=y*w+x,i=k*4;
                if(rgba[i+3]<42||y<boundary[x]||flags[k]==2&&(!beige||Math.Abs(x-cx)>span*.32&&y>h*.64))continue;
                // The shirt starts where the side silhouette clears the neck.
                if(y<start+H/15&&Math.Abs(x-cx)<half*1.35&&Skin(i)&&y<end+H/90)continue;
                if(y>h*.68&&Math.Abs(x-cx)>span*.29&&Skin(i)&&rgba[i]-rgba[i+1]>=14)continue;
                pixels[i]=255;
            }
        }
        return new(pixels,w,h);
    }
}
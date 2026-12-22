namespace Bone22;

// CPU-only. All coordinates in the source files start at the upper left.
internal static class Fabric {
    internal record Image(byte[] P,int W,int H){ internal bool DrapedHair; }
    internal record Cut(Image Art,int X,int Top,int Half,int Depth,int Sleeve,int Left,int Right,bool Round=false);
    static int Id(Image f,int x,int y)=>4*(y*f.W+x);
    static int Edge(Cut d,int x){
        var t=Math.Min(1,Math.Abs(x-d.X)/(double)d.Half);
        return (int)Math.Round(d.Top+d.Depth*(d.Round?Math.Sqrt(1-t*t):1-t));
    }
    // Raw 2.1 layers already have a transparent neckline. Locate the real sleeve
    // midpoint instead of treating a donor's arms as part of the printable cloth.
    internal static Cut Template(byte[] data,int top,int opening,int depth){
        var a=new Image(data,400,417);
        int start=Math.Clamp(top+depth+20,170,290),end=Math.Min(384,top+225);
        int left=399,right=0,hem=top+152;
        for(int y=start;y<end;y++){
            int l=0,r=399;
            while(l<196 && data[Id(a,l,y)+3]<128)l++;
            while(r>204 && data[Id(a,r,y)+3]<128)r--;
            if(y>start+36 && l>left+8 && r<right-8){hem=y-5;break;}
            left=Math.Min(left,l);right=Math.Max(right,r);
        }
        int cx=Math.Clamp((left+right)/2,180,220);
        if(hem<start+30||hem>389)hem=Math.Clamp(top+148,start+18,390);
        int h=Math.Clamp((int)((right-left)*.29),56,103);
        return new(a,cx,top,Math.Clamp(opening/2,24,64),depth,hem,cx-h,cx+h);
    }

    // Only keep the uniform pixels from a history portrait. No face pixels are
    // read when fitting one player's shirt to another.
    internal static void Isolate(Cut d){
        var a=d.Art;
        for(int y=0;y<a.H;y++)
        for(int x=0;x<a.W;x++){
            if(y<Edge(d,x)||y>=d.Sleeve&&(x<d.Left||x>d.Right))Array.Clear(a.P,Id(a,x,y),4);
        }
    }

    // A filename alone is not a match. Some facepacks use the same nick
    // for a different season or put the player's shoulders in another pose.
    internal static bool Matches(Image photo,Image mask){
        if(photo.W!=mask.W||photo.H!=mask.H)return false;
        int n=0,error=0;
        for(int y=photo.H/2;y<photo.H;y+=2)for(int x=0;x<photo.W;x+=2){
            int i=Id(photo,x,y);
            bool original=photo.P[i+3]>=128,covered=mask.P[i]>127||mask.P[i+1]>127||mask.P[i+2]>127;
            if(covered)n++;
            if(original!=covered)error++;
        }
        return n>500&&error<n*.027;
    }
    // Restore cuff and seam pixels that were previously lost to mask thresholds.
    // Arms remain protected. Trace their connected interior instead of erasing
    // everything outside the first green pixel, including the remaining sleeve.
    static void Refine(Image photo,byte[] m,bool pieces){
        int w=photo.W,h=photo.H,c=w/2;
        var p=photo.P;
        bool Shirt(int i)=>m[i]>120&&m[i+1]<125&&m[i+2]<130;
        bool Skin(int i){
            int r=p[i],g=p[i+1],b=p[i+2];
            return r>=33&&r-g>=3&&r-b>=6&&g>=b-12&&r<g*1.95+10&&r<2*b+47&&g>b*.68;
        }
        void Add(int i){m[i]=255;m[i+1]=m[i+2]=0;}
        for(int y=h*3/10;y<h;y++){
            for(int x=1;x<w-1;x++){
                int i=(y*w+x)*4;
                if(p[i+3]==0||Shirt(i))continue;
                int dx=Math.Abs(x-c);
                if(dx<w*.155)continue;
                bool side=dx>w*.23;
                bool skin=Skin(i);
                if(!pieces&&m[i+1]>165)continue;
                bool ink=p[i]>p[i+1]*1.8+20||p[i+1]>p[i]+20||p[i+2]>p[i]+25||
                    p[i]>p[i+2]+55&&p[i+1]>p[i+2]+50&&Math.Abs(p[i]-p[i+1])<61;
                if(skin&&!ink||!pieces&&skin)continue;
                if(!pieces&&y>h*.59&&side&&(!ink||p[i+1]<65||skin))continue;
                if(pieces&&m[i+1]>140&&!ink&&y>h*.55&&
                   (y>=h*.77||skin||p[i]>p[i+2]+4||!Shirt(i-w*(h/46)*4)))continue;
                int span=pieces?w/27:ink?3:2;
                int dir=x<c?4:-4;
                for(int s=1;s<=span;s++){
                    int j=i+dir*s;
                    if(p[j+3]==0)break;
                    if(!Shirt(j)&&!Shirt(i-s*4*w))continue;
                    Add(i);break;
                }
            }
        }
        if(!pieces)return;
        // The bottom of several head cutouts is just an extended final
        // scanline. A shallow crew neck covers that padding instead of exposing it.
        int top=h/4;
        for(int x=c-w/6;x<=c+w/6;x++){
            int y=top,last=h*56/100;
            while(y<last&&m[(y*w+x)*4+2]<100)y++;
            int end=y;
            while(end<last&&m[(end*w+x)*4+2]>50)end++;
            if(end-y<2)continue;
            int edge=y+(int)Math.Round((end-y)*.48);
            for(int k=edge;k<end;k++){
                int i=4*(k*w+x);
                if(p[i+3]>0&&m[i+2]>45)Add(i);
            }
        }
    }
    internal static byte[] Fit(Image source,Image mask,Cut d,int shade,bool pieces=false,bool tailored=false){
        int w=source.W,h=source.H;
        if(w!=mask.W||h!=mask.H||w<100||h<160||source.P.Length!=w*h*4||mask.P.Length!=w*h*4)
            throw new InvalidDataException("Mismatched uniform mask");
        var a=d.Art;
        var p=source.P;
        var target=(byte[])p.Clone();
        var m=(byte[])mask.P.Clone();
        var line=new int[w];
        Array.Fill(line,h);
        int x0=w,x1=0,y0=h,sleeve=0,inside=0,misaligned=0;
        bool Cloth(int i)=>m[i]>120&&m[i+1]<125&&m[i+2]<130;
        if(!tailored)Refine(source,m,pieces);
        for(int y=h/4;y<h;y++)
        for(int x=0;x<w;x++){
            int i=(y*w+x)*4;
            if(!Cloth(i))continue;
            inside++;
            if(p[i+3]<45)misaligned++;
            line[x]=Math.Min(line[x],y);
            x0=Math.Min(x0,x); x1=Math.Max(x1,x); y0=Math.Min(y0,y);
        }
        if(inside<w*h/10||misaligned>inside/13||y0>=h*.64||x1-x0<w*.35)throw new InvalidDataException("No matching shirt silhouette");
        // Suppress isolated notches in the projected texture while retaining
        // the full-resolution outline in the mask.
        if(!tailored){
            int[] sorted=new int[9];
            var heights=(int[])line.Clone();
            for(int x=x0+4;x<=x1-4;x++){
                Array.Copy(heights,x-4,sorted,0,9);
                Array.Sort(sorted);
                line[x]=Math.Clamp(sorted[4],heights[x]-10,heights[x]+10);
            }
        }
        // The first visible texel under hair may be below a crossed arm.
        // Project the covered chest at shoulder height to avoid repeating the badge.
        if(mask.DrapedHair)for(int x=97;x<=149;x++)line[x]=Math.Min(line[x],y0+12);
        int cx=(x0+x1)/2;
        for(int y=h-1;y>y0;y--){
            if(Cloth(Id(source,x0+(x1-x0)/12,y))||Cloth(Id(source,x1-(x1-x0)/12,y))){sleeve=y;break;}
        }
        sleeve=Math.Clamp(sleeve,y0+(h-y0)*49/100,y0+(h-y0)*4/5);
        var left=new int[h];var right=new int[h];
        for(int y=y0;y<h;y++){
            int l=cx,r=cx;
            if(y>sleeve+5){
                while(l>1&&Cloth(Id(source,l-1,y)))l--;
                while(r<w-2&&Cloth(Id(source,r+1,y)))r++;
            }
            left[y]=cx-l>30?l:cx-(int)((x1-x0)*.3);
            right[y]=r-cx>30?r:cx+(int)((x1-x0)*.3);
        }
        int neckL=cx,neckR=cx;
        for(int x=Math.Max(0,cx-w/6);x<=Math.Min(w-1,cx+w/6);x++){
            if(line[x]<line[neckL]&&x<cx)neckL=x;
            if(line[x]<line[neckR]&&x>cx)neckR=x;
        }
        if(neckR-neckL<w/10||neckR-neckL>w*.31){neckL=cx-w/11;neckR=cx+w/11;}
        int mid=(neckL+neckR)/2;
        int widestL=d.X,widestR=d.X;
        for(int y=d.Top+d.Depth+3;y<d.Sleeve;y++){
            int l=0,r=a.W-1;
            while(l<d.X&&a.P[Id(a,l,y)+3]<150)l++;
            while(r>d.X&&a.P[Id(a,r,y)+3]<150)r--;
            widestL=Math.Min(widestL,l);widestR=Math.Max(widestR,r);
        }
        if(widestR-widestL<a.W/3)throw new InvalidDataException("Empty shirt");
        var edge=new int[a.W];
        for(int x=0;x<a.W;x++){
            int y=Math.Max(0,d.Top-12);
            while(y<d.Sleeve&&a.P[Id(a,x,y)+3]<170)y++;
            edge[x]=y;
        }
        // Filter single-row jitter from the edges of the waist.
        int[] Smooth(int[] rows){
            int start=Math.Min(h-1,sleeve+12);
            var filtered=new int[h];
            for(int y=start;y<h;y++){
                int low=Math.Max(start,y-8),high=Math.Min(h-1,y+8),sum=0;
                for(int k=low;k<=high;k++)sum+=rows[k];
                filtered[y]=(sum+(high-low)/2)/(high-low+1);
            }
            return filtered;
        }
        left=Smooth(left);right=Smooth(right);
        // Resolve the donor's alpha in each horizontal span. Never sample bare arms below its cuffs.
        int changed=0;
        var bottom=new int[a.W];
        for(int x=0;x<a.W;x++){
            int last=x>=d.Left&&x<=d.Right?a.H-1:Math.Min(a.H-1,d.Sleeve-2);
            while(last>d.Top && a.P[Id(a,x,last)+3]<160)last--;
            bottom[x]=last;
        }
        for(int y=y0;y<h;y++){
            // The body and the sleeves have different widths. Blend over the
            // chest, never squeeze a whole sponsor mark into the last 16 rows.
            double phase=Math.Clamp((y-y0)/(double)Math.Max(1,sleeve-y0),0,1);
            double centerBlend=phase*phase*(3-2*phase);

            for(int x=x0;x<=x1;x++){
                int i=Id(source,x,y);
                if(!Cloth(i)||p[i+3]==0)continue;
                double shoulder=d.X+(x-mid)*(double)(widestR-widestL-5)/(x1-x0);

                double blend=(double)Math.Clamp((y-y0)/((sleeve-y0)*.8),0,1);
                double neck=d.X+(x-mid)*(2d*d.Half)/(neckR-neckL);
                double neckZone=Math.Clamp((w*.096-Math.Abs(x-mid))/(w*.024),0,1);
                double weight=neckZone*(1-blend)*.32;
                neck=shoulder+Math.Clamp(neck-shoulder,-a.W*.024,a.W*.024);
                double u=shoulder+(neck-shoulder)*weight;
                int index=Math.Min(h-1,Math.Max(y-16,sleeve+12));
                int trunkL=left[index],trunkR=right[index];
                trunkL=Math.Clamp(trunkL,cx-(int)((x1-x0)*.35),cx-(int)((x1-x0)*.266));
                trunkR=Math.Clamp(trunkR,cx+(int)((x1-x0)*.266),cx+(int)((x1-x0)*.35));
                // A crossed arm often hides the first part of the torso.
                // Keep one consistent print projection from chest to hem.
                trunkL=Math.Min(trunkL,Math.Max(x0,left[h-3]));
                trunkR=Math.Max(trunkR,Math.Min(x1,right[h-3]));
                double torsoU=d.Left+(x-trunkL)*(double)(d.Right-d.Left)/Math.Max(1,trunkR-trunkL);
                double outer=Math.Clamp(Math.Max(trunkL-x,x-trunkR)/(.105*w),0,1);
                double mapped=torsoU+(shoulder-torsoU)*outer;
                u=Math.Clamp(u+(mapped-u)*centerBlend,widestL+2,widestR-2);
                int ux=(int)u;
                double top=edge[ux]+(edge[ux+1]-edge[ux])*(u-ux);
                double rate=(y-line[x])/(double)Math.Max(1,sleeve-line[x]);
                double v=y<=sleeve?top+1+(d.Sleeve-3-top)*Math.Clamp(rate,0,1)
                    :d.Sleeve-2+(y-sleeve)*(double)(a.H-d.Sleeve)/(h-sleeve);
                // The torso is one continuous projection, even behind crossed arms.
                // Match the neck to the nearest opaque texel and fade its offset
                // to zero by the chest line. This never repeats a line of texels.
                if(y<sleeve){
                    double slope=(d.Sleeve-3-d.Top)/(double)Math.Max(1,sleeve-y0);
                    double plane=d.Top+(y-y0)*slope;
                    double offset=top+3-(d.Top+(line[x]-y0)*slope);
                    double falloff=Math.Max(a.W*.067,Math.Abs(offset)*1.3);
                    double factor=1-Math.Clamp((y-line[x])*slope/falloff,0,1);
                    double clothV=plane+offset*factor;
                    if(offset>0&&neckZone>.01){
                        double dist=(y-line[x])*slope;
                        double correction=Math.Min(offset,Math.Max(0,dist-14)*.45);
                        clothV+=(top+3+dist-correction-clothV)*neckZone;
                    }
                    double distance=(y-line[x])*slope;
                    double protectPrint=Math.Clamp((distance-2)/11,0,1)*Math.Clamp((Math.Abs(u-d.X)/a.W-.059)/.034,0,1);
                    double planeStart=d.Top+Math.Max(0, d.Depth*.155)*(1-phase);
                    double printed=Math.Max(planeStart+(y-y0)*slope,top+1+distance*.39);
                    clothV+=(printed-clothV)*protectPrint;
                    v=clothV+(v-clothV)*outer;
                }
                if(y>=sleeve-3&&(u<d.Left||u>d.Right))v=Math.Min(v,d.Sleeve-3);
                if(u<d.Left||u>d.Right)v=Math.Min(v,bottom[ux]-1);
                v=Math.Clamp(v,1,a.H-2);
                int vy=(int)v;
                for(int j=0;j<a.W/3&&a.P[Id(a,ux,vy)+3]<180;j++){
                    if(ux==d.X){if(vy>=a.H-2)break;v=++vy;}
                    else{ux+=Math.Sign(d.X-ux);u=ux;}
                }
                int k=Id(a,ux,vy);
                if(a.P[k+3]<100)continue;
                double dx=u-ux,dy=v-vy;
                int b=k+a.W*4;
                for(int z=0;z<3;z++){
                    double upper=a.P[k+z]+dx*(a.P[k+4+z]-a.P[k+z]);
                    double lower=a.P[b+z]+dx*(a.P[b+4+z]-a.P[b+z]);
                    target[i+z]=(byte)Math.Clamp((int)(upper+(lower-upper)*dy+.5),0,255);
                }
                if(shade!=0){
                    double grey=target[i]*.26+target[i+1]*.6+target[i+2]*.14;
                    if(grey>15&&grey<222){
                        double t=Math.Min(1,Math.Min((grey-15)/26,(222-grey)/32));
                        double tone=shade==1?23+grey*.27:109+grey*.59;
                        for(int z=0;z<3;z++)target[i+z]=(byte)Math.Clamp(target[i+z]*(1-t)+(tone+z*4)*t,0,255);
                    }
                }
                changed++;
            }
        }
        if(changed<inside*.8)throw new InvalidDataException("Unreliable cloth fit");
        return target;
    }
}
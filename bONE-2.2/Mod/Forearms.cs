using static Bone22.Fabric;
namespace Bone22;

// Reference curves for photos whose watches, coloured stage lights and
// tattoos break colour-based segmentation. Never reuse on another season.
internal static class Forearms {
    static readonly Dictionary<string,(int X,int Top,int Bottom)[]> covers=new(){
        ["2CFC3DF38020EB05C59A9195746E589282C25CB66E719B754AB4FC022B305C4C"]=new[]{
            (81,246,352),(100,250,362),(125,258,358),(128,258,358),(129,305,358),(137,298,358),(163,297,355),(200,303,351),(229,308,355),(244,307,355),(261,292,356),(268,291,356),(275,300,357),(276,254,357),(302,246,357),(318,242,350)},
        ["91936D8BDF5C30B8EC1246A2294B2C24A019ECCBC2CB005DC01616C32484C6FA"]=new[]{
            (35,275,347),(56,267,354),(74,268,355),(93,275,360),(94,292,360),(154,292,364),(196,287,365),(224,283,365),(236,277,365),(247,279,364),(255,288,363),(261,303,362),(262,272,362),(285,267,363),(310,266,357),(317,277,352)},
        ["A01C0ABBB39E70E9D24E047FF877063EC9BFE7D09127C342D85DF69E6D8864F3"]=new[]{
            (40,307,337),(47,295,344),(62,287,348),(82,289,351),(95,295,357),(120,309,364),(136,303,368),(148,299,372),(177,299,377),(203,295,378),(218,294,383),(236,290,376),(249,288,368),(260,288,353),(271,285,346),(287,279,338),(302,282,329),(310,293,315)},
        ["095974E9AB3C4C6D0454B2B510D5050541BF1D77907675DE48EA603F6EBB5F1A"]=new[]{
            (68,405,490),(73,396,496),(86,393,498),(90,385,500),(104,384,499),(112,366,499),(124,367,499),(135,373,499),(151,391,496),(160,405,494),(176,421,488),(203,420,484),(230,413,492),(254,409,499),(272,405,503),(305,404,505),(322,399,504),(354,396,501),(383,400,499),(406,413,486)},
        ["C9D5D0BEE0C9C49186C9D7B3448519D03B085FAD03E541698A958E959296D6F6"]=new[]{
            (41,427,500),(48,411,516),(71,397,528),(90,394,528),(104,395,528),(118,401,526),(124,409,525),(140,405,524),(160,409,520),(171,405,517),(189,407,511),(196,414,510),(221,420,503),(241,424,495),(265,424,503),(281,421,506),(294,403,509),(313,384,505),(327,376,504),(358,371,511),(362,381,500),(374,389,486),(387,397,466),(395,411,445)}
    };
    internal static void Adjust(string key, Image photo,byte[] m){
        var p=photo.P;
        int w=photo.W;
        void Set(int x,int y,bool show){
            int i=4*(y*w+x);
            if(p[i+3]==0)return;
            m[i]=(byte)(show?0:255);
            m[i+1]=(byte)(show?255:0);
            m[i+2]=0;
        }
        if(key=="522FF2CD8BE4F03F32E02D25882D8C2B54200169B74EB2D7F02E0DFE2725F924"){
            for(int y=720;y<=798;y++)for(int x=625;x<w;x++){
                int i=(y*w+x)*4;
                if(p[i+1]<p[i]*.55&&p[i]>76&&p[i+2]<p[i]*.4)Set(x,y,false);
            }
            return;
        }
        if(!covers.TryGetValue(key,out var rows))return;
        int n=1;
        for(int x=rows[0].X;x<=rows[^1].X;x++){
            while(rows[n].X<x)n++;
            var a=rows[n-1];var b=rows[n];
            double t=(x-a.X)/(double)(b.X-a.X);
            int top=(int)Math.Round(a.Top+t*(b.Top-a.Top)),bottom=(int)Math.Round(a.Bottom+t*(b.Bottom-a.Bottom));
            for(int y=(key[0]=='9'?197:photo.H/2);y<photo.H;y++){
                int i=(y*w+x)*4;
                if(p[i+3]==0)continue;
                bool keep=y>=top&&y<=bottom;
                if(key[0]=='A'&&x>=97&&x<148&&y<top&&p[i]>p[i+1]+20&&p[i+1]<98&&p[i+2]<80)keep=true;
                if(key[0]=='0'&&p[i+1]>p[i+2]+67&&p[i]>p[i+2]+110)keep=false;
                if(key[0]=='A'&&x>=255&&y>331&&p[i+2]<60&&p[i+1]<55&&p[i]>p[i+1]*1.8)keep=false;
                Set(x,y,keep);
            }
        }
        if(key[0]=='A')for(int y=165;y<303;y++)for(int x=92;x<251;x++){
            int i=4*(y*w+x);
            int r=p[i],g=p[i+1],b=p[i+2];
            bool hair=x<149&&x>(y<221?106:99)&&r>g+8&&g<136&&b<125
                &&!(r>g*2.7&&r>150&&b<50&&x<108);
            if(y>=277&&x>140||y>=289&&x<107)continue;
            bool neck=y<189-Math.Abs(x-171)*.50&&x>=143&&x<=211;
            bool strand=x>211&&x<=242&&y<194&&r>g+30&&g>b+10;
            Set(x,y,hair||neck||strand);
        }
        if(key[0]=='A'){
            // White polo tips beside the hair, and the red piping below the elbow.
            for(int y=164;y<=190;y++)for(int x=142;x<=280;x++){
                int i=4*(y*w+x);
                if((x<150||x>207)&&p[i+2]>210&&p[i+1]>214&&p[i]>212)Set(x,y,false);
            }
            for(int y=383;y<photo.H;y++)for(int x=55;x<308;x++)Set(x,y,false);
            for(int y=310;y<385;y++)for(int x=280;x<306;x++){
                int i=4*(y*w+x);
                if(p[i]>p[i+1]*2.2&&p[i+2]<65)Set(x,y,false);
            }
            for(int y=346;y<378;y++)for(int x=54;x<99;x++){
                int i=4*(y*w+x);
                if(p[i]>p[i+1]*2.8&&p[i+2]<50)Set(x,y,false);
            }
        }
        if(key[0]=='A')for(int y=368;y<407;y++)for(int x=86;x<180;x++){
            int i=4*(y*w+x);
            if(y>366+(x-110)*.2&&p[i]>p[i+1]*1.6)Set(x,y,false);
        }
        if(key[0]=='9')for(int y=143;y<=186;y++)for(int x=114;x<=219;x++){
            int i=(y*w+x)*4;
            int edge=166-(int)(Math.Pow((x-166)/42d,2)*16);
            Set(x,y,y<edge&&x>135&&x<207);
        }
    }
}
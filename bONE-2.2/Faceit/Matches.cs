using UnityEngine;
using UnityEngine.UIElements;
namespace Bone.Faceit;
internal sealed partial class Page {
    GameLine[] FilteredLog()=>mapFilter==""?log:log.Where(g=>g.Key==mapFilter).ToArray();
    void MatchPage(int dir){
        var to=Math.Clamp(matchPage+dir,0,Math.Max(0,(FilteredLog().Length-1)/5));
        if(matchPage==to||section!=0)return;
        matchPage=to;Render();
    }
    void Matches(VisualElement body,Row p,float height){
        float head=105+Math.Min(13,(H-1080)*.1083333f);
        StatsHead(body,p,head);
        float h=height*.31f;
        var chart=Card(body,".trend",0,head+15,712,h);
        T(chart,"Динамика Elo",24,0,325,57,19,Ink,3);
        if(log.Length>0)Plot(chart,p,h);
        else T(chart,EmptyHistory,24,57,664,h-69,17,Dim,0,1);
        var maps=Card(body,".mapStats",727,head+15,505,h);
        T(maps,"По картам",24,0,185,57,19,Ink,3);
        T(maps,"Все карты",380,0,101,57,15,mapFilter==""?Dim:Accent,1,2);
        Hit(maps,"all",376,6,108,46,()=>{mapFilter="";matchPage=0;Render();});
        var groups=log.GroupBy(m=>m.Key).OrderByDescending(g=>g.Count()).ToArray();
        if(groups.Length>4){
            int count=(groups.Length+3)/4;
            Link(maps,"mapPage",$"{mapPage+1} / {count}   ›",254,12,105,33,()=>{mapPage=(mapPage+1)%count;Render();});
        }
        if(groups.Length==0)T(maps,EmptyHistory,24,57,457,h-69,16,Dim,0,1);
        float size=(h-69)/4;
        for(int i=0;i<Math.Min(4,groups.Length-mapPage*4);i++){
            var group=groups[mapPage*4+i];string key=group.Key;
            int wins=group.Count(g=>g.Won),total=group.Count();
            var row=Box(maps,".mapStat",24,57+i*size,457,size,mapFilter==key?"273f4c":null);
            Box(row,"line",0,0,457,1,Line);
            MapIcon(row,key,4,(size-39)*.5f,39);
            T(row,group.First().Title,55,0,107,size,16,Ink,2);
            T(row,$"{wins} В · {total-wins} П",158,0,85,size,15,Dim,0,1);
            Box(row,"track",248,size/2-3,141,6,"424959",3);
            if(wins>0)Box(row,"wins",248,size/2-3,141f*wins/total,6,Mint,3);
            T(row,Pct(wins,total),391,0,62,size,16,Ink,2,2);
            Hit(row,"map"+i,0,0,457,size,()=>{mapFilter=mapFilter==key?"":key;matchPage=0;Render();});
        }
        float topY=head+h+30;
        var table=Card(body,".matches",0,topY,1232,height-topY);
        var list=FilteredLog();
        int pages=Math.Max(1,(list.Length+4)/5);
        matchPage=Math.Min(matchPage,pages-1);
        T(table,"История матчей",24,0,174,63,19,Ink,3);
        T(table,(mapFilter==""?"":list.FirstOrDefault()?.Title+" · ")+list.Length,201,0,434,63,16,Dim);
        for(int i=0;i<2;i++){
            int dir=i==0?-1:1;
            var button=Box(table,"matchNext",1085+91*i,15,32,32,Raised,5);
            Art(button,i==0?"caret-left":"caret-right",7,7,18,18,Dim);
            bool enabled=matchPage+dir>=0&&matchPage+dir<pages;
            if(!enabled)button.style.opacity=.4f;
            Hit(button,"page",0,0,32,32,()=>MatchPage(dir),enabled);
        }
        T(table,$"{matchPage+1} / {pages}",1117,0,59,63,15,Ink,1,1);
        var cols=Box(table,"columns",0,63,1232,43,"242a36");
        string[] labels={"Дата","Карта","Результат","Счёт","У / С / П","ADR","HS","Рейтинг","Elo"};
        int[] x={24,144,327,482,592,745,862,963,1082};
        int[] widths={116,180,146,104,168,124,96,110,88};
        for(int i=0;i<9;i++)T(cols,labels[i],x[i],0,widths[i],43,15,Dim,0,i<3?0:1);
        float rowH=(height-topY-106)/5;
        if(list.Length==0)T(table,EmptyHistory,24,106,1184,rowH*4,17,Dim,0,1);
        for(int i=0;i<Math.Min(5,list.Length-5*matchPage);i++){
            var g=list[5*matchPage+i];
            string color=g.Won?Mint:"ed9991";
            var row=Box(table,".matchRow",0,106+i*rowH,1232,rowH);
            var values=new[]{g.Stamp,g.Title,g.Won?"Победа":"Поражение",g.Score,$"{g.K} / {g.D} / {g.A}",Ratio(g.Damage,g.Rounds,1),Pct(g.Hs,g.K),g.Rating.ToString("F2",Ru),Signed(g.Delta)};
            Box(row,"line",0,rowH-1,1232,1,Line);
            MapIcon(row,g.Key,144,rowH/2-19,39);
            for(int j=0;j<9;j++){
                int inset=j==1?53:0;
                T(row,values[j],x[j]+inset,0,widths[j]-inset,rowH,17,j==0?Dim:j==2||j==8?color:Ink,j==0?0:j==1||j==2?2:j==3||j>6?4:1,j<3?0:1);
            }
            if(g.Details){
                Art(row,"caret-right",1191,rowH/2-9,18,18,Dim);
                Hit(row,"report"+i,0,0,1232,rowH,()=>Report(g));
            }
        }
    }
    Texture2D curve;
    Label pointLabel,changeLabel;
    readonly List<(float x,float y,string value)> points=new();
    int hovered=-1;
    void InspectPoint(){
        if(points.Count==0||detail==null||confirm||section!=0)return;
        var pos=Input.mousePosition;
        float x=(pos.x-width*.5f)/scale+960,y=(height*.5f-pos.y)/scale+H*.5f;
        int idx=-1;
        for(int i=0;i<points.Count;i++){
            float u=x-points[i].x,v=y-points[i].y;
            if(u*u+v*v<=100){idx=i;break;}
        }
        if(idx==hovered)return;
        hovered=idx;pointLabel.text=idx<0?"За период":points[idx].value;
        Visible(changeLabel,idx<0);
        pointLabel.style.width=idx<0?315:400;
    }
    string chartKey;
    void Plot(VisualElement chart,Row p,float height){
        int delta=log.Sum(g=>g.Delta);
        pointLabel=T(chart,"За период",286,0,315,57,15,Dim,0,2);
        changeLabel=T(chart,Signed(delta)+" Elo",601,0,87,57,16,delta>=0?Mint:"ed9991",2,2);
        var values=new int[log.Length+1];values[0]=p.Elo-delta;
        for(int i=1;i<values.Length;i++)values[i]=values[i-1]+log[log.Length-i].Delta;
        int min=10*(int)Math.Floor((values.Min()-5)/10.0),max=10*(int)Math.Ceiling((values.Max()+5)/10.0);
        const int W=580;
        int h=Mathf.RoundToInt(height-132);
        float Y(int i)=>(max-values[i])*(float)h/(max-min);
        for(int i=0;i<3;i++)T(chart,N(max-(max-min)*i/2),24,65+i*h*.5f,61,24,14,Dim);
        string key=h+"/"+string.Join(",",values);
        if(key!=chartKey){
            if(curve)UnityEngine.Object.Destroy(curve);
            var pix=new Color32[W*h];
            // Do the raster loop on the managed side. IL2CPP colour conversion
            // and Mathf on each pixel can stall the entire input thread.
            Color32 color=C(Accent);
            for(int x=0;x<W;x++){
                float point=x*log.Length/(W-1f);
                int i=Math.Min(log.Length-1,(int)point);
                float y=Y(i)+(Y(i+1)-Y(i))*Math.Clamp(point-i,0f,1f);
                float slope=(Y(i+1)-Y(i))*log.Length/W;
                float norm=MathF.Sqrt(1+slope*slope);
                for(int j=0;j<h;j++){
                    float a=Math.Clamp(2-MathF.Abs(y-j)/norm,0f,1f);
                    if(j>=y)a=Math.Max(a,.095f*(1-j/(float)h));
                    if(x%8<4&&(j==0||j==h/2||j==h-1))a=Math.Max(.16f,a);
                    color.a=(byte)MathF.Round(a*255);pix[(h-1-j)*W+x]=color;
                }
            }
            curve=new Texture2D(W,h,TextureFormat.RGBA32,false);
            curve.wrapMode=TextureWrapMode.Clamp;curve.SetPixels32(pix);curve.Apply(false,true);chartKey=key;
        }
        var plot=Box(chart,"history",88,77,W,h);
        plot.style.backgroundImage=new StyleBackground(Background.FromTexture2D(curve));
        int stride=(int)Math.Ceiling(log.Length/5f);
        for(int i=0;i<values.Length;i++){
            float x=88+i*(float)W/log.Length;
            var marker=Box(chart,"point",x-5,72+Y(i),10,10,i==0?Dim:log[log.Length-i].Won?Mint:"ed9991",5);
            Outline(marker,Panel);
            if(i==0)continue;
            var g=log[log.Length-i];
            points.Add((664+x,84+105+Math.Min(13,(H-1080)*.1083333f)+15+77+Y(i),g.Stamp+"  ·  "+g.Title+"  ·  "+N(values[i])+" Elo  ("+Signed(g.Delta)+")"));
            if((log.Length-i)%stride==0)T(chart,g.Date.ToString("dd.MM"),x-29,81+h,58,40,14,Dim,0,1);
            if(g.Details)Hit(chart,"point"+i,x-8,69+Y(i),16,16,()=>Report(g));
        }
    }
}
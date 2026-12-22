using UnityEngine;
using UnityEngine.UIElements;
namespace Bone.Faceit;
internal sealed partial class Page {
    static readonly int[] fx={255,538,745,946,1132,1321,1484,1629,1791};
    static readonly int[] fw={274,198,192,177,180,154,136,153,92};
    int TableHeight=>H-302;
    float RowHeight=>(TableHeight-94f)/perPage;
    Label searchLabel;
    readonly VisualElement[] cells=new VisualElement[16];
    VisualElement bodyView,mainView,detailView;
    int renderedPage;
    object[] boundRows;
    string boundFocus;
    (string first,string second,string third) boundQueue;
    (string,string,string) QueueIdentity()=>(
        queued.Count>0?queued[0].Id:null,queued.Count>1?queued[1].Id:null,queued.Count>2?queued[2].Id:null);
    bool CanReuseRows()=>bodyView!=null&&ReferenceEquals(boundRows,visible)&&renderedPage==page&&
        boundFocus==focus&&boundQueue==QueueIdentity();
    void UpdateSelection(string old){
        for(int i=First;i<Last;i++){
            var p=Get(visible[i]);if(p.Id!=old&&p.Id!=focus)continue;
            int k=i-First;
            RemoveScope(k+1,cells[k]);DrawRow(bodyView,p,k);
        }
        boundFocus=focus;
        RemoveScope(20,detailView);scope=20;
        Dossier(mainView,true);scope=0;
        waiting.RemoveAll(pair=>pair.Item1.panel==null);
        animations.RemoveAll(pair=>pair.node.panel==null);
    }
    void Render(bool move=false){
        Reset(CanReuseRows());renderedPage=page;
        // Never hold the old card tree while the player profile is open.
        mainView=null;detailView=null;searchLabel=null;
        int edge=detail==null?90:84;
        Backdrop();
        if(scoreSheet!=null){FaceScore(scoreSheet);return;}
        Header();
        if(detail!=null)Profile(move);
        else{
        var tools=Box(canvas,"#controls",242,90,1654,62,Panel,8,true);Outline(tools,Line);
        DrawFilters(tools);
        var main=Box(canvas,"#main",242,166,1654,TableHeight);
        mainView=main;
        var table=Card(main,".table",0,0,1000,TableHeight);
        DrawTable(table);
        scope=20;
        if(selected!=null)Dossier(main,move);
        else{
            var blank=Card(main,".dossier",1016,0,638,TableHeight);
            T(blank,"Нет выбранного игрока",10,0,618,TableHeight,22,Dim,3,1);
        }
        }
        scope=0;QueueBar();
        if(note!=""){
            var n=Box(canvas,"note",522,H-204,960,54,"293745",7,true);
            T(n,note,20,0,920,54,17,Ink,1,1);
        }
        if(drop>=0)DrawPicker();
        if(confirm)Confirm();
    }
    float lastTab=-1;
    bool wasProfile;
    void Header(){
        int offset=detail==null?0:-3;
        var top=Box(canvas,"header",352,offset,1203,90,Fixture?Bg:null,0,true);
        Art(top,"faceit",6,21,42,42);
        T(top,"FACEIT",59,0,146,90,33,Ink,4);
        bool profile=detail!=null;
        if(profile){
            Art(top,"caret-right",174,37,16,16,Dim);
            T(top,detail.Nick,200,23,176,44,19,Ink,2);
            Hit(top,"root",0,14,174,60,ToList);
        }
        var x=profile?new[]{384,522}:new[]{210,373,516};
        var w=profile?new[]{134,134}:new[]{159,139,223};
        int active=profile?section:filters[7];
        Box(top,"rule",x[0],65,x.Last()+w.Last()-x[0],1,Line);
        for(int i=0;i<x.Length;i++){
            int k=i;bool on=active==i;
            var tab=Box(top,"tab",x[i],24,w[i],41,on?"9cdaed0c":null);
            Art(tab,profile?(i==0?"nav-statistic":"identification-card"):new[]{"nav-tournaments","trend-up","nav-transfers"}[i],profile?27:20,11,20,20,on?Accent:Dim);
            T(tab,profile?(i==0?"Матчи":"Досье"):new[]{"Топ FACEIT","Таланты","Свободные агенты"}[i],profile?56:49,0,w[i]-52,42,16,on?Accent:Dim,1);
            Hit(tab,"mode"+k,0,0,w[i],42,()=>{if(profile){section=k;Render(true);}else Change(7,k);});
        }
        float left=x[active]+12;
        var indicator=Box(top,"selection",left,64,w[active]-24,2,Accent);
        if(Plugin.Motion&&lastTab>=0&&wasProfile==profile&&lastTab!=left){
            Appear(indicator,left,lastTab-left,.23f);
        }
        wasProfile=profile;lastTab=left;
        var watch=Box(top,".watchlist",1039,24,152,42,onlySaved?"334956":Panel,5);
        Outline(watch,Line);Art(watch,"star",17,11,18,18,onlySaved?Gold:Dim);
        T(watch,"Мой список",45,0,104,40,16,onlySaved?Gold:Dim,1);
        Hit(top,"saved",1039,24,152,42,()=>{detail=null;previous.Clear();next.Clear();onlySaved=!onlySaved;page=0;Refresh();Render(true);});
    }
    void DrawFilters(VisualElement p){
        var input=Box(p,"search-field",12,10,274,40,Bg,5);
        Outline(input,editing?Accent:Line);Art(input,"magnifying-glass",13,9,20,20,Dim);
        searchLabel=T(input,editing?query+"|":query==""?"Ник, клуб или страна":query,44,1,220,38,15,editing?Ink:Dim);
        Hit(p,"search",12,10,274,40,()=>{editing=true;Render();});
        for(int i=0;i<7;i++){
            int k=i;
            var item=Box(p,"filter-bg",fx[i+1]-243,10,fw[i+1],40,Raised,5);
            Outline(item,"38404c");
            T(item,options[i][filters[i]],14,-1,fw[i+1]-45,38,15,Ink,1);
            Art(item,"caret-down",fw[i+1]-30,11,16,16,Dim);
            Hit(p,"filter"+k,fx[i+1]-243,10,fw[i+1],40,()=>{drop=k;dropPage=filters[k]/10;editing=false;Render();});
        }
        T(p,"Сбросить",1505,10,131,40,15,Dim,0,2);
        Hit(p,"reset",1560,10,90,40,()=>{Array.Clear(filters);editing=onlySaved=false;query="";target=3;page=0;Refresh();Render();});
    }
    void ScrollDrop(int delta){
        int next=Math.Clamp(dropPage+delta,0,(options[drop].Length-1)/10);
        if(next!=dropPage){dropPage=next;Render();}
    }
    void DrawPicker(){
        Hit(canvas,"dismiss",218,0,1702,H,()=>{drop=-1;Render();});
        int i=drop,start=dropPage*10,items=Math.Min(10,options[i].Length-start);
        float w=Math.Max(246,fw[i+1]),x=Math.Min(1896-w,fx[i+1]);
        var menu=Box(canvas,"options",x,145,w,items*38+12+(options[i].Length>10?44:0),Raised,6,true);
        Outline(menu,"435163");
        for(int j=0;j<items;j++){
            int k=j+start;
            T(menu,options[i][k],15,5+j*38,w-30,38,16,k==filters[i]?Accent:Ink,1);
            Hit(menu,"option"+k,5,5+j*38,w-10,38,()=>Change(i,k));
        }
        if(options[i].Length>10){
            Link(menu,"prevOptions","Назад",8,items*38+8,w/2-12,36,()=>ScrollDrop(-1),Panel,Ink,15,start>0);
            Link(menu,"nextOptions","Далее",w/2+3,items*38+8,w/2-12,36,()=>ScrollDrop(1),Panel,Ink,15,start+items<options[i].Length);
        }
    }
    void DrawTable(VisualElement table){
        var bar=Box(table,"columns",0,0,1000,46,"242a36");
        T(bar,"Место",13,0,54,46,14,Dim,1,1);
        T(bar,"Игрок",88,0,180,46,14,Dim,1);
        T(bar,"Роль",330,0,91,46,14,Dim,1);
        T(bar,"Страна",423,0,91,46,14,Dim,1);
        T(bar,"Топ региона",519,0,129,46,14,Dim,1);
        T(bar,"Elo",689,0,40,46,14,Accent,1,1);
        Art(bar,"arrow-down",734,15,16,16,Accent);
        Hit(bar,"byElo",650,0,97,46,()=>Change(6,0));
        Box(bar,"targetBg",767,8,117,30,"333e50",4);
        T(bar,"До топ-"+target,779,0,84,46,14,Ink,1);
        Art(bar,"caret-down",860,16,14,14,Dim);
        Hit(bar,"target",767,8,117,30,()=>{target=target switch{3=>10,10=>20,20=>1,_=>3};Refresh();Render();});
        Art(bar,"binoculars",905,12,22,22,Dim);
        if(bodyView!=null)table.Add(bodyView);
        else{
            bodyView=Box(table,".tbody",0,46,1000,TableHeight-94);
            boundRows=visible;boundFocus=focus;boundQueue=QueueIdentity();
            for(int i=First;i<Last;i++)DrawRow(bodyView,Get(visible[i]),i-First);
            if(Count==0)T(bodyView,onlySaved?"В списке пока нет игроков":"По этому запросу игроков нет",0,20,1000,130,20,Dim,1,1);
        }
        var foot=Box(table,".tableFoot",0,TableHeight-48,1000,48,"161a22");
        T(foot,(Count>0?$"{First+1}–{Last} из {N(Count)}":"0")+"   ·   В рейтинге  "+N(Fixture?5736:seasonRows.Length),19,0,392,48,14,Dim,0);
        if(cutoff!=null)T(foot,$"Топ-{target}   ·   {cutoff.Nick}  {N(cutoff.Elo)} Elo",360,0,415,48,14,Dim,1,1);
        for(int i=0;i<2;i++){
            int direction=i==0?-1:1;
            var x=i==0?843:949;
            var b=Box(foot,"page-bg",x,8,32,32,Raised,5);
            Art(b,i==0?"caret-left":"caret-right",8,8,16,16,Dim);
            if(page+direction<0||page+direction>=PageCount)b.style.opacity=.42f;
            Hit(foot,i==0?"previous":"next",x,8,32,32,()=>Turn(direction),page+direction>=0&&page+direction<PageCount);
        }
        T(foot,$"{page+1} / {PageCount}",876,0,72,48,PageCount>99?13:15,Ink,1,1);
    }
    void DrawRow(VisualElement body,Row p,int i){
        scope=i+1;
        float h=RowHeight,c=h/2;
        bool on=p.Id==focus;
        var r=Box(body,".trow"+i,0,i*h,1000,h,on?"283b4a":i%2==0?Panel:"1d212b");
        cells[i]=r;
        Box(r,"rule",0,h-1,1000,1,Line);
        if(on)Box(r,"selection",0,0,3,h,Accent);
        string col=on?Accent:p.Rank==1?Gold:p.Rank==2?"c4cbd7":p.Rank==3?"e5a678":"c0c9d6";
        T(r,N(p.Rank),13,0,54,h,17,col,4,1);
        var person=Box(r,".identity",88,c-22,242,44);
        Portrait(person,p,0,0,44);
        var handle=T(person,p.Nick,57,1,182,20,17,on?Accent:Ink,p.Nick.All(c=>c<128)?4:2,0,".handle");
        handle.style.paddingBottom=1f;
        T(person,Club(p)+"  ·  "+Age(p.Age),57,23,181,20,14,Dim);
        T(r,p.Role,330,-1,89,h,16,"ced5df");
        Media(r,p,ImageLoaderType.FLAG,423,c-9,24,18);
        T(r,p.Code,457,-1,60,h,14,Dim,1);
        if(p.Local>0&&p.Local<=1000){
            Art(r,"r"+Math.Min(4,p.Local),519,c-11,67,22);
            T(r,"#"+p.Local,520,c-11,42,22,12,"0b0f16",2,1);
        }else T(r,p.Local>0?"#"+N(p.Local):"—",519,0,70,h,14,Dim,1);
        T(r,p.Region,594,0,58,h,13,Dim,1);
        T(r,N(p.Elo),651,c-13.5f,97,25,19,on?Accent:Ink,4,2,".rating");
        var gap=Gap(p);
        if(gap=="")Art(r,"check-circle",846,c-10,20,20,Mint);
        else T(r,gap,748,-1,118,h,16,on?Accent:"c5d0da",4,2);
        Art(r,"caret-right",965,c-9,17,17,Dim);
        Hit(r,"row"+i,0,0,1000,h,()=>Select(p));
        Hit(r,"profile"+i,143,c-22,176,25,()=>Open(p));
        int idx=queued.FindIndex(q=>q.Id==p.Id);
        if(Own(p))Media(r,p,ImageLoaderType.TEAM,904,c-12,24,24,.55f);
        else{
            if(idx<0)Art(r,"plus",907,c-9,18,18,Dim);
            else{
                var mark=Box(r,"queued",901,c-15,30,30,"384e5c",5);Outline(mark,"506d7a");
                T(r,(idx+1).ToString(),901,0,30,h,16,Accent,2,1);
            }
            Hit(r,"add"+i,897,c-20,40,40,()=>Queue(p));
        }
        scope=0;
    }
}
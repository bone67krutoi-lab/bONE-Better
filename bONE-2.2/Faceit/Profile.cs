using UnityEngine;
using UnityEngine.UIElements;
namespace Bone.Faceit;
internal sealed partial class Page {
    readonly Stack<Row> previous=new(),next=new();
    string EmptyHistory=>pending?"Загрузка статистики…":error!=""?error:"За этот сезон матчей пока нет";
    static string Signed(int value)=>value>0?"+"+N(value):N(value);
    static string Pct(int a,int b)=>b<=0?"—":Math.Round(100d*a/b,MidpointRounding.AwayFromZero)+"%";
    static string Ratio(double a,int b,int precision=2)=>b==0?"—":(a/b).ToString("F"+precision,Ru);
    void MapIcon(VisualElement parent,string key,float x,float y,int d){
        string asset=key is "mirage" or "dust2" or "inferno" or "nuke"?key:"faceit.maps.de_"+key;
        if(!key.All(char.IsLetterOrDigit)||Texture(asset)==null)Art(parent,"stack",x,y,d,d,Dim);
        else Art(parent,asset,x,y,d,d);
    }
    internal bool EnterById(string id){
        if(!ranks.TryGetValue(id,out var pos))return false;
        Open(Get(seasonRows[pos.rank-1]));return true;
    }
    void ViewProfile(Row p){
        scoreSheet=null;detail=p;section=matchPage=mapPage=0;mapFilter="";
        editing=false;drop=-1;note="";searchTime=0;
        if(p!=null){
            if(home.Count>1&&home[refIndex].Id==p.Id)refIndex=(refIndex+1)%home.Count;
            History(p);
        }
        Render(true);
    }
    bool NavigateProfile(int side){
        if(side==0&&scoreSheet!=null){scoreSheet=null;Render();return true;}
        if(side==0&&detail!=null){
            next.Push(detail);ViewProfile(previous.Count>0?previous.Pop():null);return true;
        }
        if(side==1&&next.Count>0){
            if(detail!=null)previous.Push(detail);
            ViewProfile(next.Pop());return true;
        }
        return false;
    }
    void ToList(){
        if(scoreSheet!=null&&detail==null){scoreSheet=null;Render();return;}
        if(detail!=null){previous.Clear();next.Clear();next.Push(detail);ViewProfile(null);}
    }
    void Profile(bool move){
        var p=detail;
        int height=H-220;
        var body=Box(canvas,".profile",242,84,1654,height);
        var left=Card(body,".personal",0,0,406,height);
        Art(left,"arrow-left",25,17,20,20,Dim);
        T(left,previous.Count>0?"К игроку":"К рейтингу",56,0,240,54,16,"c5d0dc",1);
        Hit(left,"profileBack",20,0,211,54,()=>NavigateProfile(0));
        float extension=H-1080;
        float photoH=Math.Min(552,435+extension*.69f);
        var portrait=Box(left,"art",0,54,406,photoH);portrait.style.overflow=Overflow.Hidden;
        var light=Box(portrait,"tint",0,0,406,photoH);
        light.style.backgroundImage=new StyleBackground(Background.FromTexture2D(Gradient(false)));
        light.style.unityBackgroundImageTintColor=C(TeamColor(p));
        Media(portrait,p,ImageLoaderType.TEAM,-68,-33,502,photoH*1.05f,.105f);
        float pic=Math.Min(430,402+.234f*extension);
        Media(portrait,p,ImageLoaderType.PLAYER,(406-pic)*.5f,15+Math.Min(40,extension*.225f),pic,pic*1.043f);
        var fade=Box(portrait,"fade",0,0,406,photoH);
        fade.style.backgroundImage=new StyleBackground(Background.FromTexture2D(Gradient(true)));fade.style.unityBackgroundImageTintColor=C(Panel);
        float labelY=433+extension*.76f;
        T(left,p.Nick,25,labelY,356,43,p.Nick.Length>16?24:33,Ink,p.Nick.All(c=>c<128)?4:2);
        Media(left,p,ImageLoaderType.TEAM,25,labelY+53,23,23);
        T(left,Club(p)+"  ·  "+p.Role+"  ·  "+Age(p.Age),56,labelY+51,325,27,16,Ink,1);
        Media(left,p,ImageLoaderType.FLAG,25,labelY+89,24,18);
        T(left,game.Country(p.Country),59,labelY+84,210,29,16,Ink,1);
        if(p.Local>0&&p.Local<=1000)Art(left,"r"+Math.Min(4,p.Local),282,labelY+88,67,22);
        T(left,"#"+N(p.Local),282,labelY+87,46,24,13,p.Local>1000?Dim:Bg,2,1);
        T(left,p.Region,352,labelY+87,53,24,12,Dim,1);
        Box(left,"line",25,labelY+132,356,1,Line);
        Art(left,"trend-up",25,labelY+151,22,22,Mint);
        var peer=home.Count==0?null:home[refIndex];
        int delta=p.Elo-(peer?.Elo??0);
        T(left,peer==null||peer.Id==p.Id?"#"+N(p.Rank)+" в мире":Signed(delta)+" Elo к "+peer.Nick,58,labelY+141,317,42,16,delta>=0?Mint:"ed9991",1);
        float bottom=height-186;
        Link(left,"player","↗   Профиль в игре",25,bottom,356,48,()=>game.Read<Action<string>>("openPlayer")(p.Id));
        bool saved=Saved(p);
        Link(left,"save",saved?"В списке":"В список",25,bottom+57,356,48,()=>Save(p),Raised,saved?Gold:Ink);
        Art(left,"star",139,bottom+71,18,18,saved?Gold:Dim);
        int spot=queued.FindIndex(r=>r.Id==p.Id);
        bool own=Own(p);
        Link(left,"queue",own?"Ваш игрок":spot<0?"В очередь":"В очереди · "+(spot+1),25,bottom+114,356,48,()=>Queue(p),spot>=0?"273c49":Raised,Accent,16,!own);
        var content=Box(body,section==0?".analytics":".profileMain",422,0,1232,height);
        if(section==0)Matches(content,p,height);else Bio(content,p,height);
        if(move)Appear(content,422,10);
    }
    void StatsHead(VisualElement main,Row p,float height){
        var strip=Card(main,".statline",0,0,1232,height);
        float center=height/2;
        if(p.Level==10)Art(strip,"level10",54,center-27,54,54);
        else T(strip,"Lv "+p.Level,38,center-24,72,48,21,Gold,2,1);
        T(strip,N(p.Elo),120,center-29,113,58,37,Ink,4);
        T(strip,"Elo",228,center-13,48,40,17,Dim);
        var labels=section==0?new[]{"В мире","Матчи","Победы","K/D","ADR","Рейтинг"}:new[]{"Мировой рейтинг","Региональный топ","Сезон"};
        int n=log.Length;
        var values=section==0?new[]{"#"+N(p.Rank),pending?"…":n+" / 30",Pct(log.Count(g=>g.Won),n),Ratio(log.Sum(g=>g.K),log.Sum(g=>g.D)),Ratio(log.Sum(g=>g.Damage),log.Sum(g=>g.Rounds),1),Ratio(log.Sum(g=>g.Rating),n)}
            :new[]{"#"+N(p.Rank),"#"+N(p.Local)+"   "+p.Region,options[0][season]};
        for(int i=0;i<values.Length;i++){
            float step=916f/values.Length,x=289+step*i;
            Box(strip,"separator",x,center-30,1,60,Line);
            T(strip,labels[i],x+27,center-32,step-27,26,16,Dim);
            T(strip,values[i],x+27,center-4,step-22,34,values[i].Length>13?18:24,Ink,section==0?4:2);
        }
    }
    void Bio(VisualElement main,Row p,int height){
        StatsHead(main,p,110);
        float extra=height-860;
        float rowH=342+extra*.58f,y=140+rowH,low=268+extra*.24f;
        var ladder=Card(main,".ladder",0,125,1232,rowH);
        T(ladder,"Соседи по рейтингу",27,19,504,39,19,Ink,3);
        Link(ladder,"aim","До топ-"+target+"    ›",949,20,155,38,()=>{target=target switch{3=>10,10=>20,20=>1,_=>3};Refresh();Render();});
        T(ladder,Gap(p)==""?"В топе":Gap(p)+" Elo",1108,20,104,38,16,Accent,2,2);
        int count=Math.Min(5,seasonRows.Length);
        int first=Math.Clamp(p.Rank-3,0,seasonRows.Length-count);
        for(int i=0;i<count;i++){
            var other=Get(seasonRows[first+count-1-i]);
            bool on=p.Id==other.Id;
            var rung=Box(ladder,"rung",27+i*237,(rowH-184)*.5f+8,229,184,on?"283e4c":Raised,6);
            if(on)Outline(rung,Accent);
            T(rung,"#"+N(other.Rank),0,6,229,24,15,on?Accent:Dim,1,1);
            Portrait(rung,other,76,35,76);
            T(rung,other.Nick,9,115,211,29,18,on?Accent:Ink,2,1);
            T(rung,N(other.Elo)+" Elo",0,142,229,27,16,Dim,0,1);
            Hit(rung,"near"+i,0,0,227,182,()=>Open(other),!on);
        }
        Art(ladder,"flag-checkered",27,rowH-41,20,20,Accent);
        T(ladder,cutoff==null?"Пока недостаточно игроков":Gap(p)==""?p.Nick+" уже входит в топ-"+target+" мирового рейтинга.":$"Чтобы войти в топ-{target}, нужно обойти {cutoff.Nick} и набрать {N(cutoff.Elo+1)} Elo",58,rowH-47,1115,32,16,Dim);
        var comp=Card(main,".bigCompare",0,y,620,low);
        T(comp,"Сравнение с составом",24,24,351,40,19,Ink,3);
        if(home.Count>0){
            var other=home[refIndex];
            Link(comp,"reference",other.Nick+"   ›",436,26,160,36,()=>{refIndex=(refIndex+1)%home.Count;Render();});
            Portrait(comp,p,24,123,61);Portrait(comp,other,535,123,61);
            T(comp,p.Nick,96,121,160,32,16,Ink,2);T(comp,other.Nick,356,121,167,32,16,Ink,2,2);
            T(comp,N(p.Elo)+" Elo · "+Age(p.Age),96,150,179,34,14,Dim);
            T(comp,N(other.Elo)+" Elo · "+Age(other.Age),345,150,178,34,14,Dim,0,2);
            int diff=p.Elo-other.Elo;
            T(comp,Signed(diff)+" Elo",249,132,122,44,20,diff<0?"ed9991":Mint,4,1);
            float divider=572f*p.Elo/Math.Max(p.Elo+other.Elo,1);
            Box(comp,"right",24,235,572,4,Accent,2);Box(comp,"left",24,235,divider,4,Mint,2);
        }else T(comp,"Нет данных за сезон",24,104,550,60,16,Dim);
        var facts=Card(main,".careerBox",635,y,597,low);
        T(facts,"Карьера",24,22,350,28,19,Ink,3);
        var values=game.Stats(p).Concat(new[]{game.Country(p.Country),Age(p.Age)}).ToArray();
        var labels=new[]{"Сила","Потенциал","Стоимость","Зарплата","Форма","Знание игрока","Страна","Возраст"};
        for(int i=0;i<8;i++){
            int u=24+i%2*287,v=67+i/2*44;
            Box(facts,"line",u,v,262,1,Line);
            T(facts,labels[i],u,v,127,44,15,Dim);
            T(facts,values[i],u+120,v,142,44,15,i==4?Mint:Ink,1,2);
        }
        float bottom=y+low+15;
        var last=Card(main,".recent",0,bottom,1232,height-bottom);
        float mid=(height-bottom)/2;
        if(log.Length>0){
            var match=log[0];MapIcon(last,match.Key,25,mid-22,45);
            T(last,match.Title,85,mid-28,460,30,17,Ink,2);
            T(last,"Последний матч · "+match.Stamp,85,mid-2,480,26,14,Dim);
            T(last,match.Score+"      "+Signed(match.Delta)+" Elo",700,mid-23,466,46,19,match.Won?Mint:"ed9991",4,2);
        }else T(last,EmptyHistory,26,mid-20,1100,40,16,Dim);
        Art(last,"caret-right",1180,mid-9,18,18,Dim);
        Hit(last,"allMatches",0,0,1232,height-bottom,()=>{section=0;Render(true);});
    }
}

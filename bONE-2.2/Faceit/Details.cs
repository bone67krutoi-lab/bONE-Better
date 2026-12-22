using UnityEngine;
using UnityEngine.UIElements;
namespace Bone.Faceit;
internal sealed partial class Page {
    static string TeamColor(Row r)=>r.Club switch{
        "Falcons" or "Falcons Esports"=>"49dfaa","Spirit" or "Team Spirit"=>"97d3ec","MOUZ"=>"f36273",
        "Vitality" or "Team Vitality"=>"f1d274","FURIA"=>"b9b8e3","FaZe"=>"eb7e87","Astralis"=>"fa6a65",_=>Accent};
    // Two small gradients shared by all cards. The tint follows the selected club.
    Texture2D Gradient(bool fade){
        var key=fade?"@fade":"@light";
        if(art.TryGetValue(key,out var tex))return tex;
        int w=fade?1:256,h=128;
        var pixels=new Color32[w*h];
        Color32 pixel=Color.white;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float v=1-y/(h-1f),u=x/(float)w;
            var du=(u-.74f)/.64f;var dv=(v-.59f)/.51f;
            float a=fade?(v<.71f?Mathf.Lerp(0,.134f,(v-.61f)/.10f):v<.86f?Mathf.Lerp(.134f,.60f,(v-.71f)/.15f):Mathf.Lerp(.60f,1,(v-.86f)/.12f)):
                .22f*Math.Clamp(1-MathF.Sqrt(du*du+dv*dv),0f,1f);
            pixel.a=(byte)(a*255);pixels[y*w+x]=pixel;
        }
        tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
        art[key]=tex;tex.wrapMode=TextureWrapMode.Clamp;tex.SetPixels32(pixels);tex.Apply(false,true);return tex;
    }
    void Dossier(VisualElement main,bool move){
        Row p=selected;
        History(p);
        var panel=Card(main,".dossier",1016,0,638,TableHeight);
        detailView=panel;
        float big=Mathf.Clamp01((H-1080f)/120);
        float heroH=228+44*big;
        var hero=Box(panel,".feature",0,0,638,heroH,"161c26");
        hero.style.overflow=Overflow.Hidden;
        var light=Box(hero,"light",0,0,638,heroH);
        light.style.backgroundImage=new StyleBackground(Background.FromTexture2D(Gradient(false)));light.style.unityBackgroundImageTintColor=C(TeamColor(p));
        Media(hero,p,ImageLoaderType.TEAM,212,-9,344,heroH*1.06f,.2f);
        Media(hero,p,ImageLoaderType.PLAYER,339,3,294,306);
        var fade=Box(hero,"fade",0,0,638,heroH);
        fade.style.backgroundImage=new StyleBackground(Background.FromTexture2D(Gradient(true)));fade.style.unityBackgroundImageTintColor=C(Panel);
        Media(hero,p,ImageLoaderType.FLAG,24,22,24,18);
        T(hero,Fixture?"Россия":game.Country(p.Country),58,15,285,32,15,Dim,1);
        T(hero,p.Nick,21,45,295,42,p.Nick.Length>16?24:30,Ink,p.Nick.All(c=>c<128)?4:2);
        Art(hero,"arrow-up-right",Math.Min(320,55+19*p.Nick.Length),56,21,21,Dim);
        Hit(hero,"openPlayer",20,42,339,46,()=>Open(p));
        Media(hero,p,ImageLoaderType.TEAM,24,95,24,24);
        T(hero,Club(p)+"  ·  "+p.Role+"  ·  "+Age(p.Age),55,90,316,33,16,Ink,1);
        if(p.Level==10)Art(hero,"level10",22,144,42,42);
        else T(hero,p.Level.ToString(),22,144,42,42,20,Gold,2,1);
        T(hero,N(p.Elo),74,140,109,49,35,Ink,4);
        T(hero,"Elo",176,150,50,37,17,Dim);
        Box(hero,"divider",221,151,1,24,Line);
        T(hero,"#"+N(p.Rank)+" в мире",239,138,169,50,16,Dim,1);
        var goal=Box(panel,".goalInfo",22,heroH,594,55);
        string gap=Gap(p);
        Art(goal,"flag-checkered",0,2,18,18,Accent);
        T(goal,(gap==""?"В топ-":"До топ-")+target,27,-2,97,26,16,Ink,2);
        T(goal,gap==""?"":gap+" Elo",116,-2,172,26,18,Accent,4);
        if(cutoff!=null)T(goal,(gap==""?"Порог":"Обойти "+cutoff.Nick)+"  ·  "+N(cutoff.Elo+(gap==""?0:1))+" Elo",267,0,327,26,16,Dim,0,2);
        Box(goal,"track",0,35,594,5,Line,2);
        if(cutoff!=null)Box(goal,"progress",0,35,594*Math.Min(1,p.Elo/(cutoff.Elo+1f)),5,Accent,2);
        Box(goal,"line",0,54,594,1,Line);
        float compY=heroH+77+13.5f*big+(H-1080-120*big)*.24f;
        var comp=Box(panel,".compare",22,compY,594,130+15*big);
        T(comp,"Сравнение с составом",-2,1,377,35,19,Ink,3);
        if(home.Count>0){
            var other=home[refIndex];
            var picker=Box(comp,"teammate",434,2,160,36,Raised,5);
            Media(picker,other,ImageLoaderType.TEAM,11,8,20,20);
            T(picker,other.Nick,42,0,87,36,15,Ink,2);
            Art(picker,"caret-down",133,10,16,16,Dim);
            Hit(picker,"reference",0,0,160,36,()=>{refIndex=(refIndex+1)%home.Count;Render();},home.Count>1);
            Portrait(comp,p,0,52,47);Portrait(comp,other,547,52,47);
            T(comp,p.Nick,57,51,170,27,16,Ink,2);T(comp,N(p.Elo)+" Elo · "+Age(p.Age),57,76,170,23,14,Dim);
            T(comp,other.Nick,367,51,170,27,16,Ink,2,2);T(comp,N(other.Elo)+" Elo · "+Age(other.Age),367,76,170,23,14,Dim,0,2);
            int diff=p.Elo-other.Elo;
            T(comp,(diff>=0?"+":"")+N(diff)+" Elo",222,49,150,52,21,diff<0?"ed9991":Mint,4,1);
            float divider=594*p.Elo/(float)Math.Max(1,p.Elo+other.Elo);
            Box(comp,"left",0,110,Math.Max(0,divider-2),4,Mint,2);
            Box(comp,"right",divider+2,110,Math.Max(0,592-divider),4,Accent,2);
        }else T(comp,"В составе нет игроков с рейтингом за этот сезон",0,41,590,60,16,Dim);
        float careerY=compY+152+19.5f*big+(H-1080-120*big)*.13f;
        var facts=Box(panel,".career",22,careerY,594,149+23*big);
        T(facts,"Карьера",-1,-4,400,29,19,Ink,3);
        var stats=Fixture?new[]{"4,6 / 5","4,5–5 / 5","$1.76M","$46K / мес.","98%","0%"}:game.Stats(p);
        var names=new[]{"Сила","Потенциал","Стоимость","Зарплата","Форма","Знание игрока"};
        float sh=38+7*big;
        for(int i=0;i<6;i++){
            int x=i%2*310;float y=33+(i/2)*sh;
            Box(facts,"separator",x,y,284,1,Line);
            T(facts,names[i],x,y+1,150,sh,15,Dim);
            T(facts,stats[i],x+132,y,152,sh,15,i==4?Mint:Ink,1,2);
        }
        var link=Box(panel,"recent",22,TableHeight-150,594,64,"171b24",5);Outline(link,Line);
        var recent=log.FirstOrDefault();
        if(Fixture||recent!=null)MapIcon(link,recent?.Key??"mirage",13,9,45);
        else Art(link,"stack",20,17,28,28,Accent);
        T(link,Fixture?"Mirage":recent?.Title??"Статистика по картам",68,6,308,26,16,Ink,2);
        T(link,Fixture?"Последний матч · 29 нояб.":recent!=null?"Последний матч · "+recent.Stamp:EmptyHistory,68,31,421,24,14,Dim);
        if(Fixture||recent!=null)T(link,Fixture?"13 : 10    +26 Elo":recent.Score+"    "+Signed(recent.Delta)+" Elo",316,0,221,62,18,recent?.Won==false?"ed9991":Mint,4,2);
        Art(link,"caret-right",559,22,18,18,Dim);
        Hit(link,"history",0,0,590,62,()=>Open(p));
        var actions=Box(panel,"actions",22,TableHeight-64,594,44);
        Link(actions,"profile","↗   Профиль",0,0,181,44,()=>Open(p));
        bool saved=Saved(p);
        Link(actions,"save",saved?"В списке":"В список",191,0,179,44,()=>Save(p),Raised,saved?Gold:Ink);
        Art(actions,"star",208,13,18,18,saved?Gold:Dim);
        int spot=queued.FindIndex(r=>r.Id==p.Id);
        bool own=Own(p);
        Link(actions,"queue",own?"Ваш игрок":spot<0?"В очередь":"В очереди · "+(spot+1),380,0,214,44,()=>Queue(p),spot>=0?"273c49":Raised,Accent,16,!own);
        if(move){Appear(hero,0,14);Appear(goal,22,0);}
    }
    int swap=-1;
    void QueueBar(){
        var bar=Card(canvas,"#queue",242,H-122,1654,102);
        Art(bar,"binoculars",22,35,30,30,Accent);
        T(bar,"Очередь скаута",63,22,222,31,19,Ink,3);
        T(bar,"Выбрано "+queued.Count+" из 3",65,51,220,26,15,Dim);
        var slots=Box(bar,".slots",289,19,1110,64);
        for(int i=0;i<3;i++){
            int idx=i;var x=i*374;
            bool filled=i<queued.Count;
            var slot=Box(slots,"slot"+i,x,0,362,64,filled?Raised:"171b24",6);
            Outline(slot,filled?"404754":Line);
            if(!filled){
                T(slot,"+    Выбрать игрока",0,0,360,62,15,Dim,1,1);
                Hit(slot,"vacant"+i,0,0,360,62,()=>{if(selected!=null)Queue(selected);},selected!=null);
                continue;
            }
            var p=queued[i];
            T(slot,(i+1).ToString(),9,0,24,62,16,Dim,1,1);
            Portrait(slot,p,43,9,44);
            T(slot,p.Nick,97,7,180,25,16,Ink,2);
            T(slot,Club(p)+" · "+N(p.Elo)+" Elo",97,32,178,23,13,Dim);
            Hit(slot,"slot-open"+i,35,0,238,62,()=>Open(p));
            if(i>0){
                Art(slot,"arrow-left",286,22,18,18,Dim);
                Hit(slot,"priority"+i,276,8,37,46,()=>{
                    (queued[idx-1],queued[idx])=(queued[idx],queued[idx-1]);swap=idx;Render();
                });
            }
            Art(slot,"x",329,22,17,17,Dim);Hit(slot,"remove"+i,319,9,36,43,()=>Queue(p));
            if(swap==i||swap==i+1)Appear(slot,x,swap==i?-374:374,.24f);
        }
        swap=-1;
        Link(bar,"order","Поручить скауту",1426,26,206,50,()=>{confirm=true;editing=false;Render();},queued.Count>0?Gold:Raised,"17151a",16,queued.Count>0);
    }
    void Confirm(){
        var veil=Box(canvas,"modal",0,0,1920,H,"080b13cf",0,true);
        int h=204+80*queued.Count;
        var win=Card(veil,"orderDialog",605,(H-h)/2,710,h);
        T(win,"Поручить скауту",32,19,600,52,27,Ink,3);
        T(win,"Порядок просмотра игроков",32,68,580,27,16,Dim);
        for(int i=0;i<queued.Count;i++){
            int idx=i,y=104+i*80;var p=queued[i];
            Box(win,"item",28,y,654,70,Raised,6);
            T(win,(i+1).ToString(),40,y,34,70,19,Accent,2,1);
            Portrait(win,p,80,y+9,52);
            T(win,p.Nick,152,y,225,70,20,Ink,2);
            T(win,N(p.Elo)+" Elo",383,y,125,70,18,Ink,1,2);
            for(int j=0;j<2;j++){
                int dest=i+(j==0?-1:1);
                Link(win,"move"+i+j,j==0?"↑":"↓",540+63*j,y+11,54,48,()=>{
                    (queued[idx],queued[dest])=(queued[dest],queued[idx]);Render();
                },Panel,Ink,19,dest>=0&&dest<queued.Count);
            }
        }
        Link(win,"cancel","Отмена",285,h-79,162,48,()=>{confirm=false;Render();});
        Link(win,"confirm","Подтвердить",459,h-79,222,48,Assign,Gold,Black);
        Appear(win,605,0);
    }
}
using UnityEngine;
using UnityEngine.UIElements;
using static Bone.Faceit.Career;
namespace Bone.Faceit;
internal sealed partial class Page {
    GameLine scoreSheet;
    int scoreRows,scoreRounds,scoreRound;
    static string SceneKey(string key)=>key switch{
        "dust2"=>"scene-dust","mirage" or "nuke" or "inferno"=>"scene-"+key,
        "anubis" or "ancient" or "overpass" or "train" or "cache"=>"hub-scene-"+key,
        _=>"hub-tournament-v2"
    };
    void FaceScore(GameLine match){
        var data=Value<object>(match.Source,"Detail");
        var rounds=Items(Value<Array>(data,"Rounds")).ToArray();
        int n=Math.Max(1,match.Rounds);
        var all=Items(Value<Array>(data,"Players")).Select(p=>new{
            raw=p,row=game.Project(Value<object>(p,"Player")),team=Value<int>(p,"Team"),
            k=Value<int>(p,"Kills"),d=Value<int>(p,"Deaths"),a=Value<int>(p,"Assists"),
            hs=Value<int>(p,"Hs"),fk=Value<int>(p,"FirstKills"),dmg=Value<int>(p,"Damage"),
            rating=(float)InvokeRow(p,"Rating",n)
        }).OrderByDescending(p=>p.rating).ToArray();
        var me=detail??selected;
        void Participant(Row row){
            if(row.Id==me.Id){NavigateProfile(0);return;}
            if(ranks.ContainsKey(row.Id))EnterById(row.Id);
            else if(game.Lookup(row.Id)!=null)game.Navigate("Player",row.Id);
        }
        var header=Box(canvas,"match-navigation",353,0,1203,88,null,0,true);
        Art(header,"faceit",6,23,42,38);
        T(header,"FACEIT",59,0,148,88,33,Ink,4);Hit(header,"board",0,10,170,66,ToList);
        T(header,"›   "+me.Nick+"    ›    "+match.Title,194,0,655,88,19,Dim,2);
        Hit(header,"return",184,15,556,58,()=>NavigateProfile(0));
        Link(header,"close-score","‹   К статистике",1005,22,182,43,()=>NavigateProfile(0),Raised,Ink,16);
        var root=Box(canvas,".matchPage",242,84,1654,H-104);
        var hero=Box(root,".matchScore",0,0,1654,223,"101620",8);
        Art(hero,SceneKey(match.Key),0,-333,1654,931);
        Color blue=C("142733"),rust=C("3a281e");
        Shade(hero,"game-scene",0,0,1654,223,(x,y)=>AlphaInk(BlendInk(blue,rust,x),.76f+.17f*y));
        var caps=new[]{game.Project(Value<object>(data,"Captain0")),game.Project(Value<object>(data,"Captain1"))};
        string Team(int i)=>"team_"+caps[i].Nick;
        T(hero,match.Date.ToString("d MMM yyyy",Ru)+"    ·    BO1    ·    "+match.Title,513,23,628,40,18,Ink,2,1);
        MapIcon(hero,match.Key,781,71,92);
        int half=Math.Min(12,rounds.Length);
        int wins=rounds.Take(half).Count(r=>Value<int>(r,"Winner")==0);
        int nextWins=rounds.Skip(half).Take(12).Count(r=>Value<int>(r,"Winner")==0);
        string halves=$"1-я половина    {wins} : {half-wins}     ·     2-я половина    {nextWins} : {Math.Min(12,rounds.Length-half)-nextWins}";
        if(rounds.Length>24)halves+="    ·    ОТ    "+(rounds.Length-24);
        T(hero,halves,480,160,694,42,15,Ink,1,1);
        const string red="f2b489";
        scoreRounds=rounds.Length;scoreRows=0;
        var band=Card(root,".rounds",0,237,1654,145);
        T(band,"Ход матча",23,3,382,47,19,Ink,3);
        var summary=T(band,"",407,4,1221,45,16,Ink,1,2);
        VisualElement chosen=null;
        int tracks=Math.Max(1,(rounds.Length+34)/35);
        int count=(rounds.Length+tracks-1)/tracks;
        int bh=53+tracks*92;band.style.height=bh;
        float rw=1608f/Math.Max(1,count);
        void ShowRound(int index){
            scoreRound=index+1;
            var round=rounds[index];
            int team=Value<int>(round,"Winner");
            string side=Value<bool>(round,"OwnCt")== (team==0)?"CT":"T";
            summary.text=$"Раунд {scoreRound}       {Team(team)}   ·   {side}          Выжили   {Value<int>(round,"OwnAlive")} : {Value<int>(round,"OppAlive")}";
            Place(chosen,23+(index%count)*rw,54+index/count*92,rw-3,77);
        }
        for(int i=0;i<rounds.Length;i++){
            int side=Value<int>(rounds[i],"Winner");
            var tile=Box(band,"round",23+(i%count)*rw,54+i/count*92,rw-3,77,side==0?"192a38":"392d28",3);
            bool ct=Value<bool>(rounds[i],"OwnCt")== (side==0);
            Art(tile,ct?"sideCT":"sideT",rw/2-16,3,29,29);
            T(tile,(i+1).ToString(),0,41,rw-3,33,15,Ink,2,1);
            Box(tile,"won",0,35,rw-3,3,side==0?Accent:red);
            int index=i;
            Hit(tile,"round-"+i,0,0,rw-3,77,()=>ShowRound(index));
        }
        // Last sibling is the selection outline. EM26 strips Hierarchy.BringToFront.
        if(rounds.Length>0){
            chosen=Box(band,"selected-round",0,0,1,1,"f6d48428",4);
            Outline(chosen,Gold);
            ShowRound(rounds.Length-1);
        }
        int y=251+bh,th=H-248-y;
        float rh=(th-101)/5f;
        for(int i=0;i<2;i++){
            var cap=caps[i];bool left=i==0,won=left==match.Won;int align=left?0:2;
            string accent=left?Accent:red;
            Media(hero,cap,ImageLoaderType.PLAYER,left?0:1444,7,210,239);
            Silk(hero,"match-captain",left?0:1444,120,210,103,"11172100","111721e6",true);
            T(hero,won?"Победа":"Поражение",left?225:994,56,436,35,18,won?Mint:red,2,align);
            T(hero,Team(i),left?225:996,87,433,46,cap.Nick.Length>12?22:29,Ink,3,align);
            T(hero,"Капитан   ·   "+cap.Nick,left?225:995,132,435,36,16,Dim,1,align);
            T(hero,(left?match.Own:match.Opp).ToString(),left?629:881,58,144,107,78,accent,4,1);
            Hit(hero,"captain",left?0:1041,0,607,222,()=>Participant(cap));
            var table=Card(root,".scoreTeam",i*834,y,820,th);
            Silk(table,left?"score-left":"score-right",1,1,818,53,left?"273c49":"3d302a","1b2029");
            T(table,"●    "+Team(i),20,0,585,53,17,accent,2);
            T(table,won?"Победа":"Поражение",608,0,189,53,15,accent,2,2);
            string[] headings={"Игрок","У","С","П","ADR","HS","FK","Рейтинг","Elo"};
            int[] xx={20,295,352,405,455,530,600,649,731,808};
            for(int k=0;k<9;k++)T(table,headings[k],xx[k],53,xx[k+1]-xx[k],43,15,k==7?accent:Dim,1,k==0?0:1);
            int j=0;
            foreach(var p in all.Where(v=>v.team==i).Take(5)){
                bool own=me.Id==p.row.Id;
                var row=Box(table,".scorePlayer",1,96+rh*j,818,rh,own?"263d49":null);
                Box(row,"line",17,0,785,1,Line);
                if(own)Box(row,"edge",0,0,3,rh,Accent);
                Portrait(row,p.row,17,(rh-42)/2,42);
                T(row,p.row.Nick,72,0,207,rh,17,own?Accent:Ink,2);
                string delta=own?Signed(match.Delta):match.Changes!=null&&match.Changes.TryGetValue(p.row.Id,out int change)?Signed(change):"—";
                var cols=new[]{"",p.k.ToString(),p.d.ToString(),p.a.ToString(),Ratio(p.dmg,n,1),Pct(p.hs,p.k),p.fk.ToString(),p.rating.ToString("F2",Ru),delta};
                for(int k=1;k<9;k++)T(row,cols[k],xx[k],0,xx[k+1]-xx[k],rh,17,k==8?delta=="—"?Dim:delta.StartsWith("-")?"f39183":Mint:Ink,4,1);
                Hit(row,"participant",0,0,818,rh,()=>Participant(p.row));j++;scoreRows++;
            }
        }
        var leaders=new[]{all.First(p=>ReferenceEquals(p.raw,Value<object>(data,"Mvp"))),all.MaxBy(p=>p.k),all.MaxBy(p=>p.fk),all.MaxBy(p=>p.a)};
        for(int i=0;i<4;i++){
            var p=leaders[i];var tile=Card(root,".matchAward",417*i,H-235,403,128);
            Portrait(tile,p.row,23,29,70);
            T(tile,new[]{"★  MVP матча","Убийства","Первые убийства","Помощь"}[i],108,22,193,38,15,i==0?Gold:Dim,1);
            T(tile,p.row.Nick,108,58,186,45,17,Ink,2);
            T(tile,new[]{Ratio(p.dmg,n,1),p.k.ToString(),p.fk.ToString(),p.a.ToString()}[i],283,30,98,57,28,Ink,4,2);
            if(i==0)T(tile,"ADR",295,79,86,24,14,Gold,2,2);
            Hit(tile,"leader",0,0,403,128,()=>Participant(p.row));
        }
        Appear(root,242,10);
    }
}

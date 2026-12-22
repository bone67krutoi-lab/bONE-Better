using UnityEngine;
using System.Text.Json;
using System.Globalization;
namespace Bone.Faceit;
internal sealed partial class Page {
    readonly int[] filters=new int[8];
    string[][] options;
    readonly List<Row> sample=new(),queued=new(),home=new();
    readonly Dictionary<string,(int rank,int local)> ranks=new();
    readonly Dictionary<string,Row> rows=new();
    object[] visible;
    int page,target=3,drop=-1,dropPage,refIndex;
    string query="",note="",focus="";
    bool onlySaved,editing,confirm,submitted;
    float expires,searchTime;
    Row selected,cutoff;
    internal int Count=>visible?.Length??0;
    int PageCount=>Math.Max(1,(Count+perPage-1)/perPage);
    int First=>page*perPage;
    int Last=>Math.Min(First+perPage,Count);
    string Id(object value)=>Fixture?((Row)value).Id:game.Prop<string>(value,"Id");
    Row Get(object value){
        if(Fixture)return (Row)value;
        string id=Id(value);
        if(rows.TryGetValue(id,out var p))return p;
        var meta=ranks[id];
        return rows[id]=game.Project(value,meta.local,meta.rank);
    }
    void LoadSample(){
        using var js=JsonDocument.Parse(File.ReadAllText(Path.Combine(fixturePath,"rows.json")));
        var d=js.RootElement;
        foreach(var e in d.GetProperty("rows").EnumerateArray()){
            string F(string key)=>e.GetProperty(key).ToString();
            int I(string key)=>e.GetProperty(key).GetInt32();
            sample.Add(new(F("id"),F("nick"),F("club"),F("country"),F("country"),F("region"),F("role"),I("age"),I("elo"),I("id"),I("place"),10,null));
        }
        focus=d.GetProperty("focus").ToString();
        foreach(var q in d.GetProperty("queue").EnumerateArray())queued.Add(sample.Single(p=>p.Id==q.ToString()));
        home.Add(sample.Single(p=>p.Id==d.GetProperty("ref").ToString()));
        options=new[]{"Сезон 9 · 08.2026","Все страны","Все регионы","Любой возраст","Любой Elo","Все роли","По Elo"}.Select(v=>new[]{v}).ToArray();
    }
    readonly string slot=SlotController.CurrentSlot;
    readonly long date=GlobalValues.CurrentDate.Ticks/864000000000L;
    internal sealed class ViewState {
        public string slot,query,focus,reference,detailId,map;
        public int section,matchPage,mapPage;
        public long date;
        public int page,target,drop,dropPage;
        public bool saved;
        public int[] filters;
        public string[] queue;
    }
    internal ViewState Remember()=>new(){
        slot=slot,date=date,page=page,target=target,drop=drop,dropPage=dropPage,detailId=detail?.Id,section=section,matchPage=matchPage,mapPage=mapPage,map=mapFilter,query=query,focus=focus,saved=onlySaved,
        filters=(int[])filters.Clone(),reference=home.Count==0?"":home[refIndex].Id,queue=queued.Select(p=>p.Id).ToArray()
    };
    void Restore(ViewState state){
        bool restore=!Fixture&&state!=null&&state.slot==slot&&state.date==date;
        if(restore){
            page=state.page;query=state.query;target=state.target;focus=state.focus;onlySaved=state.saved;
            for(int i=0;i<filters.Length;i++)filters[i]=Math.Clamp(state.filters[i],0,i==7?2:options[i].Length-1);
        }
        Refresh();
        if(!restore)return;
        drop=state.drop;dropPage=state.dropPage;
        refIndex=Math.Max(0,home.FindIndex(p=>p.Id==state.reference));
        if(state.detailId!=null&&ranks.TryGetValue(state.detailId,out var pos)){
            detail=Get(seasonRows[pos.rank-1]);section=state.section;
            matchPage=state.matchPage;mapPage=state.mapPage;mapFilter=state.map;
            History(detail);
        }
        foreach(string id in state.queue){
            var player=game.Board.Cast<object>().FirstOrDefault(p=>Id(p)==id);
            if(player!=null)queued.Add(game.Project(player));
        }
    }
    int season=-1;
    object[] seasonRows;
    void Refresh(){
        if(Fixture){visible=seasonRows=sample.Cast<object>().ToArray();}
        else{
            if(season!=filters[0]){
                season=filters[0];rows.Clear();home.Clear();ranks.Clear();
                var f=new int[8];f[0]=season;
                seasonRows=season==0?game.Board.Cast<object>().ToArray():game.Filter(f,"",false);
                var regions=new Dictionary<string,int>();
                for(int i=0;i<seasonRows.Length;i++){
                    var raw=seasonRows[i];var region=game.Prop<string>(raw,"Region")??"";
                    regions.TryGetValue(region,out var local);regions[region]=++local;
                    ranks[Id(raw)]=(i+1,local);
                }
                refIndex=0;
                var lineup=GlobalValues.DataTeam?.MainSquad;
                if(lineup!=null)for(int i=0;i<lineup.Count;i++){
                    if(ranks.TryGetValue(lineup[i],out var pos))home.Add(Get(seasonRows[pos.rank-1]));
                }
            }
            visible=game.Filter(filters,query.Trim(),onlySaved);
        }
        cutoff=seasonRows.Length>=target?Get(seasonRows[target-1]):null;
        page=Math.Clamp(page,0,PageCount-1);
        selected=null;
        for(int i=First;i<Last;i++)if(Id(visible[i])==focus)selected=Get(visible[i]);
        if(selected==null&&Count>0)selected=Get(visible[First]);
        focus=selected?.Id??"";
        if(home.Count>1&&home[refIndex].Id==focus)refIndex=(refIndex+1)%home.Count;
    }
    void Change(int index,int value){
        filters[index]=value;page=0;drop=-1;editing=false;focus="";Refresh();Render(true);
    }
    void Turn(int direction){
        var to=Math.Clamp(page+direction,0,PageCount-1);if(to==page)return;
        page=to;focus="";editing=false;Refresh();Render(true);
    }
    void Select(Row p){
        if(p==null)return;
        string previous=focus;
        bool partial=!editing&&drop==-1&&note==""&&renderedPage==page;
        selected=p;focus=p.Id;editing=false;drop=-1;
        if(home.Count>1&&home[refIndex].Id==p.Id)refIndex=(refIndex+1)%home.Count;
        if(partial)UpdateSelection(previous);else Render(true);
    }
    void Open(Row p){
        if(Fixture||!game.Visible||p==null)return;
        if(detail!=null&&detail.Id!=p.Id)previous.Push(detail);
        next.Clear();ViewProfile(p);
    }
    bool Own(Row p)=>Fixture?p.Club=="Spirit":game.Own(game.Lookup(p.Id));
    bool Saved(Row p)=>!Fixture&&game.Watch(p.Id);
    void Save(Row p){
        if(!Fixture&&game.Visible&&game.Lookup(p.Id)!=null){
            game.Fn<Action<string>>("Toggle")(p.Id);Refresh();Render();
        }
    }
    void Notify(string msg){note=msg;expires=Time.unscaledTime+3;Render();}
    void Queue(Row row){
        var i=queued.FindIndex(p=>p.Id==row.Id);
        if(i>=0)queued.RemoveAt(i);
        else{
            if(queued.Count>=3){Notify("В очереди уже три игрока");return;}
            if(!Fixture){
                var reason=game.Reason(game.Lookup(row.Id));
                if(!string.IsNullOrEmpty(reason)){Notify(reason);return;}
            }
            queued.Add(row);
        }
        editing=false;Render();
    }
    void Assign(){
        if(Fixture||!confirm||submitted||!game.Visible)return;
        submitted=true;confirm=false;
        try{
            int ok=0;
            while(queued.Count>0){
                var p=queued[0];var result=game.Assign(p.Id);
                if(result=="already"){queued.RemoveAt(0);continue;}
                if(result!=""){Notify(p.Nick+" · "+result);return;}
                ok++;queued.RemoveAt(0);
            }
            Notify(ok==0?"Задания уже выданы":"Задания выданы · "+ok);
        }finally{submitted=false;}
    }
    void Keys(){
        if(scoreSheet!=null){if(Input.GetKeyDown(KeyCode.Escape))NavigateProfile(0);return;}
        float now=Time.unscaledTime;
        if(note!=""&&now>expires){note="";Render();}
        if(Input.GetKeyDown(KeyCode.Escape)){
            if(confirm||drop!=-1||editing){confirm=false;drop=-1;editing=false;Render();}
            else if(detail!=null)NavigateProfile(0);
            return;
        }
        if(confirm)return;
        if(detail!=null){
            if(Input.GetKeyDown(KeyCode.PageDown))MatchPage(1);
            else if(Input.GetKeyDown(KeyCode.PageUp))MatchPage(-1);
            else if(Input.mouseScrollDelta.y!=0&&now>=nextScroll){
                float x=(Input.mousePosition.x-width*.5f)/scale+960;
                float y=(height*.5f-Input.mousePosition.y)/scale+H*.5f;
                if(x>=664&&x<=1896&&y>H*.46f&&y<H-136){MatchPage(Input.mouseScrollDelta.y<0?1:-1);nextScroll=now+.16f;}
            }
            return;
        }
        if(editing){
            var input=Input.inputString;
            if(!string.IsNullOrEmpty(input)){
                foreach(char ch in input){
                    if(ch=='\b'){if(query.Length>0)query=query[..^1];}
                    else if(ch=='\r'||ch=='\n')editing=false;
                    else if(!char.IsControl(ch)&&query.Length<40)query+=ch;
                }
                searchTime=now+.15f;
                if(searchLabel!=null)searchLabel.text=query+(editing?"|":"");
            }
        }
        if(searchTime>0&&now>=searchTime){searchTime=0;page=0;Refresh();Render();}
        var wheel=Input.mouseScrollDelta.y;
        if(wheel!=0&&now>nextScroll){
            var pos=Input.mousePosition;
            float x=(pos.x-width*.5f)/scale+960,y=(height*.5f-pos.y)/scale+H*.5f;
            int delta=wheel<0?1:-1;nextScroll=now+.13f;
            if(drop>=0){ScrollDrop(delta);return;}
            if(x>=242&&x<1242&&y>=166&&y<H-136)Turn(delta);
            return;
        }
        if(drop<0&&!editing){
            if(Input.GetKeyDown(KeyCode.PageDown))Turn(1);
            else if(Input.GetKeyDown(KeyCode.PageUp))Turn(-1);
            else if(Count>0&&(Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.UpArrow))){
                int i=First;while(i<Last&&Id(visible[i])!=focus)i++;
                i=Math.Clamp(i+(Input.GetKeyDown(KeyCode.DownArrow)?1:-1),0,Count-1);
                page=i/perPage;Select(Get(visible[i]));
            }
        }
    }
    static string N(int n)=>n.ToString("#,0",CultureInfo.GetCultureInfo("ru-RU"));
    static string Age(int age)=>age+(age%100>=11&&age%100<=14?" лет":age%10==1?" год":age%10>=2&&age%10<=4?" года":" лет");
    static string Club(Row row)=>row.Club==""?"Свободный агент":row.Club;
    string Gap(Row p)=>cutoff==null?"—":p.Rank<=target?"":"+"+N(cutoff.Elo-p.Elo+1);
}
using System.Reflection;
using UnityEngine;
using System.Text.Json;
using UImage=UnityEngine.UI.Image;

namespace Bone.Faceit;

// The authoritative model and every career mutation still belong to Better 2.1.
internal sealed class Row {
    public readonly string Id;
    public readonly string Nick;
    public readonly string Club;
    public readonly string Country;
    public readonly string Code;
    public readonly string Region;
    public readonly string Role;
    public readonly int Age;
    public readonly int Elo;
    public readonly int Rank;
    public readonly int Local;
    public readonly int Level;
    public readonly object Source;
    public Row(string Id,string Nick,string Club,string Country,string Code,string Region,string Role,int Age,int Elo,int Rank,int Local,int Level,object Source){
        this.Id=Id; this.Nick=Nick; this.Club=Club; this.Country=Country; this.Code=Code; this.Region=Region; this.Role=Role; this.Age=Age; this.Elo=Elo; this.Rank=Rank; this.Local=Local; this.Level=Level; this.Source=Source;
    }
}
internal sealed partial class Career {
    static readonly BindingFlags S=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    readonly Type type,data;
    readonly Dictionary<string,FieldInfo> fields=new();
    readonly Dictionary<string,MethodInfo> methods=new();
    readonly Dictionary<string,PropertyInfo> props=new();
    readonly Dictionary<string,Delegate> funcs=new();
    internal readonly Type Sidebar;
    internal readonly Type Overlay;
    internal readonly MethodInfo Pick;
    internal MethodInfo DataMethod(string name)=>methods.GetValueOrDefault(name);
    internal MethodInfo PeriodMethod=>methods["PeriodHistory"];
    internal MethodInfo OpenMethod=>methods["OpenProfile"];
    internal MethodInfo ParticipantMethod=>methods["OpenFaceitParticipant"];
    internal MethodInfo RenderMethod=>methods["Render"];
    internal Career(Assembly assembly,Assembly skin){
        Sidebar=skin.GetType("Sidebar",true);
        Overlay=skin.GetType("Overlay");
        Pick=Sidebar.GetMethod("Pick",S);
        type=assembly.GetType("IamgriBetter.History.FaceitScouting",true);
        data=assembly.GetType("IamgriBetter.History.FaceitCareerData",true);
        var player=type.GetNestedType("Player",BindingFlags.NonPublic);
        foreach(var p in player.GetProperties())props[p.Name]=p;
        foreach(var f in type.GetFields(S))fields[f.Name]=f;
        foreach(var m in type.GetMethods(S))methods[m.Name]=m;
        foreach(var key in new[]{"ranking","panel","selected","leaderboard","query","countries","roles","snapshot","countryCode","cachedImage"})
            if(!fields.ContainsKey(key))throw new MissingFieldException(key);
    }
    internal T Read<T>(string name)=>(T)fields[name].GetValue(null);
    internal T Prop<T>(object p,string name)=>(T)props[name].GetValue(p);
    internal T Fn<T>(string key) where T:Delegate {
        if(!funcs.TryGetValue(key,out var fn))funcs[key]=fn=(Delegate)data.GetField(key,S).GetValue(null);
        return (T)fn;
    }
    internal object Call(string name,params object[] args)=>methods[name].Invoke(null,args);
    internal object Skin(string name)=>Sidebar.GetField(name,S).GetValue(null);
    internal bool SettingsOpen=>(bool?)Overlay?.GetField("_open",S)?.GetValue(null)==true;
    internal void MakeHost(){
        var ui=Read<object>("ui");
        var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        uint accent=(uint)ui.GetType().GetProperty("Accent",flags).GetValue(ui);
        uint page=(uint)type.GetProperty("ProfileCanvas",S).GetValue(null);
        Call("Close");
        fields["paintedTheme"].SetValue(null,(accent,page));
        var host=Read<Transform>("host");
        var panel=(GameObject)ui.GetType().GetMethod("New",flags).Invoke(ui,new object[]{"BoneFaceitScouting",host,true});
        fields["panel"].SetValue(null,panel);
        fields["ranking"].SetValue(null,panel);
        ui.GetType().GetMethod("Inset",flags).Invoke(ui,new object[]{panel,12f,12f,10f,12f});
    }
    // DrawMatchTeam reads selected.Id synchronously. Never leave Better in its profile mode.
    internal void Match(object line,object player){
        var before=Read<object>("selected");
        try{
            fields["selected"].SetValue(null,player);
            Call("OpenMatch",line,0f);
        }catch{Call("CloseMatch");throw;}
        finally{fields["selected"].SetValue(null,before);}
    }
    internal GameObject Ranking=>Read<GameObject>("ranking");
    internal bool Visible {
        get {
            var rank=Ranking;
            if(!rank||!rank.activeInHierarchy||Read<object>("selected")!=null||Read<GameObject>("panel")!=rank)return false;
            if(!MainWindows.Instance||CalendarController.IsDayBeingComputed||
                (CalendarController.Instance&&CalendarController.Instance.IsDayInProgress))return false;
            var stamp=Read<(IntPtr,string,long)>("snapshot");
            return stamp.Item2==SlotController.CurrentSlot && stamp.Item3==GlobalValues.CurrentDate.Ticks/864000000000L;
        }
    }
    internal Array Board=>Read<Array>("leaderboard");
    internal string Country(string country)=>(string)Call("CountryName",country,true);
    internal Row Project(object p,int local=0,int rank=0){
        string Str(string key)=>Prop<string>(p,key)??"";
        var country=Str("Country");
        return new(Str("Id"),(string)Call("DisplayNick",p),Str("Club"),country,Read<Func<string,string>>("countryCode")(country)??"",
            Str("Region"),Str("Role"),Prop<int>(p,"Age"),Prop<int>(p,"Elo"),rank>0?rank:Prop<int>(p,"GlobalRank"),local,Prop<int>(p,"Level"),p);
    }
    internal readonly string[] Keys={"seasonOffset","countryIndex","regionIndex","ageFilter","eloFilter","roleFilter","sortMode","mode"};
    internal string[][] Options(){
        long Season(long ticks)=>(long)Call("SeasonOf",ticks/864000000000L);
        long now=Season(GlobalValues.CurrentDate.Ticks);
        int n=(int)Math.Clamp(now-Season(GlobalValues.StartGameDate.Ticks),0,100)+1;
        return new[]{
            Enumerable.Range(0,n).Select(i=>(string)Call("SeasonLabel",now-i,true,false)).ToArray(),
            Read<string[]>("countries").Select((v,i)=>i==0?"Все страны":Country(v)).ToArray(),
            new[]{"Все регионы","Европа","Северная Америка","Южная Америка","Юго-Восточная Азия","Океания","Прочие"},
            Read<int[]>("AgeLimits").Select(a=>a==0?"Любой возраст":"До "+a+" лет").ToArray(),
            Read<int[]>("EloLimits").Select(e=>e==0?"Любой Elo":"От "+e+" Elo").ToArray(),
            Read<string[]>("roles").Select((v,i)=>i==0?"Все роли":v).ToArray(),
            new[]{"По Elo","По таланту","По возрасту","По силе","По нику"}
        };
    }
    // Call the original filter synchronously. Restore its keys, returned array and cache even if it throws.
    internal object[] Filter(int[] selected,string query,bool saved){
        var savedFields=Keys.Concat(new[]{"query","filtered","filterKey"}).Select(k=>(fields[k],Read<object>(k))).ToArray();
        try{
            for(int i=0;i<Keys.Length;i++)fields[Keys[i]].SetValue(null,i==6&&selected[i]==4?0:selected[i]);
            fields["query"].SetValue(null,query);
            var results=(IEnumerable<object>)Call("Filtered");
            if(saved)results=results.Where(p=>Watch(Prop<string>(p,"Id")));
            if(selected[6]==4)results=results.OrderBy(p=>(string)Call("DisplayNick",p),StringComparer.CurrentCultureIgnoreCase);
            return results.ToArray();
        }finally{foreach(var (field,value) in savedFields)field.SetValue(null,value);}
    }
    internal DataPlayer Lookup(string id)=>DataBase<DataPlayers,DataPlayer>.Get(id);
    internal bool Watch(string id)=>Fn<Func<string,bool>>("InWatchlist")(id);
    internal bool Own(DataPlayer p)=>p!=null&&Fn<Func<DataPlayer,bool>>("Own")(p);
    internal bool Known(DataPlayer p)=>p!=null&&(Own(p)||Fn<Func<DataPlayer,bool>>("Known")(p));
    internal string Reason(DataPlayer p)=>!Known(p)?"Для игрока нужен пакет данных или отчёт скаута":
        Own(p)?"Игрок вашего клуба":Fn<Func<DataPlayer,string>>("CantScout")(p);
    internal string Assign(string id){
        if(!Visible)return "Рейтинг уже закрыт";
        var p=Lookup(id);string reason=Reason(p);
        if(!string.IsNullOrEmpty(reason))return reason;
        return Fn<Func<DataPlayer,string>>("Assign")(p)??"Нет ответа от скаута";
    }
    internal int Knowledge(DataPlayer player){
        if(Own(player))return 100;
        // Attributes and hidden traits have different scouting gates.
        if(!actions.TryGetValue("attributeKnowledge",out var get))
            actions["attributeKnowledge"]=get=Component("ScoutKnow").GetMethod("Knowledge",S);
        return (int)get.Invoke(null,new object[]{player,null});
    }
    internal string[] Stats(Row row){
        var p=Lookup(row.Id);
        if(p==null)return Enumerable.Repeat("—",6).ToArray();
        bool known=Known(p);
        var v=known?Fn<Func<DataPlayer,(float lo,float hi,float pot,float abi,float alo,float ahi)>>("View")(p):default;
        var value=Fn<Func<DataPlayer,int>>("MarketValue")(p);
        var pct=Knowledge(p);
        string Money(int x)=>x<=0?"—":(string)Call("FormatMoney",x);
        return new[]{known&&v.abi>0?$"{v.abi:0.#} / 5":"—",
            !known||v.hi<=0?"—":v.hi-v.lo<.05f?$"{v.hi:0.#} / 5":$"{v.lo:0.#}–{v.hi:0.#} / 5",
            row.Club==""?"—":Money(value),p.Salary>0?Money(p.Salary)+" / мес.":"—",$"{p.Form}%",$"{pct}%"};
    }
    // Keep Better's current slot and shirt variant in the cache key.
    internal Sprite CachedSprite(ImageLoaderType kind,string id){
        var look=Read<Func<string,string>>("imageLook");
        if(kind==ImageLoaderType.PLAYER&&look==null)return null;
        var key=(int)kind+":"+id+(kind==ImageLoaderType.PLAYER?"|"+SlotController.CurrentSlot+look(id):"");
        if(Read<Dictionary<string,Sprite>>("imageCache").TryGetValue(key,out var sprite)&&sprite&&sprite.texture)return sprite;
        sprite=Read<Func<ImageLoaderType,string,Sprite>>("cachedImage")?.Invoke(kind,id);
        return sprite&&sprite.texture?sprite:null;
    }
    internal UImage Request(GameObject parent,ImageLoaderType kind,string id)=>
        (UImage)Call("ImageSlot",parent,"FaceitSource",kind,id,0f,0f,0f,0f);
}
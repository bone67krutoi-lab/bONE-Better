using BepInEx;
using HarmonyLib;

using System.Reflection;
using UnityEngine;
using System.Text.Json;
using Obj=UnityEngine.Object;
namespace Bone22;

internal static class Kits {
    static Wardrobe worker;
    static Func<Dictionary<string,string>> preferences,originals;
    static Func<bool> nativeOnly;
    static Func<DataPlayer,bool> wrongPhoto;
    static Func<string,string> mapped;
    static HashSet<string> legacyBlue;
    static BepInEx.Configuration.ConfigEntry<string> initialChoices;
    static FieldInfo editing,src;
    static Func<DataTeam,string> nick;
    static Action<DataPlayer> refresh;
    static Assembly better;
    static readonly HashSet<string> pending=new(),failed=new();
    static readonly Dictionary<string,Sprite> rendered=new();
    static readonly Queue<string> order=new();
    static int main;
    static bool warned;
    static string slot;
    static float check;


    internal static void Attach(Type pp){
        main=Environment.CurrentManagedThreadId;
        better=pp.Assembly;
        nativeOnly=AccessTools.PropertyGetter(Plugin.TypeOf("IamgriBetter.History.PortraitFraming"),"NativeOnly").CreateDelegate<Func<bool>>();
        preferences=AccessTools.Method(pp,"Preferences").CreateDelegate<Func<Dictionary<string,string>>>();
        originals=AccessTools.Method(pp,"Originals").CreateDelegate<Func<Dictionary<string,string>>>();
        refresh=AccessTools.Method(pp,"Refresh").CreateDelegate<Action<DataPlayer>>();
        nick=AccessTools.Method(Plugin.TypeOf("HomeData"),"Nick",new[]{typeof(DataTeam)}).CreateDelegate<Func<DataTeam,string>>();
        src=AccessTools.Field(Plugin.TypeOf("PhotoSwap"),"_src");
        mapped=AccessTools.Method(Plugin.TypeOf("IamgriBetter.History.PortraitBlend"),"MigrateGrey").CreateDelegate<Func<string,string>>();
        wrongPhoto=AccessTools.Method(Plugin.TypeOf("PhotoSwap"),"NotHis").CreateDelegate<Func<DataPlayer,bool>>();
        worker=new Wardrobe(better);
        Fut.Attach(pp);
        editing=AccessTools.Field(pp,"editing");
        var existing=preferences().Where(p=>p.Key.EndsWith("|Spirit",StringComparison.Ordinal)
            &&p.Value?.StartsWith("SpiritBlue__",StringComparison.Ordinal)==true)
            .Select(p=>Choice(p.Key,p.Value));
        initialChoices=Plugin.Instance.Config.Bind("Portraits","RefitLegacyBlue",string.Join(",",existing),
            "Existing blue kit preferences to refit. Clear this once to keep their legacy sizing. New choices always use the selected size.");
        legacyBlue=new(initialChoices.Value.Split(',',StringSplitOptions.RemoveEmptyEntries),StringComparer.Ordinal);
        Plugin.Hooks.Patch(AccessTools.Method(pp,"SelectJersey"),postfix:new HarmonyMethod(typeof(Kits),nameof(AfterSelect)));
        Plugin.Hooks.Patch(AccessTools.Method(pp,"ResolveSelected"),prefix:new HarmonyMethod(typeof(Kits),nameof(Resolve)));
        Plugin.Info("Native uniform fitting enabled");
        ClubKits.Attach();
    }

    internal static string Preference(string key)=>preferences().GetValueOrDefault(key);
    static string Choice(string key,string value)=>Uri.EscapeDataString(key)+"|"+Uri.EscapeDataString(value);
    static void AfterSelect(string __0){
        try{
            if(editing.GetValue(null) is not DataPlayer player)return;
            string key=player.Id+"|"+player.TeamId;
            if(preferences().GetValueOrDefault(key)!=__0)return;
            bool update=Fut.Selected(player,key);
            if(slot==SlotController.CurrentSlot&&saved.Remove("manual:"+key)){
                Store(saved);
                update=true;
            }
            if(update)refresh(player);
            if(player.TeamId!="Spirit")return;
            string prefix=Uri.EscapeDataString(key)+"|";
            if(legacyBlue.RemoveWhere(k=>k.StartsWith(prefix,StringComparison.Ordinal))==0)return;
            initialChoices.Value=string.Join(",",legacyBlue);
            if(__0!=null)refresh(player);
        }catch(Exception e){Report(e);}
    }


    static Dictionary<string,string> saved=new();
    static string PathFor(string key)=>Path.Combine(Paths.ConfigPath,"bone22-kits-"+Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(key))+".json");
    internal static string Style(string team)=>saved.GetValueOrDefault(team,"auto");
    internal static string Team(DataTeam t)=>ClubNames.Kit(nick(t));
    internal static bool Available(string team,string kind)=>worker.Known(team)&&(!(kind is "25" or "26")||worker.Has(team,kind));
    static void Store(Dictionary<string,string> copy){
        string file=PathFor(slot);
        File.WriteAllText(file+".new",JsonSerializer.Serialize(copy));
        File.Move(file+".new",file,true);
    }
    internal static bool Set(DataTeam team,string kind){
        try{
            if(string.IsNullOrEmpty(slot)||slot!=SlotController.CurrentSlot||!Available(Team(team),kind))return false;
            var copy=new Dictionary<string,string>(saved);
            if(kind=="auto")copy.Remove(team.Id);else copy[team.Id]=kind;
            foreach(var key in copy.Keys.Where(s=>s.StartsWith("manual:")&&s.EndsWith("|"+team.Id,StringComparison.Ordinal)).ToArray())copy.Remove(key);
            var roster=team.GetAllPlayers();
            if(kind!="auto")for(int i=0;i<roster.Count;i++){
                var p=roster[i];
                if(p==null||p.TeamId!=team.Id)continue;
                string key=p.Id+"|"+team.Id;
                if(preferences().TryGetValue(key,out var choice))copy["manual:"+key]=choice;
            }
            Store(copy);
            saved=copy;
            for(int i=0;i<roster.Count;i++){
                var p=roster[i];
                if(p!=null)try{refresh(p);Ladder.Changed(p.Id,Current(p.Id));}catch(Exception e){Report(e);}
            }
            return true;
        }catch(Exception e){Report(e);return false;}
    }
    internal static Sprite Current(string id){
        Sprite sprite=null;
        return Resolve(id,ref sprite)?null:sprite;
    }
    static bool Resolve(string __0,ref Sprite __result){
        if(Environment.CurrentManagedThreadId!=main||string.IsNullOrEmpty(__0)||worker?.Ready!=true||
            !worker.Home.ContainsKey(__0))return true;
        try{
            var p=DataBase<DataPlayers,DataPlayer>.Get(__0);
            if(p==null||p.Id!=__0)return true;
            var result=string.IsNullOrEmpty(slot)
                ?(nativeOnly()||originals()?.ContainsKey(__0+":custom")==true?null:Fut.DefaultPhoto(p))
                :Request(p,null,out _);
            if(result==null)return true;
            __result=result;
            return false;
        }catch(Exception e){Report(e);return true;}
    }
    internal static Sprite Request(DataPlayer p,string style,out bool waiting){
        waiting=false;
        if(worker?.Ready!=true||nativeOnly()||p==null||string.IsNullOrEmpty(p.Id)||string.IsNullOrEmpty(p.TeamId)||
           !worker.Home.TryGetValue(p.Id,out var teams)||p.IsCustomPhoto||!string.Equals(p.Nick,p.Id,StringComparison.OrdinalIgnoreCase)||
           p.PhotoKey?.StartsWith("better-portrait-")==true||originals()?.ContainsKey(p.Id+":custom")==true)return null;
        string club=p.TeamId,id=p.Id;
        string preference=id+"|"+club;
        var chosen=preferences().GetValueOrDefault(preference);
        bool preview=style!=null;
        style??=Style(club);
        bool fut=Fut.Team(club);
        if(fut){
            chosen=Fut.Selection(preference,chosen);
            if(style!="auto"&&(preview||saved.GetValueOrDefault("manual:"+preference)==chosen))chosen=null;
            if(style is "auto" or "club" && chosen is null or "fut:red" or "fut:black"){
                var photo=Fut.Photo(id,chosen=="fut:black");
                if(photo!=null)return photo;
            }
            if(chosen=="fut:red")chosen=null;
        }
        if(chosen!=null&&(club!="Spirit"||!legacyBlue.Contains(Choice(preference,chosen)))&&
           (style=="auto"||!preview&&saved.GetValueOrDefault("manual:"+preference)!=chosen)){
            style=fut&&chosen=="fut:black"?null:worker.Variant(mapped(chosen));
            if(style==null)return null; // Custom art without a compatible texture keeps the personal selection.
        }
        string key=preference+"|"+GlobalValues.CurrentDate.Year+"|"+style;
        // Don't use a jersey from another save even in the slot change frame.
        if(slot!=SlotController.CurrentSlot)return null;
        if(rendered.TryGetValue(key,out var sprite)&&sprite!=null)return sprite;
        if(failed.Contains(key))return null;
        if(pending.Contains(key)){waiting=true;return null;}
        var team=DataBase<DataTeams,DataTeam>.Get(club);
        if(team==null)return null;
        var title=Team(team);
        if(string.IsNullOrEmpty(title)||!style.StartsWith("manual/")&&!Available(title,style))return null;
        // The January roster has older home shots even for some returning players.
        bool refit=(title is "The MongolZ" or "The MongolZ Academy") && id is not ("910" or "bLitz" or "cobrazera" or "Cobrazera");
        if(!fut&&!refit&&style=="auto"&&teams.Contains(title,StringComparer.OrdinalIgnoreCase)){
            if(title!="Spirit"||chosen==null){
                if(!preview&&!worker.Original(id))return null;
                style="original";key=preference+"|"+GlobalValues.CurrentDate.Year+"|"+style;
                if(rendered.TryGetValue(key,out var original)&&original!=null)return original;
                if(failed.Contains(key))return null;
                if(pending.Contains(key)){waiting=true;return null;}
            }
        }
        if(wrongPhoto(p))return null;
        string file=null;
        if(worker.SourceKey.TryGetValue(id,out string lookup)){
            if(src?.GetValue(null) is System.Collections.IDictionary sources&&sources[lookup] is object source)
                file=AccessTools.Field(source.GetType(),"Path").GetValue(source) as string;
            if(file==null&&!worker.CanReadExternal&&!worker.Original(id))return null;
        }
        if(pending.Count<32&&worker.Submit(new(key,id,club,title,style,file)))pending.Add(key);
        waiting=preview||pending.Contains(key);
        return null;
    }
    static void Report(Exception e){
        if(!warned){warned=true;Plugin.Warn("Jersey fallback: "+e);}
    }
    internal static void Tick(){
        if(worker==null)return;
        try{
            if(worker.Log.TryDequeue(out var note))Plugin.Warn(note);
            if(!worker.Ready)return;
            worker.Warm();
            if(Time.unscaledTime>=check){
                check=Time.unscaledTime+.15f;
                var current=SlotController.CurrentSlot;
                if(current!=slot){
                    slot=current;
                    failed.Clear();
                    saved=new();
                    if(!string.IsNullOrEmpty(slot)&&File.Exists(PathFor(slot)))
                        saved=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(PathFor(slot)))??new();
                }
            }
            if(worker.Complete.IsEmpty||CalendarController.IsDayBeingComputed||!worker.Complete.TryDequeue(out var result))return;
            var target=result.Outfit;
            pending.Remove(target.Key);
            if(result.Bytes==null){failed.Add(target.Key);return;}
            var player=DataBase<DataPlayers,DataPlayer>.Get(target.Id);
            if(player==null||player.TeamId!=target.Club||player.IsCustomPhoto)return;
            var tex=new Texture2D(result.W,result.H,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            Sprite sprite=null;
            try{
                tex.LoadRawTextureData(result.Bytes);
                tex.Apply(false,true);
                tex.name="bONE22 "+target.Key;
                sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f));
                if(sprite==null)throw new InvalidOperationException("Sprite missing");
                sprite.name=tex.name;
                rendered[target.Key]=sprite;
                order.Enqueue(target.Key);
                while(order.Count>96)rendered.Remove(order.Dequeue());
            }finally{if(sprite==null)Obj.Destroy(tex);}
            if(Request(player,null,out _)==sprite){
                refresh(player);Ladder.Changed(player.Id,sprite);
                Bone.Faceit.Plugin.Current?.RefreshKit(player.Id,sprite);
            }
            Plugin.Info($"Fitted {player.Nick} / {target.Team} / {target.Style} ({result.W}x{result.H})");
        }catch(Exception e){Report(e);}
    }
}
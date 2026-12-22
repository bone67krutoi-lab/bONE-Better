using BepInEx;
using HarmonyLib;
using UnityEngine;
namespace Bone22;

internal static class Fut {
    static Func<string,Sprite> load;
    static readonly HashSet<string> stock=new(StringComparer.OrdinalIgnoreCase){"dem0n","dziugss","SunPayus","xfl0ud","Krabeni"};
    static BepInEx.Configuration.ConfigEntry<string> old;
    static HashSet<string> legacy;
    static string Tag(string key,string choice)=>Uri.EscapeDataString(key+"="+choice);
    internal static bool Team(string team)=>team is "FUT" or "FUT Esports" or "FUT Esports Club";
    static bool Black(string choice)=>choice=="fut:black"||choice!=null&&
        (choice.Contains("BBstudio_FUT")||choice.Contains("bONE_FUT__")||choice.StartsWith("FUT__"));
    internal static void Attach(Type pp){
        load=AccessTools.Method(pp,"LoadPackSprite").CreateDelegate<Func<string,Sprite>>();
        var choices=AccessTools.Method(pp,"Preferences").CreateDelegate<Func<Dictionary<string,string>>>()();
        var values=choices.Where(x=>Team(x.Key.Split('|').Last())&&Black(x.Value)).Select(x=>Tag(x.Key,x.Value));
        old=Plugin.Instance.Config.Bind("Portraits","FutLegacy",string.Join(",",values),"Old FUT defaults. Explicit new selections take priority.");
        legacy=new(old.Value.Split(',',StringSplitOptions.RemoveEmptyEntries));
        var blend=Plugin.TypeOf("IamgriBetter.History.PortraitBlend");
        Plugin.Hooks.Patch(AccessTools.Method(blend,"SpecialKit"),postfix:new HarmonyMethod(typeof(Fut),nameof(Studio)));
        Plugin.Hooks.Patch(AccessTools.Method(pp,"ChosenKit"),postfix:new HarmonyMethod(typeof(Fut),nameof(Choice)));
    }
    internal static string Selection(string key,string choice)=>Black(choice)&&legacy.Contains(Tag(key,choice))?null:choice;
    internal static bool Selected(DataPlayer p,string key){
        if(!Team(p.TeamId))return false;
        string prefix=Uri.EscapeDataString(key+"=");
        if(legacy.RemoveWhere(x=>x.StartsWith(prefix,StringComparison.Ordinal))==0)return false;
        old.Value=string.Join(",",legacy);
        return true;
    }
    internal static Sprite DefaultPhoto(DataPlayer p){
        if(p==null||p.IsCustomPhoto||!stock.Contains(p.Id)||!Team(p.TeamId)||
           !string.Equals(p.Nick,p.Id,StringComparison.OrdinalIgnoreCase)||p.PhotoKey?.StartsWith("better-portrait-")==true)return null;
        string key=p.Id+"|"+p.TeamId;
        var selected=Selection(key,Kits.Preference(key));
        return selected is null or "fut:red" or "fut:black"?Photo(p.Id,selected=="fut:black"):null;
    }
    internal static Sprite Photo(string id,bool black=false){
        if(!stock.Contains(id))return null;
        return load(Path.Combine(Paths.BepInExRootPath,"emskin","photos",black?"":"fut-red",id+".png"));
    }
    static void Studio(ref string __result){
        if(__result=="BBstudio_FUT")__result=null;
    }
    static void Choice(DataPlayer __0,string __1,ref string __result){
        if(__0==null||__0.IsCustomPhoto||!Team(__0.TeamId))return;
        var selected=Selection(__1,Kits.Preference(__1));
        if(selected!=null){__result=selected;return;}
        __result=stock.Contains(__0.Id)?"fut:red":"bONE_FUT_Red__xfl0ud_2026";
    }
}
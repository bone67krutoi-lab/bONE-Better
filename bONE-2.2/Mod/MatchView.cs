using HarmonyLib;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using TMPro;
using UnityEngine;
using MapList=Il2CppSystem.Collections.Generic.List<MapOverallRecord>;

namespace Bone22;

// Only patch the display of an already played series. Never touch the match record.
internal static class MatchView {
    static Type page;
    static MethodInfo photo, placeTabs;
    static Func<DataMatch,MapList> archive;
    static Func<CultureInfo> culture;
    static readonly HashSet<string> reported=new();
    static readonly Dictionary<string,FieldInfo> fields=new();
    static FieldInfo F(string name) => fields.TryGetValue(name,out var f)? f :
        fields[name]=AccessTools.Field(page,name) ?? throw new MissingFieldException(name);
    static T Get<T>(string name)=>(T)F(name).GetValue(null);
    static HarmonyMethod Patch(string name)=>new(typeof(MatchView),name);
    static void Problem(string area,Exception e){
        if(reported.Add(area))Plugin.Warn(area+" — "+e.GetBaseException());
    }
    internal static void Attach(Type type){
        page=type;
        var look=Plugin.TypeOf("Look");
        photo=AccessTools.Method(look,"SetPhoto");
        placeTabs=AccessTools.Method(look,"PlaceTabs");
        var maps=Plugin.TypeOf("IamgriBetter.History.ArchivedMaps");
        archive=AccessTools.Method(maps,"Read").CreateDelegate<Func<DataMatch,MapList>>();
        culture=AccessTools.PropertyGetter(Plugin.TypeOf("Tr"),"Culture").CreateDelegate<Func<CultureInfo>>();
        foreach(var name in new[]{"_date","_mvp","_statsTitle","_statsW","_mvpPanel","_maps","_sel","_statsEmpty","_matchId"})F(name);
        Plugin.Hooks.Patch(AccessTools.Method(type,"Load"),prefix:Patch(nameof(Reset)),postfix:Patch(nameof(Date)),transpiler:Patch(nameof(Replace)));
        Plugin.Hooks.Patch(AccessTools.Method(type,"FillMvp"),transpiler:Patch(nameof(Replace)),finalizer:Patch(nameof(ProtectMvp)));
        Plugin.Hooks.Patch(AccessTools.Method(type,"FillStats"),transpiler:Patch(nameof(Replace)));
        Plugin.Hooks.Patch(AccessTools.Method(type,"Shut"),postfix:Patch(nameof(Invalidate)));
        Plugin.Info("Post-match: separate MVP and scoreboard, archive fallback enabled");
    }
    // A view can be reopened after the match storage finished committing this id.
    static void Invalidate()=>F("_matchId").SetValue(null,null);
    static void Reset()=>F("_mvp").SetValue(null,null);
    static void Date(DataMatch __0){
        try {
            var c=culture();
            if(c.TwoLetterISOLanguageName!="ru")return;
            var d=__0.Date;
            F("_date").SetValue(null,new DateTime(d.Year,d.Month,d.Day).ToString("d MMMM yyyy",c));
        }catch(Exception e){Problem("date",e);}
    }
    static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions, MethodBase original){
        var (from,to)=original.Name switch {
            "Load"=>(AccessTools.PropertyGetter(typeof(DataMatch),"MapStats"),nameof(Read)),
            "FillMvp"=>(photo,nameof(Portrait)),
            "FillStats"=>(placeTabs,nameof(Tabs)),
            _=>throw new NotSupportedException(original.Name)
        };
        int found=0;
        foreach(var line in instructions){
            if(line.Calls(from)){
                line.opcode=OpCodes.Call;
                line.operand=AccessTools.Method(typeof(MatchView),to);
                found++;
            }
            yield return line;
        }
        if(found!=1)throw new InvalidOperationException("Unexpected calls in "+original.Name);
    }
    static bool Complete(DataMatch match,MapList list){
        var ids=match.MapStatsIds;
        if(list==null || ids==null || ids.Count==0 || list.Count!=ids.Count)return false;
        for(int i=0;i<ids.Count;i++)if(list[i]?.Id!=ids[i])return false;
        return true;
    }
    static MapList Read(DataMatch match){
        MapList live=null;
        try{
            live=match.MapStats;
            if(Complete(match,live)||!match.IsMatchOver||match.MapStatsIds==null||match.MapStatsIds.Count==0)return live;
        }catch(Exception e){Problem("live records",e);}
        return Recover(match,live);
    }
    static MapList Recover(DataMatch match,MapList live){
        try{
            var saved=archive(match);
            if(Complete(match,saved))return saved;
        }catch(Exception e){Problem("saved records",e);}
        return live;
    }
    static void Portrait(object slot,object logos,string player,uint color,string club){
        var go=AccessTools.Field(slot.GetType(),"Go")?.GetValue(slot) as GameObject;
        try{
            photo.Invoke(null,new object[]{slot,logos,player,color,club});
            if(go!=null&&!go.activeSelf)go.SetActive(true);
        }catch(Exception e){
            // Do not display a portrait from the previous series on a failed lookup.
            if(go!=null)go.SetActive(TryFallback(slot,player));
            Problem("MVP portrait",e);
        }
    }
    static bool TryFallback(object slot,string id){
        try{
            if(string.IsNullOrEmpty(id))return false;
            var pp=Plugin.TypeOf("IamgriBetter.History.PlayerPortrait");
            var sprite=AccessTools.Method(pp,"ResolveSelected").Invoke(null,new object[]{id}) as Sprite;
            if(sprite==null && id==Path.GetFileName(id) && !id.Contains(':')){
                var file=Path.Combine(BepInEx.Paths.BepInExRootPath,"emskin","photos",id+".png");
                if(File.Exists(file))sprite=AccessTools.Method(pp,"LoadPackSprite").Invoke(null,new object[]{file}) as Sprite;
            }
            if(sprite==null)return false;
            var pic=AccessTools.Field(slot.GetType(),"Pic").GetValue(slot);
            var image=AccessTools.Field(pic.GetType(),"Img").GetValue(pic) as UnityEngine.UI.Image;
            if(image==null)return false;
            image.sprite=sprite;
            image.color=Color.white;
            image.enabled=true;
            image.gameObject.SetActive(true);
            return true;
        }catch(Exception e){Problem("backup portrait",e);return false;}
    }
    static Exception ProtectMvp(Exception __exception){
        // A missing cosmetic element must never suppress FillStats(), which runs next.
        try{
            var panel=Get<GameObject>("_mvpPanel");
            if(panel!=null && panel.activeSelf!=(__exception==null))panel.SetActive(__exception==null);
        }catch(Exception e){Problem("MVP visibility",e);}
        if(__exception!=null)Problem("MVP panel",__exception);
        return null;
    }
    static void Tabs(object tabs,float x,float y,float w,float h){
        var title=Get<TMP_Text>("_statsTitle");
        var space=Get<float>("_statsW")-18;
        if(title!=null)x=Math.Max(x,Math.Min(210,MathF.Ceiling(title.preferredWidth)+36));
        placeTabs.Invoke(null,new object[]{tabs,x,y,Math.Min(w,Math.Max(1f,space-x)),h});
    }
}

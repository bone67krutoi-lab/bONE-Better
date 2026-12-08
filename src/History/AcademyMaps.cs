using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using IamgriGrandSlam;
using MapList=Il2CppSystem.Collections.Generic.List<MapType>;
namespace IamgriBetter.History;

internal static class AcademyMaps {
    static EmSkinUi ui;
    static object tabs;
    static bool academy;
    [ThreadStatic] static bool inPracticeDay;
    static DataTeam Main()=>GlobalValues.DataTeam;
    static DataTeam Selected()=>academy?Main()?.GetAcademyTeam()??Main():Main();
    static string SelectedId()=>Selected()?.Id;
    static bool IsAcademy(DataTeam t)=>t!=null && t.IsAcademy && Main()?.GetAcademyTeam()?.Id==t.Id;
    internal static void Attach(EmSkinUi bridge,Harmony h){
        ui=bridge;tabs=null;academy=false;mapTeam=null;var page=ui.Type("TrainingPage");
        HarmonyMethod Hook(string n)=>new(typeof(AcademyMaps),n);
        h.Patch(AccessTools.Method(page,"Build"),postfix:Hook(nameof(Build)));
        h.Patch(AccessTools.Method(page,"Layout"),postfix:Hook(nameof(Layout)));
        h.Patch(AccessTools.Method(page,"MapOrder"),postfix:Hook(nameof(MapOrder)));
        h.Patch(AccessTools.Method(page,"Fill"),prefix:Hook(nameof(MapScope)),finalizer:Hook(nameof(EndMapScope)));
        h.Patch(AccessTools.Method(ui.Type("HomeData"),"MyTeam"),postfix:Hook(nameof(MapTeam)));
        h.Patch(AccessTools.Method(ui.Type("HomeData"),"MyTeamId"),postfix:Hook(nameof(MapId)));
        h.Patch(AccessTools.Method(typeof(MapTrainingEngine),"GetDailyDelta"),prefix:Hook(nameof(MapDelta)));
        foreach(string n in new[]{"ToggleAuto","ToggleTrain","Perma"})
            h.Patch(AccessTools.Method(page,n),transpiler:Hook(nameof(RouteCalls)));
        h.Patch(AccessTools.Method(ui.Type("MapPools"),"PracticeDay"),prefix:Hook(nameof(BeginPractice)),finalizer:Hook(nameof(EndPractice)));
        h.Patch(AccessTools.Method(ui.Type("MapPools"),"StartPractice"),postfix:Hook(nameof(AcademyDay)));
    }
    static IEnumerable<CodeInstruction> RouteCalls(IEnumerable<CodeInstruction> instructions){
        var replace=new Dictionary<System.Reflection.MethodInfo,System.Reflection.MethodInfo>();
        void Bind(Type original,string from,string to)=>replace[AccessTools.Method(original,from)]=AccessTools.Method(typeof(AcademyMaps),to);
        Bind(ui.Type("HomeData"),"MyTeam",nameof(Selected));
        Bind(ui.Type("HomeData"),"MyTeamId",nameof(SelectedId));
        Bind(typeof(MapTrainingEngine),"GetDailyDelta",nameof(Delta));
        Bind(typeof(MapTrainingEngine),"ToggleTrainingMap",nameof(Toggle));
        Bind(typeof(MapTrainingEngine),"TogglePermaPick",nameof(Pick));
        Bind(typeof(MapTrainingEngine),"TogglePermaBan",nameof(Ban));
        foreach(var i in instructions){
            if(i.operand is System.Reflection.MethodInfo m && replace.TryGetValue(m,out var target)){
                i.opcode=OpCodes.Call;i.operand=target;
            }
            yield return i;
        }
    }
    static void MapOrder(ref List<MapType> __result){
        if((__result==null || __result.Count==0) && GlobalValues.MapPool!=null)
            __result=GlobalValues.MapPool.ToArray().Distinct().ToList();
    }
    [ThreadStatic] static DataTeam mapTeam;
    static void MapScope(out DataTeam __state){
        __state=mapTeam;
        var panel=ui.Static("TrainingPage","_maps") as GameObject;
        mapTeam=academy && panel!=null && panel.activeSelf?Main()?.GetAcademyTeam():null;
    }
    static void EndMapScope(DataTeam __state){mapTeam=__state;}
    static void MapTeam(ref DataTeam __result){if(mapTeam!=null)__result=mapTeam;}
    static void MapId(ref string __result){if(mapTeam!=null)__result=mapTeam.Id;}
    static bool MapDelta(MapTrainingEngine __instance,MapType __0,ref float __result){
        if(mapTeam==null)return true;
        __result=Delta(__instance,__0);return false;
    }
    static void Build(){
        var root=ui.Static("TrainingPage","_root") as GameObject;
        if(root==null)return;
        academy=false;
        tabs=ui.Call("Look","NewTabs",root.transform,"MapSquad",new[]{ModLocale.Pick("Основной состав","Main squad"),ModLocale.Pick("Академия","Academy")},(Action<int>)(n=>{
            academy=n==1;ui.Call("Look","SelectTab",tabs,n);
            AccessTools.Field(ui.Type("TrainingPage"),"_dirty").SetValue(null,true);
        }),ui.Static("TrainingPage","_clickables"));
        Layout();
    }
    static void Layout(){
        if(tabs==null)return;
        var go=EmSkinUi.Field<GameObject>(tabs,"Go");
        if(go==null)return;
        var maps=ui.Static("TrainingPage","_maps") as GameObject;
        bool available=Main()?.GetAcademyTeam() is DataTeam a && a.Id!=Main().Id;
        go.SetActive(maps!=null && maps.activeSelf && available);
        if(!available)academy=false;
        if(go.activeSelf){ui.Call("Look","PlaceTabs",tabs,492f,0f,292f,38f);ui.Call("Look","SelectTab",tabs,academy?1:0);}
    }
    static float Delta(MapTrainingEngine engine,MapType map){
        var t=Selected();if(!academy || !IsAcademy(t))return engine.GetDailyDelta(map);
        return t.MapTrainingYesterday!=null && t.MapTrainingYesterday.TryGetValue(map,out var prev)?engine.GetMapStrength(t.Id,map)-prev:0f;
    }
    static void Toggle(MapTrainingEngine engine,MapType map){
        var t=Selected();if(!academy || !IsAcademy(t)){engine.ToggleTrainingMap(map);return;}
        var maps=t.TrainingMaps??=new MapList();
        if(maps.Contains(map)){maps.Remove(map);return;}
        if(MapTrainingEngine.IsTrainable(map) && maps.Count<MapTrainingEngine.MaxActiveMaps)maps.Add(map);
    }
    static void Pick(MapTrainingEngine e,MapType m)=>Veto(e,m,true);
    static void Ban(MapTrainingEngine e,MapType m)=>Veto(e,m,false);
    static void Veto(MapTrainingEngine e,MapType m,bool pick){
        var t=Selected();
        if(!academy || !IsAcademy(t)){if(pick)e.TogglePermaPick(m);else e.TogglePermaBan(m);return;}
        var list=pick?(t.PermaPickMaps??=new MapList()):(t.PermaBanMaps??=new MapList());
        if(list.Remove(m))return;
        var opposite=pick?t.PermaBanMaps:t.PermaPickMaps;
        opposite?.Remove(m);
        list.Add(m);
    }
    static void BeginPractice(out bool __state){__state=inPracticeDay;inPracticeDay=true;}
    static void EndPractice(bool __state){inPracticeDay=__state;}
    internal static void WithoutMapPools(){
        if(ui.Static("MapPools","Enabled") is BepInEx.Configuration.ConfigEntry<bool> cfg && cfg.Value)return;
        var a=Main()?.GetAcademyTeam();
        if(!IsAcademy(a) || GlobalValues.MapPool==null)return;
        var pool=GlobalValues.MapPool.ToArray().ToList();
        if((int)ui.Call("MapPools","StartPractice",a,pool)>=0)ApplyDay(a,pool,MapTrainingEngine.BaseDailyGain);
    }
    static void AcademyDay(DataTeam t,List<MapType> pool,ref int __result){
        if(!inPracticeDay || __result<0 || !t.IsAcademy || !IsAcademy(t))return;
        var rating=ui.Call("MapPools","For",t);
        float gain=rating==null?MapTrainingEngine.BaseDailyGain:EmSkinUi.Field<float>(rating,"Gain");
        if(ApplyDay(t,pool,gain))__result=-1;
    }
    static bool ApplyDay(DataTeam t,List<MapType> pool,float gain){
        var selected=MapTrainingEngine.GetEffectiveTrainingMaps(t);
        var strength=t.MapTraining;
        if(strength==null || selected==null)return false;

        var yesterday=t.MapTrainingYesterday??=new Il2CppSystem.Collections.Generic.Dictionary<MapType,float>();
        var month=t.MapTrainingMonthAgo??=new Il2CppSystem.Collections.Generic.Dictionary<MapType,float>();
        foreach(var m in pool){
            if(!strength.TryGetValue(m,out float old))continue;
            yesterday[m]=old;
            if(!month.ContainsKey(m)||GlobalValues.CurrentDate.Day==1)month[m]=old;
            strength[m]=Math.Clamp(old+(selected.Contains(m)?gain:0f)-(float)Math.Pow(Math.Max(0,old)/50f,1.3),0,100);
        }
        // EMSkin's AI practice must not apply a second, automatically selected plan.
        return true;
    }
}

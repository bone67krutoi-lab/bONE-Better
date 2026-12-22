using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
namespace Bone22;

internal static class Seasons {
    static readonly string Folder=Path.Combine(Paths.PluginPath,"IamgriBetter","Seasons");
    static readonly string Archive=Path.Combine(Folder,"Season2026.emdb");
    static readonly string Seed=Path.Combine(Folder,"iamgri mod (no iamgri Team) — VRS 2026-12-22 HLTV 26DADD34.emdb");
    static Type db,menu,gear,feed;
    static bool historical,waiting,explicitJanuary;
    static float started;
    static GameObject panel;
    static object left,right;
    static ConfigEntry<string> kept;
    static bool IsArchive(string file)=>string.Equals(file,Archive,StringComparison.OrdinalIgnoreCase);
    static object Read(Type type,string field)=>AccessTools.Field(type,field).GetValue(null);
    static object Call(Type type,string method,params object[] args)=>AccessTools.Method(type,method).Invoke(null,args);
    static HarmonyMethod Last(string method)=>new(typeof(Seasons),method){priority=Priority.Last};
    internal static void Attach(){
        if(!File.Exists(Archive)||!File.Exists(Seed))return;
        db=Plugin.TypeOf("DatabaseKeeper");menu=Plugin.TypeOf("MainMenuPage");gear=Plugin.TypeOf("GearKit");
        feed=Plugin.TypeOf("IamgriBetter.History.VrsDatabaseRefresh");
        kept=(ConfigEntry<string>)Read(db,"Kept");
        historical=IsArchive(kept.Value);
        Plugin.Hooks.Patch(AccessTools.Method(db,"DbPath"),postfix:Last(nameof(PathFor)));
        Plugin.Hooks.Patch(AccessTools.Method(feed,"CaptureRequest"),prefix:new HarmonyMethod(typeof(Seasons),nameof(AllowRating)));
        Plugin.Hooks.Patch(AccessTools.Method(typeof(CareerStartYear),"Apply"),prefix:Last(nameof(Before)),postfix:Last(nameof(After)));
        Plugin.Hooks.Patch(AccessTools.Method(menu,"BuildSaves"),postfix:Last(nameof(Build)));
        Plugin.Info("Season selector ready");
    }
    static void PathFor(string __0,ref string __result){
        if(historical)__result=Archive;
        else if(__0=="iamgri mod (no iamgri Team).emdb" && Path.GetFileName(__result)==__0)__result=Seed;
    }
    static bool AllowRating()=>!historical&&!IsArchive(EmdbCsvOverride.CurrentPath);
    static bool UsingArchive()=>historical&&IsArchive(EmdbCsvOverride.CurrentPath);
    static void Before(int __0){
        if(__0==2026&&UsingArchive())GlobalValues.DefaultStartGameDate=new Il2CppSystem.DateTime(new DateTime(2026,1,1).Ticks);
    }
    static void After(int __0){
        if(__0!=2026||(!UsingArchive()&&!explicitJanuary))return;
        var date=new Il2CppSystem.DateTime(new DateTime(UsingArchive()?2026:2027,1,1).Ticks);
        GlobalValues.StartGameDate=date;GlobalValues.CurrentDate=date;
        Call(Plugin.TypeOf("IamgriBetter.History.JanuaryCareer"),"NewCareer");
        Plugin.Info("Career started "+date.Year+"-01-01");
    }
    static void Select(bool old){
        if(waiting||ImportQueue.IsReimporting)return;
        historical=old;explicitJanuary=!old;
        kept.Value=(string)Call(db,"get_OursPath");
        AccessTools.Field(db,"_tries").SetValue(null,0);
        AccessTools.Field(db,"_appliedAt").SetValue(null,-1f);
        started=Time.unscaledTime;waiting=true;
        Paint();
        Plugin.Info("Season selected "+kept.Value);
    }
    static void Build(GameObject __0){
        if(!(bool)Call(menu,"get_NewSlot"))return;
        var start=__0.transform.Find("Start");
        if(!start)return;
        panel=__0;
        var clicks=Read(menu,"_cardClicks");
        object Button(bool old,float x){
            var b=Call(gear,"Button",start,"Bone"+(old?"2026":"2027"),old?"2026":"2027",15f,old==historical,(Action)(()=>Select(old)),clicks);
            Call(gear,"PlaceButton",b,x,24f,196f,44f);
            return b;
        }
        left=Button(true,626);right=Button(false,832);
        Paint();
    }
    static void Paint(){
        if(!panel||!panel.activeInHierarchy||!(bool)Call(menu,"get_NewSlot"))return;
        for(int i=0;i<panel.transform.childCount;i++){
           var child=panel.transform.GetChild(i);
           if(child.name!="Start")child.gameObject.SetActive(!waiting);
           else child.Find("Create")?.gameObject.SetActive(!waiting);
        }
        Call(gear,"SetButton",left,waiting&&historical?"Загрузка…":"2026  ·  1 января",historical);
        bool november=((ConfigEntry<bool>)Read(Plugin.TypeOf("IamgriBetter.History.RealisticCareer"),"enabled")).Value;
        Call(gear,"SetButton",right,waiting&&!historical?"Загрузка…":"2027  ·  VRS",!historical&&(!november||explicitJanuary));
    }
    internal static void Tick(){
        if(!waiting||Time.frameCount%10!=0)return;
        if(ImportQueue.IsReimporting)return;
        if(!(bool)Call(db,"get_InUse")||!(bool)Call(db,"MenuIdle")){
            if(Time.unscaledTime-started<45)return;
            Plugin.Warn("Season import timed out");
            explicitJanuary=false;historical=IsArchive(EmdbCsvOverride.CurrentPath);
            kept.Value=EmdbCsvOverride.CurrentPath??"";
        }
        waiting=false;Paint();
    }
}
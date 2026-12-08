using System;
using System.Collections;
using System.Linq;
using System.Threading;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
namespace IamgriBetter.History;
internal static class ProfileRecovery
{
    private static readonly Harmony native=new("local.iamgri.better.profile-recovery.native");
    private static readonly Harmony core=new("local.iamgri.better.profile-recovery.core");
    private static EmSkinUi ui;
    private static readonly RecoveryState recovery=new();
    private static int mainThread;
    private static IntPtr window;
    private static string windowSlot;
    private static bool repairing,installed;
    internal static void Attach(EmSkinUi bridge)
    {
        ui=bridge; mainThread=Environment.CurrentManagedThreadId; core.UnpatchSelf();
        if(!installed)
        {
            foreach(var method in typeof(MatchesEngine).GetMethods().Where(m=>m.Name=="EndMatch" && m.GetParameters().Length>0 && m.GetParameters()[0].ParameterType==typeof(DataMatch)))
                try { native.Patch(method,postfix:new HarmonyMethod(typeof(ProfileRecovery),nameof(MatchEnded))); } catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/UI] Match hook unavailable: "+e.Message); }
            native.Patch(AccessTools.Method(typeof(PlayerOverview),"Renew"),prefix:new HarmonyMethod(typeof(ProfileRecovery),nameof(BeforeRenew)));
            installed=true;
        }
        // A scene can invalidate native TMP pointers while the managed text cache survives.
        Optional("PlayerMain","SetText",nameof(BeforeText),true);
        Optional("PostMatch","Shut",nameof(Returned));
        Optional("Entry","Rescene",nameof(Returned));
        Optional("PlayerMain","Teardown",nameof(Cleared));
        Optional("TrainingTab","Teardown",nameof(TrainingCleared));
        ui.Call("PlayerMain","ClearShown");
    }
    private static void Optional(string type,string method,string handler,bool prefix=false)
    {
        FeatureAttachment.Run("profile recovery "+type+"."+method,()=>{
            var target=AccessTools.Method(ui.Type(type),method);
            if(target==null)throw new MissingMethodException(type,method);
            if(prefix)core.Patch(target,prefix:new HarmonyMethod(typeof(ProfileRecovery),handler));
            else core.Patch(target,postfix:new HarmonyMethod(typeof(ProfileRecovery),handler));
        },message=>BetterPlugin.Instance.Log.LogWarning(message));
    }
    private static void Cleared()
    {
        // Native Teardown destroys the header but retains the pooled chip tuples.
        // The next FillHeader must allocate chips under the new live header.
        if(ui.Static("PlayerMain","_chipGos") is IList chips) chips.Clear();
        ui.Call("PlayerMain","ClearShown");
    }
    private static void TrainingCleared()
    {
        // EMSkinCore TrainingTab.Teardown destroys _root (including _devPanel children)
        // and clears all other pooled lists except _monthLabels, causing MissingReferenceException in FillChart.
        if(ui.Static("TrainingTab","_monthLabels") is IList labels) labels.Clear();
    }
    private static void Returned() => recovery.Mark();
    private static void MatchEnded(DataMatch __0)
    {
        if(__0!=null && __0.IsMatchOver && (__0.Team1Id==GlobalValues.TeamId || __0.Team2Id==GlobalValues.TeamId)) recovery.Mark();
    }
    private static void BeforeText(TMPro.TMP_Text __0,string __1)
    {
        if(!recovery.Pending) return;
        try { if(__0!=null && __1!=null && __0.text!=__1) ui.Call("PlayerMain","Forget",__0); } catch { /* Ignore a destroyed native text component during scene teardown. */ }
    }
    private static void BeforeRenew(PlayerOverview __instance)
    {
        if(ui==null || repairing || !recovery.Pending || __instance==null || Environment.CurrentManagedThreadId!=mainThread || (ui.Static("PostMatch","_open") is true)) return;
        int token=recovery.Capture();
        try
        {
            repairing=true;
            var page=__instance.transform;
            for(int n=0;n<8 && page!=null && page.name!="Player";n++) page=page.parent;
            if(page==null || !page.gameObject.activeInHierarchy) return;
            // Bind the *current* scene before restoring CanvasGroups. The old page
            // may still be cached after a 3D scene return.
            Set("_page",page); Set("_ov",__instance);
            // Restore only panels controlled by PlayerMain; leave other UI visibility untouched.
            ui.Call("PlayerMain","Hide","Attributes",false);
            ui.Call("PlayerMain","Hide","Overview",false);
            ui.Call("PlayerMain","Hide","Statistic",false);
            foreach(string type in new[]{"PlayerFrame","PlayerStats","PlayerContract","TrainingTab","ScoutReportTab","PlayerMain"}) ui.Call(type,"Teardown");
            Set("_page",page); Set("_ov",__instance); Set("_nextSearch",0); Set("_errs",0);
            ui.Call("PlayerMain","ClearShown");
            if(ui.Static("PlayerModel","_cache") is IDictionary cache) cache.Clear();
            recovery.Complete(token);
            BetterPlugin.Instance.Log.LogInfo("[Better/UI] Rebuilt player tabs, statistics and attributes after returning from match.");
        }
        catch(Exception e) { recovery.Complete(token); BetterPlugin.Instance.Log.LogWarning("[Better/UI] Recovery failed once; automatic rebuild loop stopped: "+e.Message); }
        finally { repairing=false; }
    }
    private static void Set(string name,object value)
    {
        var field=AccessTools.Field(ui.Type("PlayerMain"),name);
        if(field==null) return;
        if(value!=null && !field.FieldType.IsInstanceOfType(value)) value=Convert.ChangeType(value,field.FieldType,System.Globalization.CultureInfo.InvariantCulture);
        field.SetValue(null,value);
    }
    internal static void Tick()
    {
        if(ui==null || repairing) return;
        var windows=MainWindows.Instance;
        if(windows==null) return;
        string slot=SlotController.CurrentSlot;
        if(window!=IntPtr.Zero && window!=windows.Pointer && windowSlot==slot) recovery.Mark();
        window=windows.Pointer; windowSlot=slot;
        if(!recovery.Pending || (ui.Static("PostMatch","_open") is true) || windows._currentWindowName!="player") return;
        ui.Call("PlayerMain","Page");
        var overview=ui.Static("PlayerMain","_ov") as PlayerOverview;
        if(overview!=null && overview._player!=null && overview.gameObject.activeInHierarchy) overview.Renew(overview._player);
    }
}

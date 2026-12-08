using System;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class ScoutMemorySafety
{
    internal sealed class Snapshot
    {
        internal readonly List<DataMatch> Roots=new();
        internal readonly Dictionary<ulong,IntPtr> Addresses=new();
        internal Snapshot Previous;
        internal string Team;
    }
    [ThreadStatic] private static Snapshot active;
    internal static void Attach(EmSkinUi ui,Harmony patches)
    {
        bridge=ui;
        patches.Patch(AccessTools.Method(ui.Type("ScoutMini"),"Fill"),prefix:new HarmonyMethod(typeof(ScoutMemorySafety),nameof(EnterMini)),finalizer:new HarmonyMethod(typeof(ScoutMemorySafety),nameof(LeaveMini)));
        patches.Patch(AccessTools.Method(ui.Type("ScoutPerf"),"YearPlace"),prefix:new HarmonyMethod(typeof(ScoutMemorySafety),nameof(UseWarmRanking)));
        patches.Patch(AccessTools.Method(ui.Type("ScoutPerf"),"Of"),prefix:new HarmonyMethod(typeof(ScoutMemorySafety),nameof(Before)),finalizer:new HarmonyMethod(typeof(ScoutMemorySafety),nameof(After)));
        patches.Patch(AccessTools.Method(ui.Type("ScoutPerf"),"LoadedMatches"),prefix:new HarmonyMethod(typeof(ScoutMemorySafety),nameof(Loaded)));
        // Discard the old unrooted pointer dictionary, including after core reload.
        var type=ui.Type("ScoutPerf");
        AccessTools.Field(type,"_loaded")?.SetValue(null,null);
        AccessTools.Field(type,"_loadedDay")?.SetValue(null,-1L);
        BetterPlugin.Instance.Log.LogInfo("[Better/Scout] Match pointers rebuilt from typed live chunks and rooted for each scouting calculation.");
    }
    private static EmSkinUi bridge;
    [ThreadStatic] private static int miniDepth;
    private static void EnterMini()=>miniDepth++;
    private static void LeaveMini()=>miniDepth--;
    private static bool UseWarmRanking(ref (bool,bool,bool) __result)
    {
        if(miniDepth==0)return true;
        var today=new DateTime(GlobalValues.CurrentDate.Ticks).Date;
        if(bridge.Static("ScoutPerf","_yearDay") is DateTime cached && cached==today && bridge.Static("ScoutPerf","_yearTop")!=null)return true;
        // Annual comparison is optional in the compact card. Explicit full reports retain their calculation.
        __result=(false,false,today.Month>=4);
        return false;
    }
    internal static ulong Key(string id)
    {
        if(id==null)return 0;
        unchecked { ulong hash=14695981039346656037UL;foreach(char c in id){hash^=c;hash*=1099511628211UL;}return hash; }
    }
    private static Snapshot Capture(string team)
    {
        var snapshot=new Snapshot();
        // Never reconstruct a native object from yesterday's bare address.
        // These wrappers own IL2CPP GC handles until Of's finalizer completes.
        var storage=Singleton<MatchStorage>.Instance;
        var chunks=storage?._chunks;var index=storage?._indexMap;
        var history=string.IsNullOrEmpty(team)?null:DataBase<TeamStatsDatabase,EntityStats>.Get(team)?.OverAll?._matchHistory;
        if(chunks==null || index==null || history==null)return snapshot;
        var ids=history.ToArray();
        long cutoff=new DateTime(GlobalValues.CurrentDate.Ticks).Date.AddMonths(-6).Ticks;
        // Only this player's team's recent, already-loaded matches are needed.
        // Do not walk or retain every match in a multi-year career.
        for(int i=ids.Length-1;i>=0;i--)
        {
            string id=ids[i];if(id==null || !index.TryGetValue(id,out string key) || !chunks.TryGetValue(key,out var chunk))continue;
            var entities=chunk?.Entities;
            if(entities==null || !entities.TryGetValue(id,out var match) || match==null)continue;
            if(match.Date.Ticks<cutoff)break;
            snapshot.Roots.Add(match);snapshot.Addresses[Key(id)]=match.Pointer;
        }
        return snapshot;
    }
    private static void Before(DataPlayer __0,out Snapshot __state)
    {
        __state=new Snapshot{Previous=active,Team=__0?.TeamId};active=__state;
    }
    private static bool Loaded(ref Dictionary<ulong,IntPtr> __result)
    {
        // This private helper is only used inside ScoutPerf.Of. An unexpected
        // out-of-scope call receives an empty set rather than unowned addresses.
        if(active!=null)
        {
            try { var live=Capture(active.Team);active.Roots.AddRange(live.Roots);foreach(var pair in live.Addresses)active.Addresses[pair.Key]=pair.Value; }
            catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Scout] Live match snapshot unavailable; detailed match statistics skipped: "+e.Message);active.Roots.Clear();active.Addresses.Clear(); }
        }
        __result=active?.Addresses??new Dictionary<ulong,IntPtr>();return false;
    }
    private static Exception After(Snapshot __state,Exception __exception)
    {
        active=__state?.Previous;
        GC.KeepAlive(__state);
        return __exception;
    }
}

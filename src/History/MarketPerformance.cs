using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class MarketPerformance
{
    [ThreadStatic] static int scanDepth;
    [ThreadStatic] static DateTime? scanDay;
    [ThreadStatic] static bool indexReady;
    [ThreadStatic] static Dictionary<IntPtr,float> scanStars;
    [ThreadStatic] static Dictionary<string,DataTournament> scanTournaments;
    static Action refreshLevels;
    static Func<DataPlayer,float> playerLevel;
    static FieldInfo clubs, clubScores, playerScores;

    internal static void Attach(EmSkinUi ui,Harmony harmony)
    {
        HarmonyMethod Hook(string name)=>new(typeof(MarketPerformance),name);
        var negotiations=ui.Type("Negotiations");
        refreshLevels=AccessTools.Method(negotiations,"Levels").CreateDelegate<Action>();
        playerLevel=AccessTools.Method(negotiations,"PlayerLevel").CreateDelegate<Func<DataPlayer,float>>();
        clubs=AccessTools.Field(negotiations,"_five");
        clubScores=AccessTools.Field(negotiations,"_byPlace");
        playerScores=AccessTools.Field(negotiations,"_players");
        harmony.Patch(AccessTools.Method(negotiations,"ExpectedPlace"),prefix:Hook(nameof(ClubRank)));
        harmony.Patch(AccessTools.Method(negotiations,"PlayerRank"),prefix:Hook(nameof(PlayerRank)));
        harmony.Patch(AccessTools.Method(ui.Type("HomeData"),"Today"),prefix:Hook(nameof(ReadDay)),postfix:Hook(nameof(KeepDay)));
        harmony.Patch(AccessTools.Method(ui.Type("HomeData"),"OfYear"),postfix:Hook(nameof(KeepPreviousYear)));
        harmony.Patch(AccessTools.Method(ui.Type("HomeData"),"ChunkYear"),prefix:Hook(nameof(Year)),postfix:Hook(nameof(Indexed)));
        harmony.Patch(AccessTools.Method(ui.Type("PlayerStatsData"),"EnsureLoaded"),prefix:Hook(nameof(NeedsLoad)));
        harmony.Patch(AccessTools.Method(ui.Type("TourData"),"IdsNewestFirst"),postfix:Hook(nameof(PlayableHistory)));
        // Do not detour a closed IL2CPP generic Get<T>. The runtime shares its
        // native implementation with other reference-type stores (including
        // DataMatch); the trampoline can use the tournament generic context
        // for match reads, returning null and starving both VRS and brackets.
        // Keep caching at managed callers rather than this shared boundary.
        harmony.Patch(AccessTools.Method(ui.Type("RoleStars"),"Of",new[]{typeof(DataPlayer)}),prefix:Hook(nameof(ReadStars)),postfix:Hook(nameof(KeepStars)));
        // Keep EnsureMap original: Harmony's copied body binds private Read[]
        // storage to the previous reloadable core generation. On the second
        // career load its List<Read>.Add throws ArrayTypeMismatchException for
        // every player; stand-in selection repeats the entire world scan.
        // The native method retains its own weekly cache without this scope.
        harmony.Patch(AccessTools.Method(ui.Type("Ladder"),"Pool"),
            prefix:Hook(nameof(Begin)),finalizer:Hook(nameof(End)));
    }
    static void KeepPreviousYear(int __0, List<DataTournament> __result, Dictionary<int,List<DataTournament>> ____years)
    {
        if (__0 == GlobalValues.CurrentDate.Year - 1 && __result?.Count > 0) ____years[__0] = __result;
    }    static void Begin()=>scanDepth++;
    static void PlayableHistory(List<string> __result){
        if(scanDepth==0 || __result==null)return;
        // IdsNewestFirst returns a new list. Imported award records contain no match statistics.
        __result.RemoveAll(id=>HistoryRules.IsHistorical(id) || id?.StartsWith("better-role:",StringComparison.Ordinal)==true);
    }
    static void End(){
        if(--scanDepth==0){scanDay=null;indexReady=false;scanStars?.Clear();scanTournaments?.Clear();}
    }
    static bool ReadTournamentPrefix(string __0, ref DataTournament __result){
        if(scanDepth==0 || __0==null)return true;
        var cache=scanTournaments??=new Dictionary<string,DataTournament>(StringComparer.Ordinal);
        if(!cache.TryGetValue(__0,out var tournament))return true;
        __result=tournament;
        return false;
    }
    static void KeepTournamentRead(string __0, DataTournament __result){
        if(scanDepth==0 || __0==null)return;
        (scanTournaments??=new Dictionary<string,DataTournament>(StringComparer.Ordinal))[__0]=__result;
    }
    // Only reuse inside the synchronous read-only pool build. No value survives a scan.
    static bool ReadStars(DataPlayer __0,ref float __result)=>scanDepth==0 || __0==null ||
        scanStars==null || !scanStars.TryGetValue(__0.Pointer,out __result);
    static void KeepStars(DataPlayer __0,float __result){
        if(scanDepth>0 && __0!=null)(scanStars??=new Dictionary<IntPtr,float>())[__0.Pointer]=__result;
    }
    static bool ReadDay(ref DateTime __result){
        if(scanDepth==0 || !scanDay.HasValue)return true;
        __result=scanDay.Value;return false;
    }
    static void KeepDay(DateTime __result){if(scanDepth>0)scanDay=__result;}
    static bool NeedsLoad(bool ____cacheTried,System.Threading.Tasks.Task ____loading)=>!____cacheTried || ____loading!=null;
    static bool Year(string __0,Dictionary<string,int> ____yearOf,ref int __result){
        if(scanDepth==0 || !indexReady)return true;
        __result=__0!=null && ____yearOf.TryGetValue(__0,out var year)?year:0;
        return false;
    }
    static void Indexed(string __0){if(scanDepth>0 && !string.IsNullOrEmpty(__0))indexReady=true;}
    // EMSkin publishes descending arrays. A tie receives the first position in the group.
    internal static int Rank(float[] sorted,float value){
        if(sorted==null || sorted.Length==0)return 999;
        int lo=0,hi=sorted.Length;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(sorted[mid]>value)lo=mid+1;else hi=mid;
        }
        return lo+1;
    }
    static bool ClubRank(DataTeam __0,object ____lv,ref double __result){
        if(__0==null){__result=999;return false;}
        if(____lv==null)return true;
        refreshLevels();
        lock(____lv){
            var scores=(float[])clubScores.GetValue(null);
            var ratings=(Dictionary<string,float>)clubs.GetValue(null);
            if(scores==null || scores.Length==0 || ratings==null)return true;
            __result=ratings.TryGetValue(__0.Id,out var value)?Rank(scores,value):scores.Length;
        }
        return false;
    }
    static bool PlayerRank(DataPlayer __0,object ____lv,ref double __result){
        if(__0==null){__result=999;return false;}
        if(____lv==null)return true;
        refreshLevels();
        float value=playerLevel(__0);
        lock(____lv){
            var scores=playerScores.GetValue(null) as float[];
            if(scores==null || scores.Length==0)return true;
            __result=Rank(scores,value);
        }
        return false;
    }
}


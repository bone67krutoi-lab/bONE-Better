using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace IamgriBetter.History;

internal static class AiTransferSchedule
{
    private static bool requestedBatch;
    private static ConfigEntry<int> clubsPerDay;
    private static ConfigEntry<bool> batchMarketCadence;
    private static ConfigEntry<bool> singleDayMarketCadence;

    internal static void Initialize(ConfigFile config)
    {
        clubsPerDay=config.Bind("Performance","NonPriorityTransferClubsPerDay",12,
            new ConfigDescription("Rotate non-priority AI clubs through transfer and squad optimization scans in solo careers. Priority clubs and your club and academy remain eligible every day. 0 uses the original full scan.",new AcceptableValueRange<int>(0,532)));
        batchMarketCadence=config.Bind("Performance","AlternateAiTransferSearchDuringBatch",true,
            "Run AI searches for new deals and listed players on separate days of each week during multi-day advancement in solo careers. Pending deals keep their normal schedule.");
        singleDayMarketCadence=config.Bind("Performance","WeeklyAiMarketOnSingleDay",true,
            "Use the same staggered weekly searches when advancing a single day in a solo career. Existing offers, scheduled transfers and contract expiries still run daily.");
    }

    internal static void Attach(Harmony harmony)
    {

        harmony.Patch(AccessTools.Method(typeof(CalendarController),"ClickContinue"),
            prefix:new HarmonyMethod(typeof(AiTransferSchedule),nameof(BeginAdvance)));
        var patch=new HarmonyMethod(typeof(AiTransferSchedule),nameof(LimitOtherClubs)){priority=Priority.Last};
        if(!IL2CPPChainloader.Instance.Plugins.ContainsKey("local.em2026.perfboost"))
        foreach(string name in new[]{"BuildAITransfersBuckets","BuildAIOptimisationBuckets"})
            harmony.Patch(AccessTools.Method(typeof(AiAcquisitionPasses),name),postfix:patch);
        harmony.Patch(AccessTools.Method(typeof(AiAcquisitionPasses),"AITransfers"),
            prefix:new HarmonyMethod(typeof(AiTransferSchedule),nameof(AllowNewTransferSearch)));
        harmony.Patch(AccessTools.Method(typeof(AiListingPasses),"AIListedPlayerInterestPass"),
            prefix:new HarmonyMethod(typeof(AiTransferSchedule),nameof(AllowListedPlayerSearch)));
    }

    private static void BeginAdvance(bool __0) => requestedBatch = __0;
    private static bool AllowNewTransferSearch() => MarketDay(DayOfWeek.Tuesday);
    private static bool AllowListedPlayerSearch() => MarketDay(DayOfWeek.Thursday);

    private static bool MarketDay(DayOfWeek scheduled)
    {
        bool enabled=requestedBatch ? batchMarketCadence.Value : singleDayMarketCadence.Value;
        if(!enabled || GlobalValues.IsDefaultDB)return true;
        return new DateTime(GlobalValues.CurrentDate.Ticks).DayOfWeek==scheduled;
    }

    private static void LimitOtherClubs()
    {
        int dailyBudget=clubsPerDay.Value;
        if(dailyBudget==0 || GlobalValues.IsDefaultDB)return;
        int budget=BatchDayPace.Running?Math.Min(4,dailyBudget):dailyBudget;
        var other=AiAcquisitionPasses._scratchOtherTeams;
        if(other==null || other.Count<=budget)return;

        try{
            var user=GlobalValues.DataTeam;
            if(user==null || string.IsNullOrEmpty(SlotController.CurrentSlot))return;
            var priority=AiAcquisitionPasses._scratchPriorityTeams;
            var protectedClubs=new HashSet<IntPtr>{user.Pointer};
            var academy=user.GetAcademyTeam();
            if(academy!=null)protectedClubs.Add(academy.Pointer);
            for(int i=0,count=priority?.Count??0;i<count;i++){
                var club=priority[i];
                if(club!=null)protectedClubs.Add(club.Pointer);
            }

            long day=GlobalValues.CurrentDate.Ticks/TimeSpan.TicksPerDay;
            Rotate(other,budget,day,protectedClubs);
        }catch(Exception e){
            BetterPlugin.Instance.Log.LogWarning("[Better/AI] Transfer rotation skipped: "+e.GetBaseException().Message);
        }
    }

    private static void Rotate(Il2CppSystem.Collections.Generic.List<DataTeam> teams,int budget,long day,HashSet<IntPtr> protectedClubs)
    {
        if(budget<=0 || teams==null || teams.Count<=budget)return;
        var candidates=new List<(string Id,int Position)>(teams.Count);
        for(int i=0,count=teams.Count;i<count;i++){
            var club=teams[i];
            if(club==null || protectedClubs.Contains(club.Pointer))continue;
            string id=club.Id;
            if(!string.IsNullOrEmpty(id))candidates.Add((id,i));
        }
        if(candidates.Count<=budget)return;
        candidates.Sort(static (first,second)=>{
            int order=StringComparer.Ordinal.Compare(first.Id,second.Id);
            return order==0?first.Position.CompareTo(second.Position):order;
        });
        int start=RotationStart(day,budget,candidates.Count);
        var deferred=new bool[teams.Count];
        for(int offset=budget;offset<candidates.Count;offset++)
            deferred[candidates[(start+offset)%candidates.Count].Position]=true;
        int kept=0;
        for(int i=0;i<deferred.Length;i++){
            if(deferred[i])continue;
            if(kept!=i)teams[kept]=teams[i];
            kept++;
        }
        teams.RemoveRange(kept,deferred.Length-kept);
    }

    internal static int RotationStart(long day,int budget,int count)=>(int)(day*budget%count);
}



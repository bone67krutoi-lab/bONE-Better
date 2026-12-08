using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;
namespace IamgriBetter.History;
internal static class HistoricalDisplay
{
    private static readonly Harmony patches=new("local.iamgri.better.historical-display");
    private static EmSkinUi ui;
    private static System.Reflection.MethodInfo endOfMethod;
    private static string cupStamp="",renderedStamp;
    private static object renderedCups;
    internal static void Attach(EmSkinUi bridge)
    {
        patches.UnpatchSelf(); ui=bridge; cupStamp="";renderedCups=null;renderedStamp=null;
        endOfMethod=AccessTools.Method(ui.Type("PlayerStatsData"),"EndOf");
        MvpCups.Attach(bridge,patches);
        PlayerTeamHistory.Attach(bridge,patches);
        patches.Patch(AccessTools.Method(ui.Type("ClubPage"),"Honours",new[]{typeof(string)}),prefix:new HarmonyMethod(typeof(HistoricalDisplay),nameof(BeforeClub)));
        var honoursOf=AccessTools.Method(ui.Type("ClubPage"),"HonoursOf");
        var read=AccessTools.Method(typeof(HistoricalDisplay),nameof(ReadHonours)).MakeGenericMethod(honoursOf.ReturnType.GetGenericArguments()[0]);
        patches.Patch(honoursOf,prefix:new HarmonyMethod(read));
        patches.Patch(AccessTools.Method(ui.Type("PlayerStats"),"Load"),prefix:new HarmonyMethod(typeof(HistoricalDisplay),nameof(BeforePlayer)),postfix:new HarmonyMethod(typeof(HistoricalDisplay),nameof(Filled)));
        patches.Patch(AccessTools.Method(ui.Type("TrophiesTab"),"FillRow"),postfix:new HarmonyMethod(typeof(HistoricalDisplay),nameof(FilledRow)));
        patches.Patch(AccessTools.Method(ui.Type("PlayerMain"),"HeavyRefresh"),prefix:new HarmonyMethod(typeof(HistoricalDisplay),nameof(BeforeFillCups)),postfix:new HarmonyMethod(typeof(HistoricalDisplay),nameof(FilledCups)));
    }
    private static void BeforeClub(string __0) { try { ProfileEnhancements.ImportTeam(DataBase<DataTeams,DataTeam>.Get(__0)); } catch(Exception e) { Warn(e); } }
    internal static void TeamChanged(string id)
    {
        if(ui==null || ui.Static("ClubPage","_teamId") as string!=id) return;
        // Native ClubPage caches both the strip and the expanded honours list for a day.
        ui.Type("ClubPage").GetField("_filledDay",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)?.SetValue(null,DateTime.MinValue);
    }
    internal static void PlayerChanged(string id)
    {
        if(ui==null || ui.Static("PlayerMain","_cupFor") as string!=id) return;
        ui.Type("PlayerMain").GetField("_cupFor",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)?.SetValue(null,null);
    }
    private static void BeforePlayer(DataPlayer __0) { try { ProfileEnhancements.Import(__0); } catch(Exception e) { Warn(e); } }
    private static DateTime HonourDate(object honour)
    {
        string id=EmSkinUi.Field(honour,"Id") as string;
        string name=EmSkinUi.Field(honour,"Name") as string;
        int year=EmSkinUi.Field<int>(honour,"Year");
        var history=ProfileEnhancements.FindDisplayEvent(id,name,year);
        if(history!=null) return history.Date;
        try {
            var args=new object[]{id,DateTime.MinValue};
            if(endOfMethod?.Invoke(null,args) is true && args[1] is DateTime date && date.Year>1900) return date;
            var tournament=string.IsNullOrEmpty(id)?null:ChunkedStorage<DataTournaments,DataTournament>.Get(id);
            if(tournament!=null && tournament.DateEnd.Year>1900) return new DateTime(tournament.DateEnd.Ticks);
        } catch { }
        return new DateTime(Math.Clamp(year,1,9999),1,1);
    }
    private static void SortedHonours(EntityStats __0,object __result)
    {
        try {
            if(__result is not IList list) return;
            // Read the current IL2CPP wrappers as a fallback to the skin's raw offsets.
            // Never discard native entries (including wins earned in the career).
            if(__0?._careerHonours!=null) foreach(var h in __0._careerHonours)
            {
                if(h==null || h.Place<=0 || (h.TournamentName??"").Contains(" Closed Qualifier",StringComparison.Ordinal)) continue;

                var entry=Activator.CreateInstance(list.GetType().GetGenericArguments()[0],true);
                EmSkinUi.Set(entry,"Id",h.TournamentId??""); EmSkinUi.Set(entry,"Name",string.IsNullOrEmpty(h.TournamentName)?"?":h.TournamentName);
                EmSkinUi.Set(entry,"Year",h.Year); EmSkinUi.Set(entry,"Place",h.Place); EmSkinUi.Set(entry,"Tier",(int)h.Tier);
                list.Add(entry);
            }
            var sorted=Chronology.NewestFirst(list.Cast<object>(),HonourDate);
            list.Clear(); foreach(var item in sorted) list.Add(item);
        } catch(Exception e) { Warn(e); }
    }
    private static bool ReadHonours<T>(EntityStats __0,ref System.Collections.Generic.List<T> __result)
    {
        // The reloaded skin has its own Honour type. Construct the list for that generation.
        var list=new System.Collections.Generic.List<T>();
        SortedHonours(__0,list);
        __result=list;
        return false;
    }
    private static void Warn(Exception e) => BetterPlugin.Instance.Log.LogWarning("[Better/History display] "+e.Message);
    private static object Entry(CareerHonour h)
    {
        var entry=Activator.CreateInstance(ui.Type("TourData+Entry"),true);
        EmSkinUi.Set(entry,"Id",h.TournamentId); EmSkinUi.Set(entry,"Done",true); EmSkinUi.Set(entry,"Tier",(int)h.Tier);
        var date=ProfileEnhancements.FindEvent(h)?.Date??new DateTime(h.Year,12,31);
        EmSkinUi.Set(entry,"End",date); EmSkinUi.Set(entry,"HasEnd",true);
        EmSkinUi.Set(entry,"_tRead",true); EmSkinUi.Set(entry,"_sRead",true);
        EmSkinUi.Set(entry,"_t",new DataTournament{Id=h.TournamentId??"",Name=string.IsNullOrEmpty(h.TournamentName)?"?":h.TournamentName,Tier=h.Tier,DateEnd=new Il2CppSystem.DateTime(date.Ticks)});
        return entry;
    }
    internal static object TeamTrophy(HistoricalMajor history)
    {
        var id=HistoryRules.Id(history);
        var entry=Activator.CreateInstance(ui.Type("TourData+Entry"),true);
        EmSkinUi.Set(entry,"Id",id);
        EmSkinUi.Set(entry,"Done",true);
        EmSkinUi.Set(entry,"Tier",history.Tier);
        EmSkinUi.Set(entry,"End",history.Date);
        EmSkinUi.Set(entry,"HasEnd",true);
        EmSkinUi.Set(entry,"_tRead",true);
        EmSkinUi.Set(entry,"_sRead",true);
        EmSkinUi.Set(entry,"_t",new DataTournament{
            Id=id, Name=history.Name, LogoKey=history.Logo,
            Tier=(TournamentType)history.Tier, DateEnd=new Il2CppSystem.DateTime(history.Date.Ticks)
        });
        return entry;
    }
    private static HashSet<string> CollectIds(IList list)
    {
        var ids=new HashSet<string>(list.Count,StringComparer.Ordinal);
        for(int i=0;i<list.Count;i++)
            if(EmSkinUi.Field(list[i],"TourId") is string tid) ids.Add(tid);
        return ids;
    }
    private static bool Add(IList list,CareerHonour h,HashSet<string> existingIds=null)
    {
        string tid=h.TournamentId??"";
        if(existingIds!=null) { if(!existingIds.Add(tid)) return false; }
        else if(list.Cast<object>().Any(x=>(string)EmSkinUi.Field(x,"TourId")==h.TournamentId)) return false;
        var item=Activator.CreateInstance(ui.Type("TrophiesTab+Item"),true);
        EmSkinUi.Set(item,"Entry",Entry(h)); EmSkinUi.Set(item,"TourId",tid); EmSkinUi.Set(item,"Name",string.IsNullOrEmpty(h.TournamentName)?"?":h.TournamentName);
        EmSkinUi.Set(item,"Year",h.Year); EmSkinUi.Set(item,"Tier",(int)h.Tier); EmSkinUi.Set(item,"Place",h.Place);
        var history=ProfileEnhancements.FindEvent(h);
        string team=h.Place==1?history?.Team??"":"";
        string label=team switch { "natusvincere"=>"Natus Vincere", "virtuspro"=>"Virtus.pro", "ninjasinpyjamas"=>"Ninjas in Pyjamas", "faze"=>"FaZe", "g2"=>"G2", "mouz"=>"MOUZ", "sk"=>"SK", "ldlc"=>"LDLC", "envy"=>"EnVyUs", "cloud9"=>"Cloud9", "ence"=>"ENCE", "avangar"=>"AVANGAR", _=>string.IsNullOrEmpty(team)?"":char.ToUpperInvariant(team[0])+team.Substring(1) };
        EmSkinUi.Set(item,"TeamId",""); EmSkinUi.Set(item,"Team",label); list.Add(item);
        return true;
    }
    private static void Filled(DataPlayer __0)
    {
        if(__0==null)return;
        try
        {
            var stats=DataBase<PlayerStatsDatabase,EntityStats>.Get(__0.Id); if(stats?._careerHonours==null) return;
            var trophies=(IList)ui.Static("TrophiesTab","_trophies"); var mvps=(IList)ui.Static("TrophiesTab","_mvps");
            if(trophies==null || mvps==null)return;
            HashSet<string> trophyIds=null, mvpIds=null;
            bool addedTrophy=false, addedMvp=false;
            for(int i=0;i<stats._careerHonours.Count;i++)
            {
                var h=stats._careerHonours[i];
                if(h==null || !HistoryRules.IsHistorical(h.TournamentId)) continue;
                if(h.Place==1 && Add(trophies,h,trophyIds??=CollectIds(trophies))) addedTrophy=true;
                if(h.IsMvp && Add(mvps,h,mvpIds??=CollectIds(mvps))) addedMvp=true;
            }
            if(!addedTrophy && !addedMvp) return;
            if(addedTrophy) Sort(trophies);
            if(addedMvp) Sort(mvps);
            ui.Call("TrophiesTab","Show");
        }
        catch(Exception e) { Warn(e); }
    }
    private static void Sort(IList list)
    {
        var sorted=Chronology.NewestFirst(list.Cast<object>(),x=>{
            var history=ProfileEnhancements.FindDisplayEvent(EmSkinUi.Field(x,"TourId") as string,EmSkinUi.Field(x,"Name") as string,EmSkinUi.Field<int>(x,"Year"));
            return history?.Date??(EmSkinUi.Field(x,"Entry") is object entry && EmSkinUi.Field(entry,"End") is DateTime date?date:new DateTime(Math.Clamp(EmSkinUi.Field<int>(x,"Year"),1,9999),1,1));
        });
        list.Clear(); foreach(var item in sorted) list.Add(item);
    }
    private static void FilledRow(object __0,object __1)
    {
        try
        {
            if(ui.Static("TrophiesTab","_mode") is int singaporeMode && singaporeMode==1 &&
                MvpCups.Singapore(EmSkinUi.Field(__1,"Name") as string)){
                var singaporeCup=EmSkinUi.Field<Image>(__0,"Cup");
                if(singaporeCup!=null){singaporeCup.sprite=MvpCups.Asset("singapore-mvp.png");singaporeCup.preserveAspect=true;singaporeCup.gameObject.SetActive(true);}
                return;
            }
            if(!HistoryRules.IsHistorical((string)EmSkinUi.Field(__1,"TourId"))) return;
            EmSkinUi.Field<GameObject>(__0,"StatsBtn")?.SetActive(false);
            if(ui.Static("TrophiesTab","_mode") is int mode && mode==1)
            {
                var medal=ui.Call("Trophies","MvpMedal") as Sprite;
                var cup=EmSkinUi.Field<Image>(__0,"Cup");
                if(cup!=null && medal!=null) { cup.sprite=medal; cup.preserveAspect=true; cup.gameObject.SetActive(true); ui.Call("Trophies","PlaceCentred",cup.gameObject.GetComponent<RectTransform>(),10f,3f,44f,46f); EmSkinUi.Field<Image>(__0,"TourLogo")?.gameObject.SetActive(false); }
            }
        }
        catch(Exception e) { Warn(e); }
    }
    private static void BeforeFillCups(out object __state)
    {
        var __0=ui.Call("PlayerMain","Player") as DataPlayer;
        __state=ui.Static("PlayerMain","_cups");
        if(__0==null) return;
        var stats=DataBase<PlayerStatsDatabase,EntityStats>.Get(__0.Id);
        string stamp=SlotController.CurrentSlot+"|"+__0.Id+"|"+stats?.Pointer+"|"+stats?._careerHonours?.Count+"|"+GlobalValues.CurrentDate.Ticks;
        if(stamp!=cupStamp)
        {
            cupStamp=stamp;
            ui.Type("PlayerMain").GetField("_cupFor",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)?.SetValue(null,null);
        }
    }
    private static void FilledCups(object __state)
    {
        try
        {
            var __0=ui.Call("PlayerMain","Player") as DataPlayer;if(__0==null)return;
            var cups=ui.Static("PlayerMain","_cups") as IList; if(cups==null) return;
            if(ReferenceEquals(renderedCups,cups) && renderedStamp==cupStamp)return;
            int knownMvpCount=cups.Cast<object>().Where(c=>Convert.ToInt32(EmSkinUi.Field(c,"Kind"))==2).Select(c=>EmSkinUi.Field<int>(c,"Count")).DefaultIfEmpty(0).Max();
            bool annualAdded=HistoricalTop20.AppendCups(__0,cups) | RoleAwards.Cups(__0,cups);
            if(ReferenceEquals(__state,cups))
            {
                // Repair a strip already cached before attachment, without
                // aggregating its historical MVP count a second time.
                foreach(var medal in cups.Cast<object>().Where(c=>Convert.ToInt32(EmSkinUi.Field(c,"Kind"))==2).ToArray())cups.Remove(medal); MvpCups.Populate(__0,cups,knownMvpCount); SortCups(cups); RenderCups();
                renderedCups=cups;renderedStamp=cupStamp;
                return;
            }
            var honours=DataBase<PlayerStatsDatabase,EntityStats>.Get(__0.Id)?._careerHonours?.ToArray()??Array.Empty<CareerHonour>();
            bool changed=true;
            var medals=cups.Cast<object>().Where(c=>Convert.ToInt32(EmSkinUi.Field(c,"Kind"))==2).ToArray();
            foreach(var medal in medals)cups.Remove(medal);
            foreach(var cup in cups)
            {
                string id=EmSkinUi.Field(cup,"Id") as string;
                var history=ProfileEnhancements.FindDisplayEvent(id,EmSkinUi.Field(cup,"Label") as string,EmSkinUi.Field<int>(cup,"Year"));
                if(history==null && id!=null) foreach(var h in honours)
                    if(h!=null && h.TournamentId==id) { history=ProfileEnhancements.FindEvent(h); break; }
                if(history!=null && EmSkinUi.Field<DateTime>(cup,"When")!=history.Date) { EmSkinUi.Set(cup,"When",history.Date); changed=true; }
                // The native aggregated MVP item has no date. Use the latest known actual MVP.
                if(history==null && Convert.ToInt32(EmSkinUi.Field(cup,"Kind"))==2)
                {
                    DateTime latest=LatestNativeMvp(__0.Id,id);
                    if(latest!=DateTime.MinValue && EmSkinUi.Field<DateTime>(cup,"When")!=latest) { EmSkinUi.Set(cup,"When",latest); changed=true; }
                }
            }
            var sorted=Chronology.NewestFirst(cups.Cast<object>(),cup=>EmSkinUi.Field<DateTime>(cup,"When"));
            if(!cups.Cast<object>().SequenceEqual(sorted)) { cups.Clear(); foreach(var cup in sorted) cups.Add(cup); changed=true; }
            MvpCups.Populate(__0,cups,knownMvpCount);
            SortCups(cups);
            if(changed) RenderCups();
            renderedCups=cups;renderedStamp=cupStamp;
        }
        catch(Exception e) { Warn(e); }
    }
    private static void SortCups(IList cups)
    {
        var sorted=cups.Cast<object>().OrderByDescending(c=>Convert.ToInt32(EmSkinUi.Field(c,"Kind"))==2 && string.IsNullOrEmpty(EmSkinUi.Field(c,"Id") as string))
            .ThenByDescending(c=>EmSkinUi.Field<DateTime>(c,"When")).ToArray();
        cups.Clear(); foreach(var cup in sorted)cups.Add(cup);
    }
    private static void RenderCups()
    {
        ui.Type("PlayerMain").GetField("_cupFits",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).SetValue(null,-1);
        ui.Call("PlayerMain","PlaceCups");
    }
    private static DateTime LatestNativeMvp(string player,string eventId)
    {
        DateTime latest=DateTime.MinValue;
        if(ui.Call("PlayerStatsData","AllKept") is IEnumerable entries) foreach(var entry in entries)
            if(EmSkinUi.Field(entry,"MvpId") as string==player && (eventId==null || EmSkinUi.Field(entry,"Id") as string==eventId) && EmSkinUi.Field(entry,"End") is DateTime date && date>latest) latest=date;
        if(latest==DateTime.MinValue && eventId!=null) try {
            var tournament=ChunkedStorage<DataTournaments,DataTournament>.Get(eventId);
            if(tournament!=null && tournament.DateEnd.Year>1900) latest=new DateTime(tournament.DateEnd.Ticks);
        } catch { }
        return latest;
    }
}



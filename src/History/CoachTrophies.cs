using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace IamgriBetter.History;
internal static class CoachTrophies
{
    static EmSkinUi ui;
    static List<HistoricalMajor> events;
    static GameObject strip;
    static string stamp;
    static bool visible;
    static float extra;
    static readonly List<IntPtr> clicks=new();
    static ILookup<string,HistoricalMajor> byCoach;
    static void IndexHistory(){
        using var stream=typeof(CoachTrophies).Assembly.GetManifestResourceStream("IamgriBetter.coach_trophies.csv");
        using var reader=new System.IO.StreamReader(stream);
        var links=reader.ReadToEnd().Split('\n').Skip(1).Where(l=>!string.IsNullOrWhiteSpace(l)).Select(l=>l.Trim().Split(';')).ToDictionary(a=>a[0],a=>HistoryRules.Nick(a[1]));
        byCoach=events.Where(e=>links.ContainsKey(e.Id) && HistoryRules.PlayerEventAllowed(e.Name)).ToLookup(e=>links[e.Id]);
    }
    internal static void Attach(EmSkinUi bridge,Harmony patches,List<HistoricalMajor> history){
        ui=bridge;events=history;stamp=null;
        patches.Patch(AccessTools.Method(ui.Type("StaffPage"),"FillMain"),postfix:new HarmonyMethod(typeof(CoachTrophies),nameof(Show)));
        patches.Patch(AccessTools.Method(ui.Type("StaffPage"),"LayoutMain"),postfix:new HarmonyMethod(typeof(CoachTrophies),nameof(Layout)));
        patches.Patch(AccessTools.Method(typeof(DataTournament),"Finish"),postfix:new HarmonyMethod(typeof(CoachTrophies),nameof(Finished)));
    }
    static void Finished(DataTournament __instance){
        var t=__instance;
        if(t==null || t.State!=TournamentState.Finished || ((int)t.Tier!=0 && (int)t.Tier!=2) || t.FinalList==null || t.FinalList.Count==0)return;
        if(HistoryRules.Normalize(t.Name).Contains("qual") || HistoryRules.IsRmr(t.Name))return;
        var winner=t.FinalList.ToArray().FirstOrDefault(r=>r!=null && r.Place==1);if(winner==null)return;
        var team=DataBase<DataTeams,DataTeam>.Get(winner.TeamId);if(team?.FullStaff==null)return;
        foreach(string id in team.FullStaff){
            var coach=DataBase<DataStaffs,DataStaff>.Get(id);
            if(coach==null || coach.Role!=StaffRole.Coach || coach.TeamId!=team.Id)continue;
            var stats=Stats(coach);
            if(stats._careerHonours!=null && stats._careerHonours.ToArray().Any(h=>h!=null && h.TournamentId==t.Id))continue;
            stats.RecordCareerHonour(t,1,false);stamp=null;
        }
    }
    static EntityStats Stats(DataStaff coach){
        string key="better-coach:"+coach.Id;
        var stats=DataBase<PlayerStatsDatabase,EntityStats>.Get(key);
        if(stats==null){stats=new EntityStats(key);DataBase<PlayerStatsDatabase,EntityStats>.Add(stats);}
        return stats;
    }
    // Reconstruct only periods for which the save has a signed contract or a dated departure.
    static void RestoreCareerWins(DataStaff coach,EntityStats stats){
        var contract=coach.Contract;
        if(contract==null)return;
        long start=GlobalValues.StartGameDate.Ticks/TimeSpan.TicksPerDay;
        long today=GlobalValues.CurrentDate.Ticks/TimeSpan.TicksPerDay;
        var changes=new SortedDictionary<long,string>();
        if(contract.Departures!=null)foreach(var leave in contract.Departures){
            if(leave==null || leave.TransferDate.Ticks<=0)continue;
            changes[leave.TransferDate.Ticks/TimeSpan.TicksPerDay]="";
        }
        if(contract.History!=null)foreach(var deal in contract.History){
            if(deal==null || deal.TransferDate.Ticks<=0)continue;
            var destination=MemberContract.ResolveDestinationTeamId(deal);
            if(!string.IsNullOrEmpty(destination))changes[deal.TransferDate.Ticks/TimeSpan.TicksPerDay]=destination;
        }
        if(contract.IsContract && !string.IsNullOrEmpty(coach.TeamId) && contract.StartDate.Ticks>0)
            changes[contract.StartDate.Ticks/TimeSpan.TicksPerDay]=coach.TeamId;
        var spans=changes.Where(x=>x.Key<=today).ToArray();
        var known=(stats._careerHonours?.ToArray()??Array.Empty<CareerHonour>()).Where(h=>h!=null).Select(h=>h.TournamentId).ToHashSet();
        foreach(var group in spans.Where(x=>!string.IsNullOrEmpty(x.Value)).Select(x=>x.Value).Distinct()){
            var teamStats=DataBase<TeamStatsDatabase,EntityStats>.Get(group);
            if(teamStats==null)continue;
            var podium=teamStats._careerHonours?.ToArray()??Array.Empty<CareerHonour>();
            var candidates=podium.Where(h=>h!=null && h.Place==1 && ((int)h.Tier==0 || (int)h.Tier==2)).Select(h=>h.TournamentId);
            var recorded=podium.Where(h=>h!=null).Select(h=>h.TournamentId).ToHashSet();
            var other=teamStats._tournamentHistory?.ToArray()??Array.Empty<string>();
            var ids=candidates.Concat(other.Where(x=>!recorded.Contains(x))).Where(id=>!string.IsNullOrEmpty(id) && !known.Contains(id) && !HistoryRules.IsHistorical(id));
            IamgriUpdateFeatures.FastTournamentArchive.VisitSavedEvents(ids,t=>{
                if(t==null || t.State!=TournamentState.Finished || ((int)t.Tier!=0 && (int)t.Tier!=2) ||
                   !HistoryRules.PlayerEventAllowed(t.Name) || HistoryRules.Normalize(t.Name).Contains("qual") || HistoryRules.Normalize(t.Name).Contains("квал"))return;
                long final=t.DateEnd.Ticks/TimeSpan.TicksPerDay;
                if(final<start || final>today || spans.LastOrDefault(x=>x.Key<=final).Value!=group)return;
                if(t.FinalList?.ToArray().Any(r=>r!=null && r.Place==1 && r.TeamId==group)!=true)return;
                stats.RecordCareerHonour(t,1,false);known.Add(t.Id);
            });
        }
    }
    static void Show(DataStaff __0){
        var header=ui.Static("StaffPage","_header") as GameObject;
        if(header==null || __0==null)return;
        if(__0.Role!=StaffRole.Coach){visible=false;if(strip!=null)strip.SetActive(false);Layout();return;}
        var stats=Stats(__0);
        string key=SlotController.CurrentSlot+"|"+__0.Id+"|"+stats.Pointer+"|"+stats._careerHonours?.Count+"|"+GlobalValues.StartGameDate.Ticks;
        if(strip!=null && stamp==key){visible=extra>0;Layout();return;}
        try{RestoreCareerWins(__0,stats);}catch(Exception e){BetterPlugin.Instance.Log.LogWarning("[Better/Coach] "+e.Message);}
        var start=new DateTime(GlobalValues.StartGameDate.Ticks);
        if(byCoach==null)IndexHistory();
        var history=byCoach[HistoryRules.Nick(__0.Nick)].Where(e=>e.Date<start.Date).ToArray();
        var allowed=history.Select(HistoryRules.Id).ToHashSet();
        var existing=stats._careerHonours;
        if(existing!=null)for(int j=existing.Count-1;j>=0;j--){
            var id=existing[j]?.TournamentId;
            if(HistoryRules.IsHistorical(id) && !allowed.Contains(id))existing.RemoveAt(j);
        }
        var index=new HonourIndex(stats);
        foreach(var e in history){
            if(index.Find(e)!=null)continue;
            stats.RecordCareerHonour(new DataTournament{Id=HistoryRules.Id(e),Name=e.Name,LogoKey=e.Logo,Tier=(TournamentType)e.Tier,DateEnd=new Il2CppSystem.DateTime(e.Date.Ticks)},1,false);
            index.Sync();
        }
        ui.Forget(clicks);
        if(strip!=null){strip.SetActive(false);UnityEngine.Object.Destroy(strip);}
        strip=ui.New("CoachTrophies",header.transform);

        var honours=stats._careerHonours?.ToArray().Where(h=>h!=null).ToArray()??Array.Empty<CareerHonour>();
        visible=honours.Length>0;extra=visible?(honours.Length>15?94:84):0;
        Layout();
        var rule=ui.New("Divider",strip.transform);ui.Call("UiKit","AddImage",rule,null,ui.Colour("Line"));ui.Place(rule,20,0,720,1);
        var tip=ui.Text(strip,"Tip","",12,false,ui.Colour("SoftText"),TextAlignmentOptions.MidlineRight);
        ui.Place(tip,220,6,518,24);
        ui.Place(ui.Text(strip,"Heading",ModLocale.Pick("ТРОФЕИ ★ ","TROPHIES ★ ")+honours.Length,11,true,ui.Colour("SoftText")),20,10,440,20);
        var viewport=ui.New("View",strip.transform);
        ui.Place(viewport,20,32,720,50);
        ui.Call("UiKit","AddImage",viewport,null,0u);
        viewport.AddComponent<RectMask2D>();
        var content=ui.New("Content",viewport.transform);
        ui.Place(content,0,0,Math.Max(720,honours.Length*48),50);
        if(honours.Length>15){
            var bar=ui.New("Bar",strip.transform);ui.Place(bar,20,84,720,5);
            var handle=ui.New("Handle",bar.transform);ui.Inset(handle,0,0,0,0);
            var graphic=ui.Dress(handle,ui.Colour("SoftText"),0u,2.5f);
            var scrollbar=bar.AddComponent<Scrollbar>();scrollbar.handleRect=handle.GetComponent<RectTransform>();
            scrollbar.targetGraphic=graphic;scrollbar.direction=Scrollbar.Direction.LeftToRight;
            var scroll=viewport.AddComponent<ScrollRect>();scroll.horizontal=true;scroll.vertical=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=30;
            scroll.viewport=viewport.GetComponent<RectTransform>();scroll.content=content.GetComponent<RectTransform>();
            scroll.horizontalScrollbar=scrollbar;
        }
        int i=0;
        foreach(var h in honours.Reverse().OrderByDescending(h=>ProfileEnhancements.FindEvent(h)?.Date??new DateTime(Math.Clamp(h.Year,1,9999),1,1))){
            var tile=ui.New("Trophy"+i,content.transform);ui.Place(tile,i*48,2,40,40);
            var image=tile.AddComponent<Image>();image.preserveAspect=true;image.raycastTarget=true;
            image.sprite=ui.Call("Trophies","For",h.TournamentId,h.TournamentName,(int)h.Tier) as Sprite;
            ui.Call("Trophies","CornerMark",tile.transform,40f,"C");
            string caption=h.TournamentName+" · "+h.Year+" · Coach";
            var button=tile.AddComponent<Button>();
            ui.Call("UiClicks","OnHover",button,(Action<bool>)(on=>tip.text=on?caption:""));
            clicks.Add(button.Pointer);
            i++;
        }
        stamp=SlotController.CurrentSlot+"|"+__0.Id+"|"+stats.Pointer+"|"+stats._careerHonours?.Count+"|"+GlobalValues.StartGameDate.Ticks;
        Layout();
    }
    static void Layout(){
        var main=ui.Static("StaffPage","_main") as GameObject;
        var attr=ui.Static("StaffPage","_attr") as GameObject;
        if(main==null || attr==null)return;
        float width=main.GetComponent<RectTransform>().rect.width;
        if(width<1)return;
        if(strip!=null){
            strip.SetActive(visible);
            if(visible)ui.Place(strip,0,266,760,extra);
        }
        var header=ui.Static("StaffPage","_header") as GameObject;
        if(header!=null)ui.Place(header,0,58,760,270+(visible?extra:0));
        ui.Place(attr,0,348+(visible?extra:0),width,626);
    }
}

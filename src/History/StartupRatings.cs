using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class RatingStartRules
{
    internal static bool Applies(DateTime start) => start.Date==RealisticCareer.Start;
    internal static double Blend(DateTime week,DateTime start) => Math.Clamp((week-start.Date).TotalDays/183.0,0.0,1.0);
}
internal static class StartupRatings
{
    private const string Marker="better-start-rating|20261117|v1";
    private static EmSkinUi ui;
    private static string preparedSlot,readySlot,repairedInvitesSlot,completedSlot;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        patches.Patch(AccessTools.Method(ui.Type("Vrs"),"Blend"),prefix:new HarmonyMethod(typeof(StartupRatings),nameof(Blend)));
        // Compute contains private generic roster/closure types from a reloadable
        // core. Copying its body into a Harmony trampoline can bind the previous
        // generation and fail with EntryPointNotFoundException. Keep it original;
        // prepare/observe only its public tick boundary on the UI thread.
        patches.Patch(AccessTools.Method(ui.Type("Vrs"),"Tick"),prefix:new HarmonyMethod(typeof(StartupRatings),nameof(BeforeTick)),postfix:new HarmonyMethod(typeof(StartupRatings),nameof(AfterTick)));
    }
    private static string Slot => !GlobalValues.IsDefaultDB && RatingStartRules.Applies(new DateTime(GlobalValues.StartGameDate.Ticks))?SlotController.CurrentSlot:null;
    private static void Set(string type,string field,object value) => AccessTools.Field(ui.Type(type),field).SetValue(null,value);
    private static bool Blend(DateTime __0,ref double __result)
    {
        if(!RatingStartRules.Applies(new DateTime(GlobalValues.StartGameDate.Ticks))) return true;
        __result=RatingStartRules.Blend(__0,new DateTime(GlobalValues.StartGameDate.Ticks)); return false;
    }
    private static string markerSlot;
    private static IntPtr markerOwner;
    private static bool scannedMarkers;
    private static bool Done(string slot)
    {
        var owner=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);
        if(owner==null)return false;
        if(markerSlot!=slot || markerOwner!=owner.Pointer){
            markerSlot=slot;markerOwner=owner.Pointer;
            preparedSlot=readySlot=repairedInvitesSlot=completedSlot=null;
            scannedMarkers=false;
        }
        if(completedSlot==slot)return true;
        if(scannedMarkers)return false;
        var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        if(teams==null || teams.Count==0)return false;
        scannedMarkers=true;
        foreach(var team in teams) if(team?.SentContractExpiryKeys?.Contains(Marker)==true) { completedSlot=slot; return true; }
        return false;
    }
    internal static void Tick()
    {
        string slot=Slot; if(ui==null || string.IsNullOrEmpty(slot) || Done(slot) || preparedSlot==slot) return;
        if(DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId)==null) return;
        // A save produced by 1.4.0 can already have this week's zero result on disk.
        // Force uses the native incremental reader and bypasses that stale weekly marker.
        preparedSlot=slot; readySlot=null; repairedInvitesSlot=null;
        Set("Vrs","_computed",false);
        Set("Invites","_day",-1L);
        ui.Call("Vrs","Force",(object)null);
        BetterPlugin.Instance.Log.LogInfo("[Better/Start rating] Recalculating the November-start career from its retained starting points.");
    }
    private static void BeforeCompute(object __4,object __5)
    {
        string slot=Slot;
        if(string.IsNullOrEmpty(slot) || __4!=null || __5!=null || Done(slot)) return;
        // Only the actual published calculation may update team ERS. What-if calculations
        // used by odds, diagnostics and rating comparisons must remain read-only.
        Set("Vrs","_forced",true);
    }
    // Force once per migration, not once per frame. An empty early-career
    // result is still a completed calculation and must not restart forever.
    private static void BeforeTick() => Tick();
    private static void AfterTick() => Computed(null,null);
    private static void Computed(object __4,object __5)
    {
        string slot=Slot;
        if(string.IsNullOrEmpty(slot) || Done(slot) || readySlot==slot || __4!=null || __5!=null || ui.Static("Vrs","_computed") is not true) return;
        // Before the first completed event _points may legitimately be empty.
        // Native VRS retains the database ERS in that case; _computed is the
        // completion signal, not the existence of a positive ranked roster.
        if(readySlot!=slot && !Done(slot)) Set("Invites","_day",-1L);
        preparedSlot=readySlot=slot;
    }
    internal static bool BeforeInvites(DateTime __0)
    {
        string slot=Slot; if(string.IsNullOrEmpty(slot) || Done(slot)) return true;
        if(readySlot!=slot)
        {
            Tick();
            // Day advancement can wait synchronously for invitations, while
            // native Vrs.Tick is suspended during Day.Running. Blocking here
            // creates a circular wait. Continue with retained native standings;
            // apply the optional invitation migration once idle VRS is ready.
            return true;
        }
        if(repairedInvitesSlot==slot) return true;
        try {
            ui.Call("Invites","Load",__0);
            if(ui.Call("Invites","Events") is not IList events) { Set("Invites","_day",-1L); return false; }
            var records=ui.Static("Invites","_recs") as IDictionary;
            PruneDuplicateMajor(events,records);
            foreach(var ev in events.Cast<object>().ToArray())
            {
                if(!InviteRules.Singapore(EmSkinUi.Field<bool>(ev,"Major"),EmSkinUi.Field(ev,"Name") as string,EmSkinUi.Field<DateTime>(ev,"End")) || EmSkinUi.Field<TournamentState>(ev,"State")!=TournamentState.Upcoming || __0>=EmSkinUi.Field<DateTime>(ev,"Start").AddDays(-4)) continue;
                string id=EmSkinUi.Field(ev,"Id") as string;
                if(records==null || !records.Contains(id)) continue;
                var rec=records[id]; if(EmSkinUi.Field<bool>(rec,"Closed")) continue;
                ui.Call("Invites","Unsend",ev,EmSkinUi.Field<DateTime>(rec,"Sent"));
                BetterPlugin.Instance.Log.LogInfo("[Better/Start rating] Reset stale Singapore invites for "+id+"; native VRS selection will run again.");
            }
            repairedInvitesSlot=slot;
            return true;
        } catch(Exception e) {
            Set("Invites","_day",-1L);
            BetterPlugin.Instance.Log.LogWarning("[Better/Start rating] Invite recovery: "+e.Message); return false;
        }
    }
    private static void PruneDuplicateMajor(IList events,IDictionary records)
    {
        // The game's shipped short-form event can survive alongside the calendar's
        // full 32-team event after a late start. Never remove a live or populated event.
        var canonical=events.Cast<object>().FirstOrDefault(e=>EmSkinUi.Field(e,"Name") as string=="PGL Singapore Major 2026" && EmSkinUi.Field<bool>(e,"Major"));
        if(canonical==null) return;
        string keep=EmSkinUi.Field(canonical,"Id") as string;
        foreach(var ev in events.Cast<object>().ToArray())
        {
            string id=EmSkinUi.Field(ev,"Id") as string;
            if(id==keep || EmSkinUi.Field(ev,"Name") as string!="PGL Major Singapore" || !EmSkinUi.Field<bool>(ev,"Major") || EmSkinUi.Field<DateTime>(ev,"End").Year!=2026 || EmSkinUi.Field<TournamentState>(ev,"State")!=TournamentState.Upcoming) continue;
            var tournament=EmSkinUi.Field<DataTournament>(ev,"T");
            if(tournament==null || (tournament.Participants?.Count??0)>0) continue;
            bool seeded=false;
            if(tournament.Stages!=null) foreach(var stage in tournament.Stages) if((stage?.Participants?.Count??0)>0) { seeded=true; break; }
            if(seeded) continue;
            if(records?.Contains(id)==true && EmSkinUi.Field<bool>(records[id],"Closed")) continue;
            if(records?.Contains(id)==true) ui.Call("Invites","Unsend",ev,EmSkinUi.Field<DateTime>(records[id],"Sent"));
            if(!ChunkedStorage<DataTournaments,DataTournament>.Remove(id)) continue;
            events.Remove(ev);
            DataTournaments.RefreshActiveTournamentsCache(true); ui.Call("HomeData","Reindex");
            Set("Invites","_evsFrame",-1);
            BetterPlugin.Instance.Log.LogInfo("[Better/Start rating] Removed empty duplicate Singapore Major "+id+"; retained "+keep+".");
        }
    }
    internal static void AfterInvites()
    {
        string slot=Slot; if(string.IsNullOrEmpty(slot) || Done(slot) || readySlot!=slot || repairedInvitesSlot!=slot) return;
        if(ui.Static("Invites","_recs") is not IDictionary records || records.Count==0) return;
        if(ui.Call("Invites","Events") is not IEnumerable events || !events.Cast<object>().Any(e=>InviteRules.Singapore(EmSkinUi.Field<bool>(e,"Major"),EmSkinUi.Field(e,"Name") as string,EmSkinUi.Field<DateTime>(e,"End")) && records.Contains(EmSkinUi.Field(e,"Id")))) return;
        var owner=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId); if(owner==null) return;
        var ledger=owner.SentContractExpiryKeys??(owner.SentContractExpiryKeys=new Il2CppSystem.Collections.Generic.List<string>());
        ledger.Add(Marker); completedSlot=slot;
        BetterPlugin.Instance.Log.LogInfo("[Better/Start rating] Starting points and invitations recovered; migration retained in the career.");
    }
}


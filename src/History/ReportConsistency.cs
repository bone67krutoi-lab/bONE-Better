using System;
using System.Collections;
using System.Text.RegularExpressions;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class ReportConsistency
{
    static EmSkinUi ui;
    static string repairedWorld;
    static readonly Regex TeamLink = new("<link=\"?team:([^\">]+)\"?>", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    internal static void Attach(EmSkinUi bridge, Harmony h)
    {
        ui = bridge;
        h.Patch(AccessTools.Method(ui.Type("MailAnalyst"), "Get"),
            prefix: new HarmonyMethod(typeof(ReportConsistency), nameof(Analyst)));
        // Mutate Calendar caches directly instead of Harmony-patching Calendar.Plan/Majors.
        // Dynamic Harmony wrappers on Calendar.Plan fail across EMSkinCore reload generations
        // with EntryPointNotFoundException in IEnumerable<Slot>.GetEnumerator().
        Sanitize2026Plan(resetFirst: true);
        var createSchedule = AccessTools.Method(typeof(TournamentEngine), nameof(TournamentEngine.CreateSchedule));
        if (createSchedule != null)
            h.Patch(createSchedule, prefix: new HarmonyMethod(typeof(ReportConsistency), nameof(BeforeCreateSchedule)) { priority = Priority.Low });
    }

    static void BeforeCreateSchedule()
    {
        if (ui == null) return;
        Sanitize2026Plan(resetFirst: false);
        if (ui.Static("Calendar", "_pending") is not IList pending) return;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            var entry = pending[i];
            if (entry == null) continue;
            string slot = EmSkinUi.Field<string>(entry, "Slot");
            DateTime final = EmSkinUi.Field<DateTime>(entry, "Final");
            if (final.Year != 2026 && slot != "major-summer") continue;
            if (slot == "iem-cologne" && final.Year == 2026) { pending.RemoveAt(i); continue; }
            if (slot == "major-summer" && final.Year == 2026) ApplyCologneMajor(entry);
        }
    }

    static void Sanitize2026Plan(bool resetFirst)
    {
        try
        {
            if (resetFirst)
            {
                if (ui.Static("Calendar", "_plans") is IDictionary plans) plans.Remove(2026);
                if (ui.Static("Calendar", "_majors") is IDictionary majors) majors.Remove(2026);
            }
            ui.Call("Calendar", "Load");
            if (ui.Call("Calendar", "Majors", 2026) is Array array && array.Length >= 1)
            {
                object host = array.GetValue(0);
                host.GetType().GetField("Item2")?.SetValue(host, "Cologne");
                host.GetType().GetField("Item3")?.SetValue(host, "Germany");
                array.SetValue(host, 0);
            }
            if (ui.Call("Calendar", "Plan", 2026) is IList plan)
            {
                for (int i = plan.Count - 1; i >= 0; i--)
                {
                    var entry = plan[i];
                    string slot = EmSkinUi.Field<string>(entry, "Slot");
                    if (slot == "iem-cologne") { plan.RemoveAt(i); continue; }
                    if (slot == "major-summer") ApplyCologneMajor(entry);
                }
            }
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Calendar] Sanitize 2026 plan skipped: " + ex.Message);
        }
    }

    static void ApplyCologneMajor(object entry)
    {
        AccessTools.Field(entry.GetType(), "Name")?.SetValue(entry, "IEM Cologne Major 2026");
        AccessTools.Field(entry.GetType(), "City")?.SetValue(entry, "Cologne");
        AccessTools.Field(entry.GetType(), "Country")?.SetValue(entry, "Germany");
    }

    internal static void Tick()
    {
        if (ui == null || MainWindows.Instance?._currentWindowName != "home" ||
            CalendarController.IsDayBeingComputed) return;
        string world = SlotController.CurrentSlot + "|" + GlobalValues.DataTeam?.Pointer;
        if (world == repairedWorld) return;
        if (ui.Call("HomeData", "OfYear", 2026) is not IEnumerable events) return;
        foreach (object entry in events)
        {
            if (entry is not DataTournament tournament || tournament.DateEnd.Year != 2026 ||
                tournament.DateEnd.Month != 6 || (int)tournament.Tier != 2) continue;
            tournament.Name = "IEM Cologne Major 2026";
            tournament.City = "Cologne";
            tournament.Country = "Germany";
        }
        repairedWorld = world;
    }
    static void Analyst(DataEmail __0, ref string __1, IDictionary ____cache)
    {
        if (__0 == null) return;
        var link = TeamLink.Match(__0.BodyBeforeContent ?? "");
        string opponent = link.Success ? link.Groups[1].Value :
            __0.Content?.TryCast<MapStatsReportContent>()?.Data?.OpponentTeamId;
        if (string.IsNullOrEmpty(opponent)) return;
        if (____cache.Contains(__0.Pointer) &&
            EmSkinUi.Field<string>(____cache[__0.Pointer], "TeamId") != opponent)
            ____cache.Remove(__0.Pointer);
        __1 = "<link=\"team:" + opponent + "\"></link>" + __1;
    }
}


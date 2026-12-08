using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class SeasonStatisticsRecovery
{
    static EmSkinUi ui;
    static object validatedInfo;
    static float holdBackgroundUntil;
    static bool bypassTickHold;
    internal static void Attach(EmSkinUi bridge, Harmony h)
    {
        ui = bridge;
        validatedInfo = null;
        holdBackgroundUntil = 0f;
        bypassTickHold = false;
        var statsData = ui.Type("PlayerStatsData");
        h.Patch(AccessTools.Method(statsData, "LoadDone"),
            prefix: new HarmonyMethod(typeof(SeasonStatisticsRecovery), nameof(WaitForSlotDate)),
            postfix: new HarmonyMethod(typeof(SeasonStatisticsRecovery), nameof(Loaded)));
        h.Patch(AccessTools.Method(statsData, "YearDone"),
            prefix: new HarmonyMethod(typeof(SeasonStatisticsRecovery), nameof(NonEmptyYear)));
        h.Patch(AccessTools.Method(statsData, "Tick"),
            prefix: new HarmonyMethod(typeof(SeasonStatisticsRecovery), nameof(AllowTick)));
        h.Patch(AccessTools.Method(statsData, "Background"),
            prefix: new HarmonyMethod(typeof(SeasonStatisticsRecovery), nameof(AllowBackgroundScan)));
        h.Patch(AccessTools.Method(statsData, "FlushNotes"),
            prefix: new HarmonyMethod(typeof(SeasonStatisticsRecovery), nameof(AllowBackgroundScan)));
        h.Patch(AccessTools.Method(ui.Type("SeasonReport"), "Tick"),
            prefix: new HarmonyMethod(typeof(SeasonStatisticsRecovery), nameof(ReadyForReport)));
    }

    static bool WaitForSlotDate(ref bool __result, bool ____cacheTried)
    {
        if (!____cacheTried && !string.IsNullOrEmpty(SlotController.CurrentSlot))
        {
            if (GlobalValues.DataTeam == null || GlobalValues.StartGameDate.Year < 1900)
            {
                __result = false;
                return false;
            }
            var meta = SlotController.GetSlotMeta(SlotController.CurrentSlot);
            if (meta != null && meta.StartGameDate.Year >= 1900 && meta.StartGameDate.Date.Ticks != GlobalValues.StartGameDate.Date.Ticks)
            {
                __result = false;
                return false;
            }
        }
        return true;
    }

    static bool AllowTick() => bypassTickHold || AllowBackgroundScan();

    static bool AllowBackgroundScan()
    {
        if (BatchDayPace.Running || BatchDayPace.AdvancingSingleDay || CalendarController.IsDayBeingComputed
            || CalendarController.Instance?.IsDayInProgress == true)
        {
            holdBackgroundUntil = UnityEngine.Time.unscaledTime + 1.5f;
            return false;
        }
        return UnityEngine.Time.unscaledTime >= holdBackgroundUntil;
    }

    static void Loaded(bool __result, IDictionary ____info, HashSet<int> ____complete)
    {
        if (!__result || ____info == null || ReferenceEquals(validatedInfo, ____info)) return;
        validatedInfo = ____info;
        var represented = new HashSet<int>();
        foreach (object record in ____info.Values)
        {
            DateTime end = EmSkinUi.Field<DateTime>(record, "End");
            if (end.Year > 1900) represented.Add(end.Year);
        }
        foreach (int year in ____complete.ToArray())
            if (!represented.Contains(year)) ____complete.Remove(year);
    }

    static bool NonEmptyYear(List<DataTournament> ____cur) => ____cur != null && ____cur.Count > 0;

    static bool ReadyForReport()
    {
        if (GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot)) return true;
        if (!AllowBackgroundScan()) return false;
        if (ui.Static("PlayerStatsData", "Ready") is true &&
            ui.Static("PlayerStatsData", "_day") is long date && date == GlobalValues.CurrentDate.Date.Ticks) return true;
        bypassTickHold = true;
        try { ui.Call("PlayerStatsData", "Tick", 4); }
        finally { bypassTickHold = false; }
        return ui.Static("PlayerStatsData", "Ready") is true;
    }
}


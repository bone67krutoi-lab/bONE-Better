using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class VrsZeroRecovery
{
    private static EmSkinUi ui;
    private static string attemptedSlot;
    private static IntPtr owner;

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        attemptedSlot = null;
        owner = IntPtr.Zero;
        patches.Patch(AccessTools.Method(ui.Type("Vrs"), "Tick"),
            postfix: new HarmonyMethod(typeof(VrsZeroRecovery), nameof(AfterTick)));
    }

    private static void AfterTick()
    {
        if (GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot) ||
            CalendarController.IsDayBeingComputed || CalendarController.Instance?.IsDayInProgress == true ||
            ui.Static("Day", "Running") is true || ui.Static("Vrs", "_computed") is not true) return;
        var teams = DataBase<DataTeams, DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        var team = GlobalValues.DataTeam;
        if (teams == null || teams.Count < 20 || team == null) return;
        if (owner != team.Pointer) { owner = team.Pointer; attemptedSlot = null; }
        if (attemptedSlot == SlotController.CurrentSlot || teams.ToArray().Any(t => t != null && t.ERS > 0)) return;
        // Compute can be correct while the native weekly marker suppresses
        // publishing its points after a previously broken all-zero save.
        // Force only with actual positive computed results, never a fabricated
        // replacement ranking or the real-world starting database.
        if (ui.Static("Vrs", "_points") is not IDictionary points) return;
        int positive = 0;
        foreach (object value in points.Values)
            if (EmSkinUi.Field(value, "Points") is double n && double.IsFinite(n) && n > 0) positive++;
        if (positive < 20) return;
        attemptedSlot = SlotController.CurrentSlot;
        ui.Call("Vrs", "Force", (object)null);
        BetterPlugin.Instance.Log.LogWarning($"[Better/VRS recovery] All saved team ratings are zero, but {positive} teams have positive match-derived results. Native weekly recalculation requested for slot {attemptedSlot}.");
    }
}

using System;
using System.Collections;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class ClubStripRecovery
{
    private static EmSkinUi bridge;
    private static bool reported;

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        bridge = ui;
        reported = false;
        patches.Patch(AccessTools.Method(ui.Type("ClubPage"), "FillStrip"),
            prefix: new HarmonyMethod(typeof(ClubStripRecovery), nameof(SanitizeBeforeFill)),
            finalizer: new HarmonyMethod(typeof(ClubStripRecovery), nameof(KeepPageLoading)));
    }

    private static bool SanitizeBeforeFill()
    {
        var ui = bridge;
        if (ui == null) return true;
        try
        {
            if (ui.Static("ClubPage", "_strip") == null ||
                ui.Static("ClubPage", "_stripEmpty") == null ||
                ui.Static("ClubPage", "_stripHint") == null)
                return false;
            if (ui.Static("ClubPage", "_honours") is IList honours)
            {
                for (int i = honours.Count - 1; i >= 0; i--)
                {
                    object h = honours[i];
                    if (h == null) { honours.RemoveAt(i); continue; }
                    if (EmSkinUi.Field(h, "Id") == null) EmSkinUi.Set(h, "Id", "");
                    if (EmSkinUi.Field(h, "Name") == null) EmSkinUi.Set(h, "Name", "?");
                }
            }
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/ClubStrip] SanitizeBeforeFill: " + ex.Message);
        }
        return true;
    }

    // Trophy artwork must not prevent Fill() from reaching the VRS chart and results across core reloads.
    private static Exception KeepPageLoading(Exception __exception)
    {
        if (__exception == null) return null;
        if (!reported)
        {
            reported = true;
            BetterPlugin.Instance.Log.LogWarning("[Better/ClubStrip] Trophy strip incomplete; continuing club page: " + __exception);
        }
        return null;
    }
}

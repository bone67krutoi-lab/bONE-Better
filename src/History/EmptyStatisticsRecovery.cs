using System.Collections;
using System.Collections.Generic;
using System;
using System.Reflection;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class EmptyStatisticsRecovery
{
    private static FieldInfo finished, info;
    private static Type infoType;

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        var data = ui.Type("PlayerStatsData");
        finished = AccessTools.Field(data, "_finished");
        info = AccessTools.Field(data, "_info");
        infoType = AccessTools.Method(data, "Finished").ReturnType;
        patches.Patch(AccessTools.Method(data, "Finished"),
            prefix: new HarmonyMethod(typeof(EmptyStatisticsRecovery), nameof(HasFinishedInfo)));
        patches.Patch(AccessTools.Method(ui.Type("IndividualStats"), "Build"),
            postfix: new HarmonyMethod(typeof(EmptyStatisticsRecovery), nameof(InitializeBars)));
    }

    // A cached tournament can be marked finished without a usable Info record.
    // Skipping the reference-returning method returns null, its normal cache-miss value.
    private static bool HasFinishedInfo(string __0, ref object __result)
    {
        __result = null;
        // Read this core generation's fields directly. Calling the old patched
        // body can still reach purged statics after an EMSkin assembly reload.
        if (!string.IsNullOrEmpty(__0) && finished.GetValue(null) is HashSet<string> ids && ids.Contains(__0)
            && info.GetValue(null) is IDictionary records && records[__0] is object record
            && infoType.IsInstanceOfType(record) && EmSkinUi.Field<bool>(record, "Done")) __result = record;
        return false;
    }

    private static void InitializeBars(IList ____cards)
    {
        if (____cards == null) return;
        foreach (var card in ____cards)
        {
            if (EmSkinUi.Field<UnityEngine.UI.Image>(card, "ScoreFill") is { } score) score.enabled = false;
            if (EmSkinUi.Field(card, "Rows") is not IEnumerable rows) continue;
            foreach (var row in rows)
                if (EmSkinUi.Field<UnityEngine.UI.Image>(row, "Fill") is { } fill) fill.enabled = false;
        }
    }
}

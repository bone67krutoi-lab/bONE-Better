using System;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class RetirementPhotoCheck
{
    [ThreadStatic] private static string retirementPhotoKey;

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        HarmonyMethod Hook(string name) => new(typeof(RetirementPhotoCheck), name);
        patches.Patch(AccessTools.Method(typeof(RetirementRoll), nameof(RetirementRoll.SpawnStaffFromPlan)),
            prefix: Hook(nameof(BeginSpawn)), finalizer: Hook(nameof(EndSpawn)));
        var photoSwap = AccessTools.Method(ui.Type("PhotoSwap"), "LoadPre");
        if (photoSwap != null)
            patches.Patch(photoSwap, prefix: Hook(nameof(UseOriginalPhoto)));
    }

    private static void BeginSpawn(DataPlayer __0, out string __state)
    {
        __state = retirementPhotoKey;
        retirementPhotoKey = __0?.PhotoKey;
    }

    private static void EndSpawn(string __state) => retirementPhotoKey = __state;

    private static bool UseOriginalPhoto(ImageLoaderType __0, string __1, ref bool __result)
    {
        if (__0 != ImageLoaderType.PLAYER || string.IsNullOrEmpty(retirementPhotoKey) ||
            !string.Equals(__1, retirementPhotoKey, StringComparison.Ordinal)) return true;
        // The retirement routine keeps the original photo key. It discards the
        // returned sprite, so composing the player's current jersey is wasted.
        __result = true;
        return false;
    }

}

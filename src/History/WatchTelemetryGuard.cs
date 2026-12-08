using BepInEx.Configuration;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

// Watch writes development telemetry (monthly market valuations for every
// club/player). It is not the career's transfer history or game simulation.
internal static class WatchTelemetryGuard
{
    private static ConfigEntry<bool> enabled;
    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        enabled ??= BetterPlugin.Instance.Config.Bind("Diagnostics", "DevelopmentWatchTelemetry", false,
            "Enable EMSkin development Watch telemetry. Full monthly valuations can block career loading; leave disabled for normal play.");
        var type = ui.Type("Watch");
        if (type == null) return;
        patches.Patch(AccessTools.PropertyGetter(type, "On"),
            prefix: new HarmonyMethod(typeof(WatchTelemetryGuard), nameof(Allow)));
        patches.Patch(AccessTools.PropertyGetter(type, "Busy"),
            prefix: new HarmonyMethod(typeof(WatchTelemetryGuard), nameof(Allow)));
    }
    private static bool Allow(ref bool __result)
    {
        if (enabled.Value) return true;
        __result = false;
        return false;
    }
}

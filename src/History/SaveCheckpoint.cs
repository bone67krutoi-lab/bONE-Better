using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using HarmonyLib;
using HarmonyLib.Public.Patching;
using Il2CppInterop.Runtime.Runtime.VersionSpecific.MethodInfo;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class SaveCheckpoint
{
    private static EmSkinUi bridge;
    private static Harmony patches;
    private static int dispatching;
    private static int enqueued;
    private static int reportedErrors;
    internal static void Attach(EmSkinUi ui, Harmony harmony)
    {
        bridge = ui;
        patches = harmony;
        // CareerFiles can install its hooks after Better discovers a freshly
        // loaded skin assembly. Move that late hook as well as an existing one.
        harmony.Patch(AccessTools.Method(ui.Type("CareerFiles"), "Patch"),
            postfix: new HarmonyMethod(typeof(SaveCheckpoint), nameof(CareerHooksInstalled)));
        MoveCareerSnapshot(ui, harmony);
        var start = AccessTools.Method(ui.Type("Autosave"), "Start", Type.EmptyTypes);
        harmony.Patch(start, prefix: new HarmonyMethod(typeof(SaveCheckpoint), nameof(RunOnMainThread)));
        harmony.Patch(AccessTools.Method(ui.Type("Autosave"), "TickSave", Type.EmptyTypes),
            prefix: new HarmonyMethod(typeof(SaveCheckpoint), nameof(PresentBeforeSave)));
        harmony.Patch(AccessTools.Method(typeof(SlotController), "EnqueueSave"),
            postfix: new HarmonyMethod(typeof(SaveCheckpoint), nameof(Enqueued)));
        harmony.Patch(AccessTools.Method(typeof(SlotErrorNotifier), "SendLog"),
            prefix: new HarmonyMethod(typeof(SaveCheckpoint), nameof(SaveError)));
    }

    private static bool PresentBeforeSave()
    {
        BatchDayPace.FinishPresentation();
        return !BatchDayPace.Transitioning;
    }

    private static void Enqueued(SaveWriter.Job __0)
    {
        if(Volatile.Read(ref dispatching)!=0 && __0!=null)Interlocked.Increment(ref enqueued);
    }

    private static void SaveError(string __0)
    {
        if(Volatile.Read(ref dispatching)==0)return;
        Interlocked.Increment(ref reportedErrors);
        BetterPlugin.Instance.Log.LogError("[Better/Save] Native save reported an error: "+__0);
        if (bridge?.Static("Autosave", "Last") is BepInEx.Configuration.ConfigEntry<string> last) last.Value = "";
    }

    private static void CareerHooksInstalled() => MoveCareerSnapshot(bridge, patches);

    private static void MoveCareerSnapshot(EmSkinUi ui, Harmony harmony)
    {
        var build = AccessTools.Method(typeof(SlotController), "BuildSaveJob");
        var snapshot = AccessTools.Method(ui.Type("CareerFiles"), "PostBuild", Type.EmptyTypes);
        var enqueue = AccessTools.Method(typeof(SlotController), "EnqueueSave");
        if (build == null || snapshot == null || enqueue == null ||
            Harmony.GetPatchInfo(build)?.Postfixes.Any(patch => patch.PatchMethod == snapshot) != true) return;

        // Enqueue receives the completed save job before the writer can start.
        // Attaching here keeps the sidecar without wrapping the native out SlotMeta call.
        if (Harmony.GetPatchInfo(enqueue)?.Prefixes.Any(patch => patch.PatchMethod == snapshot) != true)
            harmony.Patch(enqueue, prefix: new HarmonyMethod(snapshot));
        harmony.Unpatch(build, snapshot);
        var remaining = Harmony.GetPatchInfo(build);
        if (remaining?.Owners.Count > 0)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Save] BuildSaveJob still patched by: " +
                string.Join(", ", remaining.Owners));
            return;
        }

        // This IL2CPP backend reapplies its native detour even after the last
        // Harmony patch is removed. BuildSaveJob has an out SlotMeta argument.
        var patcher = build.GetMethodPatcher();
        var type = patcher.GetType();
        if (type.FullName == "Il2CppInterop.HarmonySupport.Il2CppDetourMethodPatcher")
        {
            var detourField = AccessTools.Field(type, "nativeDetour");
            if (detourField?.GetValue(patcher) is IDisposable detour &&
                AccessTools.Field(type, "originalNativeMethodInfo")?.GetValue(patcher) is INativeMethodInfoStruct original &&
                AccessTools.Field(type, "modifiedNativeMethodInfo")?.GetValue(patcher) is INativeMethodInfoStruct modified)
            {
                modified.MethodPointer = original.MethodPointer;
                detour.Dispose();
                detourField.SetValue(patcher, null);
                BetterPlugin.Instance.Log.LogInfo("[Better/Save] Native BuildSaveJob restored; career snapshot runs at enqueue.");
                return;
            }
        }

        BetterPlugin.Instance.Log.LogWarning("[Better/Save] Career snapshot moved to enqueue; native BuildSaveJob restoration could not be verified.");
    }

    // EMSkin calls Start from its main-thread TickSave after consuming the queued
    // checkpoint. The native writer can queue disk work after it captures the save.
    private static bool RunOnMainThread(ref bool ____finishing)
    {
        bool wasFinishing = ____finishing;
        ____finishing = true;
        var elapsed = Stopwatch.StartNew();
        Interlocked.Exchange(ref enqueued,0);
        Interlocked.Exchange(ref reportedErrors,0);
        Interlocked.Exchange(ref dispatching,1);
        try
        {
            StickerSaveRecovery.PrepareExisting();
            BetterPlugin.Instance.Log.LogInfo("[Better/Save] Begin native autosave; slot="+SlotController.CurrentSlot+
                ", gameDate="+GlobalValues.CurrentDate.ToString("yyyy-MM-dd")+".");
            string slot = SlotController.CurrentSlot;
            if (string.IsNullOrEmpty(slot) || GlobalValues.IsDefaultDB || CalendarController.IsDayBeingComputed)
                throw new InvalidOperationException("The career is not ready for a consistent save.");
            var job = SlotController.BuildSaveJob(out var meta);
            if (job == null || meta == null) throw new InvalidOperationException("The native save snapshot is empty.");
            SlotController.EnqueueSave(job, slot, meta);
            if(Volatile.Read(ref enqueued)==0 || Volatile.Read(ref reportedErrors)>0)
                BetterPlugin.Instance.Log.LogError("[Better/Save] Autosave dispatch unconfirmed; enqueued="+
                    Volatile.Read(ref enqueued)+", errors="+Volatile.Read(ref reportedErrors)+
                    ". Native return does not confirm a written save.");
            else
                BetterPlugin.Instance.Log.LogInfo(
                    $"[Better/Save] Native autosave queued in {elapsed.ElapsedMilliseconds} ms; disk completion is owned by SaveWriter.");
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogError("[Better/Save] Save snapshot failed: " + ex);
            if (bridge.Static("Autosave", "Last") is BepInEx.Configuration.ConfigEntry<string> last) last.Value = "";
            SlotController.ReportAutoSaveFailure(new Il2CppSystem.Exception(ex.Message));
        }
        finally
        {
            Interlocked.Exchange(ref dispatching,0);
            ____finishing = wasFinishing;
        }
        return false;
    }
}



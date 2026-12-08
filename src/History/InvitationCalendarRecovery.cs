using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class InvitationCalendarRecovery
{
    [ThreadStatic] private static int processDepth;
    private static EmSkinUi ui;
    private static Func<int, List<DataTournament>> ofYear;
    private static Func<DateTime> today;
    private static Action<DateTime> process;
    private static FieldInfo evsFrameField;
    private static int yearRewriteDepth;

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        processDepth = 0;
        yearRewriteDepth = 0;
        var homeData = bridge.Type("HomeData");
        var invites = bridge.Type("Invites");
        ofYear = AccessTools.Method(homeData, "OfYear").CreateDelegate<Func<int, List<DataTournament>>>();
        today = AccessTools.Method(homeData, "Today").CreateDelegate<Func<DateTime>>();
        evsFrameField = AccessTools.Field(invites, "_evsFrame");
        // Process uses private generic records from the current EMSkin assembly.
        // Leave its original body intact across reloads and wrap both caller sites.
        process = AccessTools.Method(invites, "Process").CreateDelegate<Action<DateTime>>();
        foreach (var caller in new[] { "Tick", "EventsPost" })
            patches.Patch(AccessTools.Method(invites, caller),
                transpiler: new HarmonyMethod(typeof(InvitationCalendarRecovery), nameof(RouteProcess)));
        patches.Patch(AccessTools.Method(homeData, "OfYear"),
            prefix: new HarmonyMethod(typeof(InvitationCalendarRecovery), nameof(IncludeCurrentYear)));
    }

    private static IEnumerable<CodeInstruction> RouteProcess(IEnumerable<CodeInstruction> instructions)
    {
        var replacement = AccessTools.Method(typeof(InvitationCalendarRecovery), nameof(ProcessDay));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(process.Method))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            yield return instruction;
        }
    }

    private static void ProcessDay(DateTime date)
    {
        EnterInvites();
        try
        {
            if (!StartupRatings.BeforeInvites(date)) return;
            process(date);
            StartupRatings.AfterInvites();
            SingaporeInvites.Processed(date);
            TournamentBulletins.RecoverInvitations(date);
            CoreInvitationTransfer.Reconcile();
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Invitations] " + ex.GetBaseException().Message);
        }
        finally
        {
            LeaveInvites();
        }
    }

    private static void EnterInvites()
    {
        if (processDepth++ == 0)
            evsFrameField?.SetValue(null, -1);
    }

    private static void LeaveInvites()
    {
        if (processDepth > 0) processDepth--;
    }

    // Invites.Events passes Today.Year + 1 to HomeData.OfYear without patching Events() directly
    // (Events contains private Ev lambdas that fail HarmonyX DMD compilation on EMSkinCore reloads).
    private static bool IncludeCurrentYear(int __0, ref List<DataTournament> __result)
    {
        if (processDepth == 0 || yearRewriteDepth > 0 || ui == null || ofYear == null || today == null)
            return true;
        int nextYear = today().Year + 1;
        if (__0 != nextYear) return true;
        yearRewriteDepth++;
        try
        {
            __result = CurrentAndNext(nextYear);
            return false;
        }
        finally
        {
            yearRewriteDepth--;
        }
    }

    private static List<DataTournament> CurrentAndNext(int nextYear) =>
        ofYear(nextYear - 1).Concat(ofYear(nextYear)).Where(tournament => tournament != null)
            .DistinctBy(tournament => tournament.Pointer).ToList();
}


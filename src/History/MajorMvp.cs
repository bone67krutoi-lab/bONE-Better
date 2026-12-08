using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class MajorMvp
{
    internal static void Attach(EmSkinUi ui, Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(ui.Type("EventAwards"), "Teams"),
            postfix: new HarmonyMethod(typeof(MajorMvp), nameof(ChampionCandidates)));
    }

    private static void ChampionCandidates(DataTournament __0, HashSet<string> __1, string __3)
    {
        if (__0.Tier != TournamentType.Major) return;
        // The skin uses this set only for the MVP. EVP selection uses the playoff set.
        __1.Clear();
        if (!string.IsNullOrEmpty(__3)) __1.Add(__3);
    }
}

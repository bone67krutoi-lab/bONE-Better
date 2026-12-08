using System;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class RosterStability
{
    private const int ClosuresPerDay = 3;
    private static Func<DataTeam, int> activePlayers;
    private static DateTime closureDay;
    private static DataTeam careerClub;
    private static readonly HashSet<string> foldedToday = new(StringComparer.Ordinal);

    internal static void Attach(EmSkinUi ui, Harmony harmony)
    {
        var dormant = ui.Type("Dormant");
        activePlayers = AccessTools.Method(dormant, "Players").CreateDelegate<Func<DataTeam, int>>();
        harmony.Patch(AccessTools.Method(dormant, "Wind"),
            prefix: new HarmonyMethod(typeof(RosterStability), nameof(CheckRoster)));
        harmony.Patch(AccessTools.Method(dormant, "Fold"),
            prefix: new HarmonyMethod(typeof(RosterStability), nameof(LimitFold)));
        harmony.Patch(AccessTools.Method(ui.Type("SquadTable"), "Refresh"),
            prefix: new HarmonyMethod(typeof(RosterStability), nameof(RefreshSquad)));
        foreach (string method in new[] { nameof(DataTeam.AddPlayerToMainSquad), nameof(DataTeam.RemovePlayerFromMainSquad) })
            harmony.Patch(AccessTools.Method(typeof(DataTeam), method),
                postfix: new HarmonyMethod(typeof(RosterStability), nameof(RosterChanged)));
        harmony.Patch(AccessTools.Method(typeof(DataTeam), nameof(DataTeam.SetIGL)),
            prefix: new HarmonyMethod(typeof(RosterStability), nameof(CheckCaptain)),
            postfix: new HarmonyMethod(typeof(RosterStability), nameof(AfterAppointment)));
    }

    private static bool CheckRoster(DataTeam __0, string __1) =>
        __1 != "short" || activePlayers(__0) < 5;

    private static bool LimitFold(DataTeam __0, string __1, DateTime __2)
    {
        if (__1 != "short") return true;
        var club = GlobalValues.DataTeam;
        if (closureDay != __2.Date || careerClub?.Pointer != club?.Pointer)
        {
            closureDay = __2.Date;
            careerClub = club;
            foldedToday.Clear();
        }
        return foldedToday.Count < ClosuresPerDay && foldedToday.Add(__0.Id);
    }

    private static bool OwnSquad(DataTeam team)
    {
        var club = GlobalValues.DataTeam;
        return team != null && club != null &&
            (team.Id == club.Id || team.Id == club.GetAcademyTeam()?.Id);
    }

    private static bool CheckCaptain(DataTeam __instance, string __0)
    {
        if (string.IsNullOrEmpty(__0) || !OwnSquad(__instance)) return true;
        var lineup = __instance.GetMainSquadPlayers();
        for (int i = 0; lineup != null && i < lineup.Count; i++)
            if (lineup[i]?.Id == __0) return true;
        return false;
    }

    private static void AfterAppointment(DataTeam __instance, string __0, bool __runOriginal)
    {
        if (__runOriginal && OwnSquad(__instance)) Normalize(__instance, __0);
    }

    private static void RosterChanged(DataTeam __instance)
    {
        if (OwnSquad(__instance)) Normalize(__instance, null);
    }

    private static void RefreshSquad(SquadWindow __0)
    {
        var club = __0?._team;
        if (!OwnSquad(club)) return;
        Normalize(club, null);
        Normalize(club.GetAcademyTeam(), null);
    }

    private static void Normalize(DataTeam team, string preferred)
    {
        if (team == null) return;
        var lineup = team.GetMainSquadPlayers();
        var squad = team.GetMainSquadThenBench();
        if (lineup == null || squad == null) return;
        DataPlayer captain = null;
        for (int i = 0; i < lineup.Count; i++)
        {
            var player = lineup[i];
            if (player == null || !player.IsIGL) continue;
            captain ??= player;
            if (player.Id != preferred) continue;
            captain = player;
            break;
        }
        if (captain == null)
        {
            for (int i = 0; i < squad.Count; i++)
            {
                if (squad[i]?.IsIGL != true) continue;
                float bestScore = float.NegativeInfinity;
                for (int j = 0; j < lineup.Count; j++)
                {
                    var candidate = lineup[j];
                    if (candidate == null) continue;
                    float score = DataTeam.CaptainScore(candidate);
                    if (captain != null && score <= bestScore) continue;
                    captain = candidate;
                    bestScore = score;
                }
                captain?.SetIGL(true);
                break;
            }
        }
        for (int i = 0; i < squad.Count; i++)
        {
            var player = squad[i];
            if (player?.IsIGL == true && player.Id != captain?.Id) player.SetIGL(false);
        }
    }
}



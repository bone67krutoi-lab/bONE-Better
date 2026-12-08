using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class MajorPlayoffIntegrity
{
    private static readonly int[] SeriesPerRound = { 4, 2, 1 };
    private static readonly HashSet<string> Reported = new(StringComparer.Ordinal);

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        Reported.Clear();
        patches.Patch(AccessTools.Method(typeof(DataTournament), nameof(DataTournament.Finish)),
            prefix: new HarmonyMethod(typeof(MajorPlayoffIntegrity), nameof(AllowFinish)) { priority = Priority.First });
        patches.Patch(AccessTools.Method(typeof(DataTournament), nameof(DataTournament.ProcessCurrentStage)),
            prefix: new HarmonyMethod(typeof(MajorPlayoffIntegrity), nameof(SeedEmptyQuarterfinals)));
        patches.Patch(AccessTools.Method(ui.Type("TournamentBracketPage"), "Final"),
            postfix: new HarmonyMethod(typeof(MajorPlayoffIntegrity), nameof(CheckDisplayedStandings)));
    }

    private static Stage TrackedPlayoff(DataTournament tournament)
    {
        if (tournament == null || tournament.Tier != TournamentType.Major ||
            HistoryRules.IsHistorical(tournament.Id) || tournament.DateStart.Date.Ticks < GlobalValues.StartGameDate.Date.Ticks ||
            tournament.Stages is not { Count: >= 2 } stages)
            return null;
        var playoff = stages[stages.Count - 1];
        if (playoff?.TryCast<PlayOffStage>() == null || playoff.TryCast<GroupSeededPlayOffStage>() != null)
            return null;
        for (int round = 0; round < SeriesPerRound.Length; round++)
            if (playoff.GetStageBucket(round, 0)?.Pairs?.Count != SeriesPerRound[round])
                return null;
        return playoff;
    }

    private static bool HasCompletePlayoff(DataTournament tournament, Stage playoff)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> previousWinners = null;
        for (int round = 0; round < SeriesPerRound.Length; round++)
        {
            var teams = new HashSet<string>(StringComparer.Ordinal);
            var winners = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in playoff.GetStageBucket(round, 0).Pairs)
            {
                string id = pair?.MatchId;
                if (string.IsNullOrEmpty(id) || !ids.Add(id)) return false;
                var match = ChunkedStorage<MatchStorage, DataMatch>.Get(id);
                if (match == null || !match.IsMatchOver || match.TournamentId != tournament.Id ||
                    string.IsNullOrEmpty(match.WinnerId) || string.IsNullOrEmpty(match.LosserId) ||
                    !teams.Add(match.WinnerId) || !teams.Add(match.LosserId)) return false;
                winners.Add(match.WinnerId);
            }
            if (previousWinners != null && !previousWinners.SetEquals(teams)) return false;
            previousWinners = winners;
        }
        return true;
    }

    private static bool AllowFinish(DataTournament __instance)
    {
        var playoff = TrackedPlayoff(__instance);
        if (playoff == null || HasCompletePlayoff(__instance, playoff)) return true;
        if (Reported.Add(SlotController.CurrentSlot + "|" + __instance.Id))
            BetterPlugin.Instance.Log.LogWarning("[Better/Major] Finish held because the playoff has missing series: " + __instance.Name);
        return false;
    }

    private static void SeedEmptyQuarterfinals(DataTournament __instance)
    {
        var playoff = TrackedPlayoff(__instance);
        if (playoff == null || __instance.State != TournamentState.InProgress || !__instance.IsLastStage ||
            playoff.Round != 0 || playoff.Participants?.Count != 8) return;
        var quarterfinals = playoff.GetStageBucket(0, 0);
        foreach (var pair in quarterfinals.Pairs)
            if (pair == null || !string.IsNullOrEmpty(pair.MatchId) ||
                !string.IsNullOrEmpty(pair.Team1Id) || !string.IsNullOrEmpty(pair.Team2Id)) return;

        var records = new List<TeamTournamentRecord>(8);
        var teams = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in playoff.Participants)
        {
            if (record == null || string.IsNullOrEmpty(record.TeamId) || !teams.Add(record.TeamId)) return;
            records.Add(record);
        }
        var previousStage = __instance.GetStage(__instance.CurrentStageIndex - 1);
        if (previousStage == null) return;
        DataTournament.ApplyFinalMidStageSeeds(previousStage, playoff);
        records.Sort((a, b) => b.StartSeed.CompareTo(a.StartSeed));
        var seeds = new Il2CppSystem.Collections.Generic.List<TeamTournamentRecord>();
        foreach (var record in records) seeds.Add(record);
        Stage.PlaceSingleElimQuarters(quarterfinals, seeds);
    }

    private static void CheckDisplayedStandings(DataTournament __0, IList __result)
    {
        if (__result == null || __0?.State != TournamentState.Finished ||
            TrackedPlayoff(__0) is not { } playoff || HasCompletePlayoff(__0, playoff)) return;

        // Supply a neutral row so the bracket page also avoids its fallback
        // to the game's unverified standings table for this saved tournament.
        var entryType = __result.GetType().GetGenericArguments()[0];
        var row = Activator.CreateInstance(entryType);
        AccessTools.Field(entryType, "Place").SetValue(row, "—");
        AccessTools.Field(entryType, "Name").SetValue(row, ModLocale.Pick("Сетка не завершена", "Playoff incomplete"));
        AccessTools.Field(entryType, "Prize").SetValue(row, "");
        AccessTools.Field(entryType, "Vrs").SetValue(row, "");
        __result.Clear();
        __result.Add(row);
    }
}

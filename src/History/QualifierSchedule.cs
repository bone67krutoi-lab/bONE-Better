using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class QualifierSchedule
{
    static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge, Harmony h)
    {
        ui = bridge;
        h.Patch(AccessTools.Method(typeof(Stage), "IsFinished"),
            postfix: new HarmonyMethod(typeof(QualifierSchedule), nameof(KeepStageOpen)));
        h.Patch(AccessTools.Method(typeof(Stage), "ProcessByes"),
            prefix: new HarmonyMethod(typeof(QualifierSchedule), nameof(SkipMissingNextRoundByes)));
        h.Patch(AccessTools.Method(typeof(Stage), "CreateCurrentRoundMatches"),
            prefix: new HarmonyMethod(typeof(QualifierSchedule), nameof(HasRoundForMatches)));
        h.Patch(AccessTools.Method(typeof(DataTournament), "ProcessCurrentStage"),
            prefix: new HarmonyMethod(typeof(QualifierSchedule), nameof(Prepare)));
        h.Patch(AccessTools.Method(typeof(DataTournament), "Finish"),
            prefix: new HarmonyMethod(typeof(QualifierSchedule), nameof(CanFinish)));
    }

    static bool IsQualifier(DataTournament tournament) =>
        (ui.Call("Formats", "FmtOf", tournament) as string)?.StartsWith("q-ko", StringComparison.Ordinal) == true;

    static bool IsKnockout(Stage stage) =>
        stage != null && ui.Call("Formats", "IsKnockout", stage) is true;

    static bool IsKnockoutStage(DataTournament tournament) =>
        IsKnockout(tournament?.CurrentStage);

    static int KnockoutRoundCount(Stage stage) =>
        ui.Call("Formats", "KoRounds", stage) is int count && count > 0 ? count : 1;

    static bool SkipMissingNextRoundByes(Stage __instance)
    {
        if (!IsKnockout(__instance)) return true;
        try
        {
            var rounds = __instance.Rounds;
            return rounds != null && rounds.ContainsKey(__instance.Round + 1);
        }
        catch
        {
            return true;
        }
    }

    static bool HasRoundForMatches(Stage __instance)
    {
        if (!IsKnockout(__instance)) return true;
        try
        {
            var rounds = __instance.Rounds;
            return rounds != null && rounds.ContainsKey(__instance.Round);
        }
        catch
        {
            return true;
        }
    }

    static void KeepStageOpen(Stage __instance, ref bool __result)
    {
        if (!__result || !IsKnockout(__instance)) return;
        int rounds = KnockoutRoundCount(__instance);
        for (int r = 0; r < rounds; r++)
        {
            var bucket = __instance.GetStageBucket(r, 0);
            if (bucket?.Pairs == null) continue;
            foreach (var pair in bucket.Pairs)
            {
                if (pair == null) continue;
                if (!string.IsNullOrEmpty(pair.MatchId))
                {
                    var match = ChunkedStorage<MatchStorage, DataMatch>.Get(pair.MatchId);
                    if (match != null && !match.IsMatchOver) { __result = false; return; }
                    continue;
                }
                if (!string.IsNullOrEmpty(pair.Team1Id) && !string.IsNullOrEmpty(pair.Team2Id))
                {
                    __result = false;
                    return;
                }
            }
        }
    }

    static int FindPendingRound(Stage stage, bool ignoreBucketDate)
    {
        if (stage == null || (stage.Participants?.Count ?? 0) < 2) return -1;
        int rounds = IsKnockout(stage) ? KnockoutRoundCount(stage) : Math.Max(stage.Round + 1, 1);
        int start = Math.Max(0, Math.Min(stage.Round, rounds - 1));
        for (int r = start; r < rounds; r++)
        {
            var bucket = stage.GetStageBucket(r, 0);
            if (bucket?.Pairs == null || bucket.Pairs.Count == 0) continue;
            if (!ignoreBucketDate && bucket.DateTime.Year >= 1900 &&
                bucket.DateTime.Date > GlobalValues.CurrentDate.Date)
                continue;
            bool hasAnyMatchId = false;
            bool hasReadyPair = false;
            foreach (var pair in bucket.Pairs)
            {
                if (pair == null) continue;
                if (!string.IsNullOrEmpty(pair.MatchId)) { hasAnyMatchId = true; break; }
                if (!string.IsNullOrEmpty(pair.Team1Id) && !string.IsNullOrEmpty(pair.Team2Id))
                    hasReadyPair = true;
            }
            if (!hasAnyMatchId && (r == 0 || hasReadyPair))
                return r;
        }
        return -1;
    }

    static bool HasOpenMatch(DataTournament tournament)
    {
        if (tournament?.MatchIdList == null) return false;
        foreach (string id in tournament.MatchIdList)
        {
            var match = ChunkedStorage<MatchStorage, DataMatch>.Get(id);
            if (match != null && !match.IsMatchOver) return true;
        }
        return false;
    }

    static void Prepare(DataTournament __instance) => TryPrepare(__instance, ignoreBucketDate: false);

    static bool TryPrepare(DataTournament tournament, bool ignoreBucketDate)
    {
        if (tournament == null) return false;
        bool qualifier = IsQualifier(tournament);
        if (!qualifier && !IsKnockoutStage(tournament)) return false;
        ui.Call("Formats", "EnsureInitialised", tournament);
        if (GlobalValues.CurrentDate.Date < tournament.DateStart.Date) return false;
        if (HasOpenMatch(tournament)) return false;
        var stage = tournament.CurrentStage;
        int round = FindPendingRound(stage, ignoreBucketDate);
        if (round < 0) return false;
        if (stage.Round != round) stage.Round = round;
        stage.PrepareCurrentRound();
        stage.CreateCurrentRoundMatches(tournament);
        return HasOpenMatch(tournament);
    }

    static bool CanFinish(DataTournament __instance)
    {
        if (__instance == null) return true;
        bool qualifier = IsQualifier(__instance);
        bool knockout = qualifier || IsKnockoutStage(__instance);
        if (!knockout) return true;
        if (HasOpenMatch(__instance)) return false;
        if (GlobalValues.CurrentDate.Date > __instance.DateEnd.AddDays(3).Date) return true;
        var stage = __instance.CurrentStage;
        if (TryPrepare(__instance, ignoreBucketDate: GlobalValues.CurrentDate.Date >= __instance.DateEnd.Date))
            return false;
        if (stage?.Participants?.Count >= 2 && !stage.IsFinished())
        {
            if (qualifier && GlobalValues.CurrentDate.Date <= __instance.DateEnd.Date)
                return false;
        }
        return true;
    }
}



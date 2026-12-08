using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class TournamentEarnings
{
    private sealed record Entry(DataPlayer Player, long Before);
    private static EmSkinUi ui;

    internal static void Attach(EmSkinUi core, Harmony patches)
    {
        ui = core;
        patches.Patch(AccessTools.Method(typeof(TournamentEngine), "CreatePrizeFundFinalList"),
            prefix: new HarmonyMethod(typeof(TournamentEarnings), nameof(Before)) { priority = Priority.First },
            postfix: new HarmonyMethod(typeof(TournamentEarnings), nameof(After)) { priority = Priority.Last },
            finalizer: new HarmonyMethod(typeof(TournamentEarnings), nameof(FinishedTable)));
    }

    private static void Before(DataTournament __0, out Dictionary<string, List<Entry>> __state)
    {
        IamgriThirdPlace.ThirdPlaceManager.BeginPrizeTable();
        __state = null;
        if (__0 == null || __0.PrizeFund <= 0 || (__0.FinalList?.Count ?? 0) != 0
            || string.IsNullOrEmpty(SlotController.CurrentSlot)) return;
        try
        {
            var stats = __0.PlayersStats;
            if (stats == null) return;
            var lineups = new Dictionary<string, List<Entry>>(StringComparer.Ordinal);
            var rows = stats.GetEnumerator();
            while (rows.MoveNext())
            {
                var row = rows.Current;
                var record = row.Value;
                string team = record?.TeamId;
                if (string.IsNullOrEmpty(team) || (record.Stats?.RoundsPlayed ?? 0) <= 0) continue;
                var player = DataBase<DataPlayers, DataPlayer>.Get(row.Key);
                if (player == null) continue;
                if (!lineups.TryGetValue(team, out var roster)) lineups[team] = roster = new List<Entry>();
                roster.Add(new Entry(player, player.CareerEarnings));
            }
            __state = lineups;
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Prizes] Capture: " + ex.Message);
        }
    }

    private static Exception FinishedTable(Exception __exception)
    {
        IamgriThirdPlace.ThirdPlaceManager.EndPrizeTable();
        return __exception;
    }

    private static void After(DataTournament __0, Dictionary<string, List<Entry>> __state)
    {
        if (__state == null || __state.Count == 0 || __0.FinalList == null) return;
        try
        {
            var table = ui.Call("Prizes", "TableOf", __0);
            var credits = new List<(DataPlayer Player, long Total)>();
            for (int i = 0; i < __0.FinalList.Count; i++)
            {
                var row = __0.FinalList[i];
                if (row == null || row.Place <= 0 || row.Money <= 0 || string.IsNullOrEmpty(row.TeamId)
                    || !__state.Remove(row.TeamId, out var roster)) continue;

                int club = table == null ? row.Money : (int)ui.Call("Prizes", "ClubPart", table, row.Place, row.Money);
                int playerPool = row.Money - club;
                // A club-only prize still contributes a 10% player share to profile statistics.
                // CareerEarnings is a record of winnings, so this does not move club money.
                if (playerPool <= 0) playerPool = Math.Max(1, row.Money / 10);
                long[] shares = PrizeSplit.Equal(playerPool, roster.Count);
                int index = 0;
                foreach (var entry in roster.OrderBy(x => x.Player.Id, StringComparer.Ordinal))
                {
                    long target = entry.Before + shares[index++];
                    if (entry.Player.CareerEarnings < target)
                        credits.Add((entry.Player, target));
                }
            }
            foreach (var (player, total) in credits) player.CareerEarnings = total;
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Prizes] Settlement: " + ex.Message);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using NativePlayers = Il2CppSystem.Collections.Generic.List<StickerPlayer>;

namespace IamgriBetter.History;

internal static class MajorStickerEligibility
{
    [ThreadStatic] private static DataTournament building;
    private const int RequiredSeries = 5;

    internal static void Attach(Harmony patches)
    {
        patches.Patch(AccessTools.Method(typeof(StickerMoney), nameof(StickerMoney.Build)),
            prefix: new HarmonyMethod(typeof(MajorStickerEligibility), nameof(Begin)),
            finalizer: new HarmonyMethod(typeof(MajorStickerEligibility), nameof(End)));
        patches.Patch(AccessTools.Method(typeof(StickerMoney), nameof(StickerMoney.PlayersOfMajor)),
            postfix: new HarmonyMethod(typeof(MajorStickerEligibility), nameof(Eligible)));
    }

    private static void Begin(DataTournament __0, out DataTournament __state)
    {
        __state = building;
        building = __0?.Tier == TournamentType.Major && !GlobalValues.IsDefaultDB ? __0 : null;
    }

    private static Exception End(Exception __exception, DataTournament __state)
    {
        building = __state;
        return __exception;
    }

    private static void Eligible(string __0, ref NativePlayers __result)
    {
        if (building == null || string.IsNullOrEmpty(__0)) return;
        try
        {
            var submitted = TournamentRoster.ForStickerPayout(building, __0);
            if (submitted?.Players is { Length: > 0 })
            {
                var lineup = new NativePlayers();
                foreach (var id in submitted.Players)
                {
                    var player = DataBase<DataPlayers, DataPlayer>.Get(id);
                    if (player != null) lineup.Add(new StickerPlayer(player.Id, player.Nick, player.PrRating));
                }
                if (lineup.Count > 0) __result = lineup;
                return;
            }
            if (__result == null || __result.Count == 0) return;
            var original = new List<StickerPlayer>();
            for (int i = 0; i < __result.Count; i++)
            {
                var player = __result[i];
                if (player != null && !string.IsNullOrEmpty(player.PlayerId)) original.Add(player);
            }
            var history = DataBase<TeamStatsDatabase, EntityStats>.Get(__0)?.OverAll?._matchHistory;
            if (history == null || history.Count < RequiredSeries) return;
            long cutoff = building.DateStart.Ticks;
            if (cutoff <= GlobalValues.StartGameDate.Ticks) return;
            long since = Math.Max(GlobalValues.StartGameDate.Ticks, new DateTime(cutoff).AddMonths(-6).Ticks);
            var form = new Dictionary<string, (int Count, long Last)>(StringComparer.Ordinal);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            int series = 0;
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (!ids.Add(history[i])) continue;
                var match = ResultRecovery.ReadMatch(history[i]);
                if (match == null || match.Date.Ticks >= cutoff) continue;
                if (match.Date.Ticks < since) break;
                if (!match.IsMatchOver || match.ByTechicalIssue || string.IsNullOrEmpty(match.TournamentId) ||
                    (match.Team1Id != __0 && match.Team2Id != __0)) continue;
                var playing = Players(match, __0);
                if (playing.Count == 0) continue;
                series++;
                foreach (string pid in playing)
                {
                    var entry = form.GetValueOrDefault(pid);
                    form[pid] = (entry.Count + 1, Math.Max(entry.Last, match.Date.Ticks));
                }
                if (original.All(p => form.GetValueOrDefault(p.PlayerId).Count >= RequiredSeries)) return;
            }

            // Early careers and archives without five verifiable series keep the game's selection.
            if (series < RequiredSeries) return;
            var selected = original.Where(p => form.GetValueOrDefault(p.PlayerId).Count >= RequiredSeries).ToList();
            var reserved = original.Select(p => p.PlayerId).ToHashSet(StringComparer.Ordinal);
            foreach (var past in form.Where(x => x.Value.Count >= RequiredSeries && !reserved.Contains(x.Key))
                .OrderByDescending(x => x.Value.Last).ThenByDescending(x => x.Value.Count).ThenBy(x => x.Key, StringComparer.Ordinal))
            {
                if (selected.Count >= original.Count) break;
                if (building.PlayersStats != null && building.PlayersStats.TryGetValue(past.Key, out var stats)
                    && stats != null && !string.IsNullOrEmpty(stats.TeamId) && stats.TeamId != __0) continue;
                var player = DataBase<DataPlayers, DataPlayer>.Get(past.Key);
                if (player != null)
                    selected.Add(new StickerPlayer(player.Id, player.Nick, player.PrRating));
            }
            if (selected.Count == 0) return;
            var replacement = new NativePlayers();
            foreach (var player in selected) replacement.Add(player);
            __result = replacement;
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Stickers] Major roster: " + ex.Message);
        }
    }

    internal static HashSet<string> Players(DataMatch match, string team)
    {
        var players = new HashSet<string>(StringComparer.Ordinal);
        var maps = match.MapStats;
        if (maps == null) return players;
        for (int i = 0; i < maps.Count; i++)
        {
            var map = maps[i];
            if (map?._playerStats == null) continue;
            var records = map._playerStats.GetEnumerator();
            while (records.MoveNext())
            {
                string id = records.Current.Key;
                if (!string.IsNullOrEmpty(id) && map.GetPlayerTeam(id) == team) players.Add(id);
            }
        }
        return players;
    }
}

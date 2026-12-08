using System;
using System.Collections.Generic;
using System.Linq;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static readonly string[] MatchmakingMaps = { "Ancient", "Anubis", "Dust", "Inferno", "Mirage", "Nuke", "Overpass" };
    private sealed class MatchPlayer
    {
        public Player Player;
        public int Team, Kills, Deaths, Assists, Hs, Damage, FirstKills;
        public float Rating(int rounds) => (float)(.35 + .45 * Kills / rounds + .25 * Damage / (85d * rounds) +
            .20 * (1 - (double)Deaths / rounds) + .1 * Assists / rounds);
    }
    private sealed record MatchRound(int Number, int Winner, bool OwnCt, int OwnAlive, int OppAlive);
    private sealed record MatchDetails(MatchPlayer[] Players, MatchRound[] Rounds, Player Captain0, Player Captain1)
    {
        public MatchPlayer Mvp => Players.OrderByDescending(p => p.Damage).ThenByDescending(p => p.Kills)
            .ThenBy(p => p.Player.Id, StringComparer.Ordinal).First();
        public string TeamName(int team) => "team_" + (team == 0 ? Captain0 : Captain1).Nick;
    }

    private static MapResult[] SimulatedFaceitMaps(Player player, long day, long start, string slot)
    {
        uint seed = 2166136261;
        foreach (char c in (slot ?? "") + "|" + player.Id) seed = unchecked((seed ^ c) * 16777619);
        var matches = new List<MapResult>(30);
        // Stable ordering prevents a change in database enumeration from changing the lobby.
        var pool = leaderboard.Where(p => p.Id != player.Id && p.Region == player.Region)
            .OrderBy(p => Math.Abs(p.Elo - player.Elo)).ThenBy(p => p.Id, StringComparer.Ordinal).Take(100).ToArray();
        if (pool.Length < 9) pool = leaderboard.Where(p => p.Id != player.Id)
            .OrderBy(p => Math.Abs(p.Elo - player.Elo)).ThenBy(p => p.Id, StringComparer.Ordinal).Take(100).ToArray();
        if (pool.Length < 9) return Array.Empty<MapResult>();
        for (long date = day; date >= Math.Max(0, start - 14) && matches.Count < 30; date--)
            for (int game = 1; game >= 0 && matches.Count < 30; game--)
            {
                var random = new Random(unchecked((int)(seed ^ ((uint)date * 2654435761u) ^ ((uint)game * 2246822519u))));
                var candidates = pool.ToArray();
                for (int i = candidates.Length - 1; i > 0; i--) { int j = random.Next(i + 1); (candidates[i], candidates[j]) = (candidates[j], candidates[i]); }
                var lobby = new MatchPlayer[10];
                lobby[0] = new MatchPlayer { Player = player, Team = 0 };
                for (int i = 1; i < 10; i++) lobby[i] = new MatchPlayer { Player = candidates[i - 1], Team = i < 5 ? 0 : 1 };
                matches.Add(SimulateLobby(lobby, date, random));
            }
        return matches.ToArray();
    }

    private static MapResult SimulateLobby(MatchPlayer[] lobby, long date, Random random, int modelVersion = 1, bool strengthReady = false)
    {
                if (modelVersion >= 1 && !strengthReady)
                    foreach (var p in lobby) p.Player = p.Player with { Rating = FaceitCombatStrength(p.Player) };
                string map = MatchmakingMaps[random.Next(MatchmakingMaps.Length)];
                int[] score = new int[2];
                double[] economy = { .5, .5 };
                var rounds = new List<MatchRound>();
                bool startsCt = random.Next(2) == 0;
                // MR12, then MR3 overtime; a bounded sudden-death finish guarantees termination.
                while (true)
                {
                    int n = rounds.Count;
                    bool ct = n < 24 ? (n < 12 ? startsCt : !startsCt) : (((n - 24) / 3) % 2 == 0 ? startsCt : !startsCt);
                    if (n == 12 || n >= 24 && (n - 24) % 3 == 0) economy[0] = economy[1] = .5;
                    var alive = new[] { lobby.Take(5).ToList(), lobby.Skip(5).ToList() };
                    while (alive[0].Count > 0 && alive[1].Count > 0)
                    {
                        double strength0 = alive[0].Average(p => Math.Max(1, p.Player.Rating));
                        double strength1 = alive[1].Average(p => Math.Max(1, p.Player.Rating));
                        double chance = Math.Clamp(.5 + (strength0 - strength1) / 80 + (economy[0] - economy[1]) * .12 + (ct ? .025 : -.025), .18, .82);
                        int team;
                        MatchPlayer duelist0 = null, duelist1 = null;
                        if (modelVersion >= 1)
                        {
                            duelist0 = alive[0][random.Next(alive[0].Count)];
                            duelist1 = alive[1][random.Next(alive[1].Count)];
                            chance = Math.Clamp(.5 + (duelist0.Player.Rating - duelist1.Player.Rating) / 22 +
                                (economy[0] - economy[1]) * .08 + (ct ? .02 : -.02), .12, .88);
                        }
                        team = random.NextDouble() < chance ? 0 : 1;
                        var killer = modelVersion >= 1 ? (team == 0 ? duelist0 : duelist1) : alive[team][random.Next(alive[team].Count)];
                        var victim = modelVersion >= 1 ? (team == 0 ? duelist1 : duelist0) : alive[1 - team][random.Next(alive[1 - team].Count)];
                        if (alive[0].Count + alive[1].Count == 10) killer.FirstKills++;
                        killer.Kills++; victim.Deaths++;
                        if (random.NextDouble() < .48) killer.Hs++;
                        int assistDamage = 0;
                        if (alive[team].Count > 1 && random.NextDouble() < .32)
                        {
                            var helpers = alive[team].Where(p => p != killer).ToArray();
                            var helper = helpers[random.Next(helpers.Length)];
                            helper.Assists++; assistDamage = random.Next(15, 50); helper.Damage += assistDamage;
                        }
                        killer.Damage += 100 - assistDamage;
                        alive[1 - team].Remove(victim);
                    }
                    int winner = alive[0].Count > 0 ? 0 : 1;
                    score[winner]++;
                    economy[winner] = Math.Min(1, economy[winner] + .25);
                    economy[1 - winner] = Math.Max(0, economy[1 - winner] - .15);
                    rounds.Add(new MatchRound(n + 1, winner, ct, alive[0].Count, alive[1].Count));
                    if (n < 24 && Math.Max(score[0], score[1]) >= 13) break;
                    if (n >= 24 && Math.Max(score[0], score[1]) >= 16 + 3 * ((n - 24) / 6)) break;
                    if (n >= 83 && score[0] != score[1]) break;
                }
                var own = lobby[0];
                return new MapResult(new DateTime(date * TimeSpan.TicksPerDay), map, score[0] > score[1], score[0], score[1],
                    own.Kills, own.Deaths, own.Assists, own.Hs, own.Damage, rounds.Count, own.Rating(rounds.Count))
                    { Detail = new MatchDetails(lobby, rounds.ToArray(), lobby[random.Next(5)].Player, lobby[5 + random.Next(5)].Player) };
    }
}



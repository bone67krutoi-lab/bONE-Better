using System;
using System.Collections.Generic;
using System.Linq;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private sealed record FaceitTotals(long Maps = 0, long Wins = 0, long Kills = 0, long Deaths = 0,
        long Assists = 0, long Headshots = 0, long Damage = 0, long Rounds = 0, double RatingSum = 0)
    {
        public double Kd => Deaths > 0 ? (double)Kills / Deaths : Kills;
        public double Adr => Rounds > 0 ? (double)Damage / Rounds : 0;
        public double Rating => Maps > 0 ? RatingSum / Maps : 0;
    }
    private static FaceitTotals TotalsFromMaps(MapResult[] maps)
    {
        var total = new FaceitTotals();
        foreach (var m in maps) total = total with { Maps = total.Maps + 1, Wins = total.Wins + (m.Won ? 1 : 0),
            Kills = total.Kills + m.Kills, Deaths = total.Deaths + m.Deaths, Assists = total.Assists + m.Assists,
            Headshots = total.Headshots + m.Hs, Damage = total.Damage + m.Damage, Rounds = total.Rounds + m.Rounds, RatingSum = total.RatingSum + m.Rating };
        return total;
    }
    private static void AccumulateCareer(LadderState state, MapResult match)
    {
        foreach (var p in match.Detail.Players)
        {
            state.Career.TryGetValue(p.Player.Id, out var previous);
            var t = previous ?? new FaceitTotals();
            bool win = p.Team == 0 ? match.Won : !match.Won;
            state.Career[p.Player.Id] = t with { Maps = t.Maps + 1, Wins = t.Wins + (win ? 1 : 0),
                Kills = t.Kills + p.Kills, Deaths = t.Deaths + p.Deaths, Assists = t.Assists + p.Assists,
                Headshots = t.Headshots + p.Hs, Damage = t.Damage + p.Damage, Rounds = t.Rounds + match.Rounds,
                RatingSum = t.RatingSum + p.Rating(match.Rounds) };
        }
    }
    private static void EnsureCareerTotals(LadderState state)
    {
        if (state.CareerReady) return;
        state.Career.Clear();
        state.CareerFrom = state.Games.Count > 0 ? state.Games.Min(g => g.Day) : state.Day + 1;
        var players = state.Players.ToDictionary(p => p.Id);
        foreach (var game in state.Games)
        {
            var lobby = game.Ids.Select((id,i) => new MatchPlayer { Player = players[id] with { Rating = game.Ratings[i], Elo = game.StartingElo[i] }, Team = i < 5 ? 0 : 1 }).ToArray();
            AccumulateCareer(state, SimulateLobby(lobby, game.Day, new Random(game.Seed), game.ModelVersion, true));
        }
        state.CareerReady = true;
    }
}

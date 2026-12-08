using System;
using System.Collections.Generic;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private static readonly Dictionary<string,(long From,long Until)> tournamentActivity = new(StringComparer.Ordinal);
    private static void CaptureTournamentActivity(long day)
    {
        tournamentActivity.Clear();
        var tournaments = DataTournaments.ActiveTournaments?.TryCast<Il2CppSystem.Collections.Generic.List<DataTournament>>();
        if (tournaments == null) return;
        foreach (var t in tournaments.ToArray())
        {
            if (t == null || t.State != TournamentState.InProgress || t.Participants == null) continue;
            long from = t.DateStart.Ticks / TimeSpan.TicksPerDay, until = t.DateEnd.Ticks / TimeSpan.TicksPerDay;
            if (day < from || day > until) continue;
            var participants = new List<string>();
            foreach (var pair in t.Participants) if (pair.Value?.IsActive == true) participants.Add(pair.Key);
            foreach (string participant in participants)
            {
                var roster = TournamentRoster.Read(participant, t.Id);
                var ids = new HashSet<string>(StringComparer.Ordinal);
                if (roster != null)
                {
                    foreach (string id in roster.Players) if (id != roster.Replaces) ids.Add(id);
                    if (!string.IsNullOrEmpty(roster.StandIn)) ids.Add(roster.StandIn);
                }
                else
                {
                    var team = DataBase<DataTeams, DataTeam>.Get(participant);
                    if (team?.MainSquad != null) foreach (string id in team.MainSquad) ids.Add(id);
                }
                foreach (string id in ids)
                {
                    if (tournamentActivity.TryGetValue(id, out var previous))
                        tournamentActivity[id] = (Math.Min(from, previous.From), Math.Max(until, previous.Until));
                    else tournamentActivity[id] = (from, until);
                }
            }
        }
    }
}



using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class MonthlyProspects
{
    private sealed class Season
    {
        internal int Maps, Rounds, Kills, Deaths;
        internal double WeightedRating;
        internal readonly HashSet<string> Events = new(StringComparer.Ordinal);
    }

    private static readonly Dictionary<string, Season> Players = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, HashSet<string>> PremierTeams = new(StringComparer.Ordinal);
    private static DateTime periodStart, periodEnd;
    private static readonly Dictionary<string,int> PremierMaps=new(StringComparer.Ordinal);
    private static string scope;
    private static IntPtr owner;
    private static List<DataTournament> events;
    private static List<string> currentMatches;
    private static int tournamentIndex, matchIndex;
    private static bool finished;
    internal static bool IsFinished => finished;
    private static Func<Il2CppObjectBase, string, List<(string Key, IntPtr Value)>> teamStats;
    private static Func<Il2CppObjectBase, Il2CppObjectBase, List<(string Key, IntPtr Value)>> mapPlayers;

    internal static void Attach(EmSkinUi ui)
    {
        var raw = ui.Type("RawRead");
        teamStats = HarmonyLib.AccessTools.Method(raw, "StringKeyDict")
            .CreateDelegate<Func<Il2CppObjectBase, string, List<(string, IntPtr)>>>();
        mapPlayers = HarmonyLib.AccessTools.Method(raw, "TeamMapPlayers")
            .CreateDelegate<Func<Il2CppObjectBase, Il2CppObjectBase, List<(string, IntPtr)>>>();
    }

    internal static void Tick(EmSkinUi ui, DataTeam team, DateTime today, Il2CppSystem.Collections.Generic.List<string> ledger)
    {
        if(!DueMonth(today,new DateTime(GlobalValues.StartGameDate.Ticks))){finished=true;return;}
        periodEnd=new DateTime(today.Year,today.Month,1); periodStart=periodEnd.AddMonths(-1);
        int year=periodStart.Year;
        string marker = $"better-monthly-prospects-t2-v2|{periodStart:yyyy-MM}";
        string key = SlotController.CurrentSlot + "|" + marker;
        if (scope != key || owner != team.Pointer)
        {
            scope = key;
            owner = team.Pointer;
            Players.Clear();PremierMaps.Clear();
            PremierTeams.Clear();
            events = null;
            currentMatches = null;
            tournamentIndex = matchIndex = 0;
            finished = ledger.Contains(marker);
        }
        if (finished || mapPlayers == null || teamStats == null) return;

        if (events == null)
        {
            if (ui.Call("HomeData", "OfYear", year) is not List<DataTournament> calendar || calendar.Count == 0) return;
            if(periodStart.AddMonths(-2).Year!=year && ui.Call("HomeData","OfYear",year-1) is List<DataTournament> older) calendar=calendar.Concat(older).ToList();
            long windowStart = periodStart.AddMonths(-2).Ticks, windowEnd = periodEnd.Ticks;
            events = calendar.Where(t => t != null && t.Tier is TournamentType.T2 or TournamentType.T1 or TournamentType.Major &&
                t.MatchIdList?.Count > 0 && t.DateEnd.Ticks >= windowStart && t.DateStart.Ticks < windowEnd).ToList();
        }

        var budget = Stopwatch.StartNew();
        while (tournamentIndex < events.Count && budget.ElapsedMilliseconds < 6)
        {
            var tournament = events[tournamentIndex];
            if (currentMatches == null)
            {
                currentMatches = new List<string>();
                foreach (string id in tournament.MatchIdList) currentMatches.Add(id);
            }
            if (matchIndex >= currentMatches.Count)
            {
                tournamentIndex++;
                matchIndex = 0;
                currentMatches = null;
                continue;
            }
            string matchId = currentMatches[matchIndex++];
            try
            {
                var match = ResultRecovery.ReadMatch(matchId);
                if (match == null || !match.IsMatchOver || match.Date.Ticks < periodStart.AddMonths(-2).Ticks || match.Date.Ticks >= periodEnd.Ticks) continue;
                if (tournament.Tier == TournamentType.T2 && match.Date.Ticks>=periodStart.Ticks && match.Date.Ticks>=GlobalValues.StartGameDate.Date.Ticks) Collect(match, tournament.Id);
                else if (tournament.Tier is TournamentType.T1 or TournamentType.Major && match.QuanMaps > 0)
                {
                    CountPremierPlayers(match);
                    PlayedPremier(match.Team1Id, tournament.Id);
                    PlayedPremier(match.Team2Id, tournament.Id);
                }
            }
            catch (Exception ex)
            {
                BetterPlugin.Instance.Log.LogDebug($"[Better/Prospects] Skipped archived match {matchId}: {ex.Message}");
            }
        }
        if (tournamentIndex < events.Count) return;
        Publish(year);
        ledger.Add(marker);
        finished = true;
        events = null;
        Players.Clear();
        PremierTeams.Clear();
    }

    internal static bool DueMonth(DateTime today,DateTime careerStart) => new DateTime(today.Year,today.Month,1)>new DateTime(careerStart.Year,careerStart.Month,1);
    internal static bool Eligible(int age,int maps,double rating,int events,bool tierOne,int premierMaps) =>
        age<23 && age>=0 && maps>=3 && double.IsFinite(rating) && rating>0 &&
        events>0 && !tierOne && premierMaps<6;
    private static void CountPremierPlayers(DataMatch match)
    {
        if(match.MapStats==null)return;
        foreach(var map in match.MapStats){
            if(map==null)continue;
            foreach(var (_,side) in teamStats(map,"_teamStats")){
                if(side==IntPtr.Zero)continue;
                foreach(var (player,pointer) in mapPlayers(new TeamMapStats(side),map))
                    if(pointer!=IntPtr.Zero && !string.IsNullOrEmpty(player) && (new MapRecord(pointer).RoundResults?.Count ?? 0)>0)
                        PremierMaps[player]=PremierMaps.GetValueOrDefault(player)+1;
            }
        }
    }
    private static void PlayedPremier(string id, string tournament)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (!PremierTeams.TryGetValue(id, out var seen)) PremierTeams.Add(id, seen = new(StringComparer.Ordinal));
        seen.Add(tournament);
    }

    private static void Collect(DataMatch match, string tournamentId)
    {
        var maps = match.MapStats;
        if (maps == null) return;
        for (int i = 0; i < maps.Count; i++)
        {
            var map = maps[i];
            if (map == null) continue;
            foreach (var (_, side) in teamStats(map, "_teamStats"))
            {
                if (side == IntPtr.Zero) continue;
                foreach (var (player, pointer) in mapPlayers(new TeamMapStats(side), map))
                {
                    if (pointer == IntPtr.Zero || string.IsNullOrEmpty(player)) continue;
                    var record = new MapRecord(pointer);
                    int rounds = record.RoundResults?.Count ?? 0;
                    if (rounds == 0) continue;
                    float rating = record.GetImpactRating();
                    if (!float.IsFinite(rating) || rating <= 0) continue;
                    if (!Players.TryGetValue(player, out var stats)) Players.Add(player, stats = new Season());
                    stats.Maps++;
                    stats.Rounds += rounds;
                    stats.Kills += record.Kills;
                    stats.Deaths += record.Deaths;
                    stats.WeightedRating += rating * rounds;
                    stats.Events.Add(tournamentId);
                }
            }
        }
    }

    private static void Publish(int year)
    {
        var teams = DataBase<DataTeams, DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        var ranked = new List<DataTeam>();
        if (teams != null)
            foreach (var team in teams) if (team != null && team.ERS > 0) ranked.Add(team);
        var established = ranked.OrderByDescending(t => t.ERS).Take(20).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        var candidates = new List<(DataPlayer Player, Season Stats, double Rating)>();
        foreach (var (id, stats) in Players)
        {
            double rating = stats.WeightedRating / stats.Rounds;
            var p = DataBase<DataPlayers, DataPlayer>.Get(id);
            if (p == null || p.Retired || p.Age >= 23) continue;
            string team = p.TeamId ?? "";
            bool tierOne=established.Contains(team) || PremierTeams.TryGetValue(team,out var prior) && prior.Count>=3;
            if(!Eligible(p.Age,stats.Maps,rating,stats.Events.Count,tierOne,PremierMaps.GetValueOrDefault(id)))continue;
            candidates.Add((p, stats, rating));
        }

        var winners = candidates.OrderByDescending(x => x.Rating).ThenByDescending(x => x.Stats.Maps)
            .ThenBy(x => x.Player.Id, StringComparer.Ordinal).Take(25).ToArray();
        if (winners.Length == 0) return;
        var culture = ModLocale.Culture;
        var rows = winners.Select((x, i) =>
        {
            double kd = (double)x.Stats.Kills / Math.Max(1, x.Stats.Deaths);
            return ModLocale.Russian
                ? $"{i + 1}. {x.Player.Nick} · {x.Player.Age} лет · {x.Stats.Maps} карт · K/D {kd.ToString("0.00", culture)} · Рейтинг {x.Rating.ToString("0.00", culture)}"
                : $"{i + 1}. {x.Player.Nick} · {x.Player.Age} y.o. · {x.Stats.Maps} maps · K/D {kd.ToString("0.00", culture)} · Rating {x.Rating.ToString("0.00", culture)}";
        });
        var mail = new DataEmail(EmailAuthorFactory.CreateNews(NewsSource.EMTV), true, new AcknowledgementContent())
            { Date = GlobalValues.CurrentDate, IsRead = false };
        mail.WithSubject(ModLocale.Pick($"Проспекты месяца · топ-{winners.Length} · {periodStart:MM.yyyy}",
            $"Monthly prospects · top {winners.Length} · {periodStart:MM.yyyy}"));
        mail.WithBodyBeforeContent(
            ModLocale.Pick($"{periodStart:dd.MM.yyyy} — {periodEnd.AddDays(-1):dd.MM.yyyy} · тир-2 / тир-1.5, без игроков тир-1\n\n",
                $"{periodStart:dd.MM.yyyy} — {periodEnd.AddDays(-1):dd.MM.yyyy} · tier-2 / tier-1.5, excluding tier-1 players\n\n") +
            string.Join("\n", rows));
        mail.WithBodyAfterContent(TalentReportMail.Encode(winners.Select(x =>
            new TalentReportMail.PlayerIdentity(x.Player.Id, x.Player.Country, x.Player.TeamId)).ToArray()));
        mail.WithActiveState();
        DataEmails.Add(mail);
    }
}




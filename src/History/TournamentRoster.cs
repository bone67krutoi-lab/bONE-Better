using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class TournamentRoster
{
    internal sealed record Entry(string[] Players, string StandIn, bool FromMatches, string Replaces = "");
    private const int Five = 5;
    private static readonly string[] DirectInvitePrefixes = { "Приглашение", "Добро пожаловать", "Invitation", "You are invited", "Welcome" };
    private static bool active;
    [ThreadStatic] private static DataMatch preparing;
    [ThreadStatic] private static DataTeam lockedTeam;
    [ThreadStatic] private static string cachedTeamId;
    [ThreadStatic] private static string cachedAcademyId;
    [ThreadStatic] private static IntPtr cachedUserTeamPtr;
    [ThreadStatic] private static long cachedTeamTick = -1;
    internal static bool PreparingMatch => preparing != null;

    private readonly record struct MatchScope(DataMatch PreviousMatch, DataTeam PreviousLock,
        DataTeam Team, Il2CppSystem.Collections.Generic.List<string> OriginalSquad);

    internal static void Attach(Harmony patches)
    {
        HarmonyMethod Hook(string name) => new(typeof(TournamentRoster), name);
        patches.Patch(AccessTools.Method(typeof(DataEmails), "Add"), postfix: Hook(nameof(MailAdded)));
        foreach (string method in new[] { "PrepareSquadsForMatch", "ResolveSeries", "ForceSeries",
            "TryResolveForfeit", "GenerateSeriesMaps", "BuildTacticsRecorder" })
            patches.Patch(AccessTools.Method(typeof(MatchesEngine), method),
                prefix: Hook(nameof(Preparing)), finalizer: Hook(nameof(Prepared)));
        patches.Patch(AccessTools.Method(typeof(MatchWatch), "Start"),
            prefix: Hook(nameof(Preparing)), finalizer: Hook(nameof(Prepared)));
        foreach (string method in new[] { "Init", "AfterVersus" })
            patches.Patch(AccessTools.Method(typeof(CreateSimulation), method),
                prefix: Hook(nameof(PreparingCurrent)), finalizer: Hook(nameof(Prepared)));
        patches.Patch(AccessTools.Method(typeof(DataTeam), "EnsureMainSquadFilled"),
            prefix: Hook(nameof(AllowAutoFill)));
        patches.Patch(AccessTools.Method(typeof(DataTeam), "NextBenchManForTheFive"),
            postfix: Hook(nameof(PreferStandIn)));
        active = true;
    }

    internal static bool Applies(DataTournament tournament) => tournament != null;

    internal static bool CanSelectStandIn(DataTournament tournament) =>
        tournament != null && tournament.State != TournamentState.Finished &&
        GlobalValues.CurrentDate.Date.Ticks <= tournament.DateEnd.Date.Ticks;

    private static string Key(string teamId, string tournamentId) =>
        "better-tournament-roster:" + teamId + ":" + tournamentId;

    internal static Entry Read(string teamId, string tournamentId)
    {
        if (string.IsNullOrEmpty(teamId) || string.IsNullOrEmpty(tournamentId)) return null;
        var history = DataBase<PlayerStatsDatabase, EntityStats>.Get(Key(teamId, tournamentId))?._tournamentHistory;
        if (history == null || history.Count == 0) return null;
        try
        {
            var entry = JsonSerializer.Deserialize<Entry>(history[0]);
            return entry?.Players != null ? entry : null;
        }
        catch (JsonException) { return null; }
    }

    private static void Write(string teamId, string tournamentId, Entry entry)
    {
        string key = Key(teamId, tournamentId);
        string json = JsonSerializer.Serialize(entry);
        var stats = DataBase<PlayerStatsDatabase, EntityStats>.Get(key);
        if (stats == null)
        {
            stats = new EntityStats(key);
            DataBase<PlayerStatsDatabase, EntityStats>.Add(stats);
        }
        var history = stats._tournamentHistory ??= new();
        if (history.Count == 0) history.Add(json);
        else history[0] = json;
    }

    internal static Entry Get(DataTournament tournament, DataTeam team, long cutoff)
    {
        var saved = Read(team.Id, tournament.Id);
        if (tournament.Tier != TournamentType.Major && tournament.State != TournamentState.Finished)
        {
            var lineup = Capture(tournament, team, cutoff);
            if (saved == null) return lineup;
            var reserve = string.IsNullOrEmpty(saved.StandIn) ? null : DataBase<DataPlayers, DataPlayer>.Get(saved.StandIn);
            if (!OnBench(team, lineup, reserve)) return lineup;
            return lineup with { StandIn = saved.StandIn, Replaces = lineup.Players.Contains(saved.Replaces) ? saved.Replaces : "" };
        }
        if (saved != null) return saved;
        var entry = Capture(tournament, team, cutoff);
        if (CanSelectStandIn(tournament)) Save(tournament, team, entry);
        return entry;
    }

    internal static void Save(DataTournament tournament, DataTeam team, Entry entry) => Write(team.Id, tournament.Id, entry);

    internal static bool Registered(string tournamentId, string teamId, string playerId)
    {
        var entry = Read(teamId, tournamentId);
        return entry != null && (entry.Players.Contains(playerId) || entry.StandIn == playerId);
    }

    internal static Entry ForStickerPayout(DataTournament tournament, string teamId)
    {
        var saved = Read(teamId, tournament.Id);
        if (saved != null) return saved;
        var team = GlobalValues.DataTeam;
        if (team?.Id != teamId) return null;

        // Careers created before roster snapshots use the date on the original invitation.
        var emails = DataEmails.Emails;
        long invited = long.MaxValue;
        for (int i = (emails?.Count ?? 0) - 1; i >= 0; i--)
        {
            var email = emails[i];
            if (email?.Author?.Type != EmailAuthorType.Tournament || email.Author.AuthorId != tournament.Id) continue;
            if (email.Date.Ticks <= 0 || email.Date.Ticks > tournament.DateStart.Ticks ||
                ForMail(email)?.Id != tournament.Id || email.Content?.TryCast<TournamentRegistrationContent>()?.ForAcademy == true) continue;
            invited = Math.Min(invited, email.Date.Ticks);
        }
        var entry = Capture(tournament, team, invited == long.MaxValue ? tournament.DateStart.Ticks : invited);
        // Without five recorded series, keep the base game's payout for old saves.
        if (!entry.FromMatches || entry.Players.Length != Five) return null;
        Save(tournament, team, entry);
        return entry;
    }

    private static void MailAdded(DataEmail __0)
    {
        if (!active || GlobalValues.IsDefaultDB || __0?.IsIncoming != true) return;
        try
        {
            var invite = __0.Content?.TryCast<TournamentRegistrationContent>();
            var tournament = ForMail(__0);
            if (!Applies(tournament)) return;
            var team = invite?.ForAcademy == true ? GlobalValues.DataTeam?.GetAcademyTeam() : GlobalValues.DataTeam;
            if (team != null && tournament.Tier == TournamentType.Major && Read(team.Id, tournament.Id) == null)
                Save(tournament, team, Capture(tournament, team, __0.Date.Ticks));
        }
        catch (Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Roster] " + e.GetBaseException().Message); }
    }

    internal static DataTournament ForMail(DataEmail email)
    {
        if (email?.IsIncoming != true) return null;
        var content = email.Content;
        if (content != null) return content.TryCast<TournamentRegistrationContent>()?.TournamentData;
        if (email.Author?.Type != EmailAuthorType.Tournament) return null;
        string title = email.Subject ?? "";
        // EMSkin sends some direct invites as plain tournament mail.
        if (!DirectInvitePrefixes.Any(prefix => title.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))) return null;
        string id = email.Author.AuthorId;
        return string.IsNullOrEmpty(id) ? null : ChunkedStorage<DataTournaments,DataTournament>.Get(id);
    }

    private static Entry Capture(DataTournament tournament, DataTeam team, long cutoff)
    {
        var current = team.GetMainSquadPlayers()?.ToArray()
            .Where(player => player != null && !player.Retired)
            .Select(player => player.Id).Distinct(StringComparer.Ordinal).Take(Five).ToArray() ?? Array.Empty<string>();
        if (tournament.Tier != TournamentType.Major) return new Entry(current, "", false);
        if (tournament.DateStart.Ticks > 0) cutoff = Math.Min(cutoff, tournament.DateStart.Ticks - 1);
        var history = DataBase<TeamStatsDatabase, EntityStats>.Get(team.Id)?.OverAll?._matchHistory;
        var series = new List<string[]>(Five);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = (history?.Count ?? 0) - 1; i >= 0 && series.Count < Five; i--)
        {
            string id = history[i];
            if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
            var match = ResultRecovery.ReadMatch(id);
            if (match == null || !match.IsMatchOver || match.ByTechicalIssue || match.Date.Ticks > cutoff ||
                string.IsNullOrEmpty(match.TournamentId) || (match.Team1Id != team.Id && match.Team2Id != team.Id)) continue;
            var players = MajorStickerEligibility.Players(match, team.Id);
            if (players.Count > 0) series.Add(players.ToArray());
        }
        return new Entry(Pick(series, current), "", series.Count == Five);
    }

    // A substitute who appeared once cannot displace a player who played all five.
    // With incomplete archive data, fill any remaining slots from the current starters.
    internal static string[] Pick(IReadOnlyList<string[]> recent, string[] current)
    {
        var form = new Dictionary<string, (int Games, int Last)>(StringComparer.Ordinal);
        for (int i = 0; i < recent.Count && i < Five; i++)
            foreach (var id in recent[i].Distinct(StringComparer.Ordinal))
            {
                var entry = form.GetValueOrDefault(id);
                form[id] = (entry.Games + 1, entry.Games == 0 ? i : entry.Last);
            }
        return form.OrderByDescending(row => row.Value.Games).ThenBy(row => row.Value.Last)
            .ThenBy(row => Array.IndexOf(current, row.Key) < 0 ? Five : Array.IndexOf(current, row.Key))
            .ThenBy(row => row.Key, StringComparer.Ordinal).Select(row => row.Key)
            .Concat(current).Distinct(StringComparer.Ordinal).Take(Five).ToArray();
    }

    internal static bool OnBench(DataTeam team, Entry entry, DataPlayer player) =>
        player != null && !player.Retired && player.TeamId == team.Id &&
        team.MainSquad?.Contains(player.Id) != true && !entry.Players.Contains(player.Id);

    private static void Preparing(DataMatch __0, out MatchScope __state)
    {
        __state = new MatchScope(preparing, lockedTeam, null, null);
        if (__0 == null || preparing?.Pointer == __0.Pointer) return;
        preparing = __0;
        lockedTeam = null;
        var userTeam = GlobalValues.DataTeam;
        if (userTeam == null || string.IsNullOrEmpty(__0.TournamentId) || __0.IsMatchOver) return;
        long todayTick = GlobalValues.CurrentDate.Date.Ticks;
        if (userTeam.Pointer != cachedUserTeamPtr || todayTick != cachedTeamTick)
        {
            cachedUserTeamPtr = userTeam.Pointer;
            cachedTeamTick = todayTick;
            cachedTeamId = userTeam.Id;
            cachedAcademyId = userTeam.GetAcademyTeam()?.Id;
        }
        string t1 = __0.Team1Id;
        string t2 = __0.Team2Id;
        DataTeam team;
        if (t1 == cachedTeamId || t2 == cachedTeamId)
            team = userTeam;
        else if (!string.IsNullOrEmpty(cachedAcademyId) && (t1 == cachedAcademyId || t2 == cachedAcademyId))
            team = userTeam.GetAcademyTeam();
        else
            return;
        if (team == null) return;
        var tournament = ChunkedStorage<DataTournaments, DataTournament>.Get(__0.TournamentId);
        if (!Applies(tournament)) return;
        var entry = Get(tournament, team, tournament.DateStart.Ticks);
        if (entry?.Players.Length != Five) return;

        var original = team.MainSquad;
        var replacement = new Il2CppSystem.Collections.Generic.List<string>();
        var reserve = string.IsNullOrEmpty(entry.StandIn) ? null : DataBase<DataPlayers, DataPlayer>.Get(entry.StandIn);
        bool canSubstitute = Fieldable(team, reserve) && !entry.Players.Contains(reserve.Id);
        foreach (string id in entry.Players)
        {
            var player = DataBase<DataPlayers, DataPlayer>.Get(id);
            bool chosen = !string.IsNullOrEmpty(entry.Replaces);
            if (canSubstitute && (chosen ? id == entry.Replaces : !Fieldable(team, player)))
            {
                replacement.Add(entry.StandIn);
                canSubstitute = false;
            }
            else if (Fieldable(team, player))
                replacement.Add(id);
        }
        // Departures and newly signed stand-ins can leave an old registration
        // snapshot short. Complete the match squad from the club's available
        // players, rather than passing an incomplete five to forfeit detection.
        if (replacement.Count < Five)
        {
            var available = team.GetMainSquadThenBench();
            if (available != null)
                foreach (var player in available)
                {
                    if (replacement.Count >= Five) break;
                    if (Fieldable(team, player) && !replacement.Contains(player.Id)) replacement.Add(player.Id);
                }
        }
        __state = __state with { Team = team, OriginalSquad = original };
        team._MainSquad_k__BackingField = replacement;
        lockedTeam = team;
    }

    private static bool Fieldable(DataTeam team, DataPlayer player) =>
        player != null && !player.Retired && player.TeamId == team.Id &&
        player.PhysicalStatus?.CurrentStatus is PhysicalStatusType.Active or PhysicalStatusType.OnEvent;

    private static void PreparingCurrent(out MatchScope __state) => Preparing(GlobalValues.CurrentMatch, out __state);

    private static void Prepared(MatchScope __state)
    {
        if (__state.Team != null) __state.Team._MainSquad_k__BackingField = __state.OriginalSquad;
        preparing = __state.PreviousMatch;
        lockedTeam = __state.PreviousLock;
    }

    private static bool AllowAutoFill(DataTeam __instance) => lockedTeam?.Pointer != __instance.Pointer || (__instance.MainSquad?.Count ?? 0) < Five;

    private static void PreferStandIn(DataTeam __instance, string __0, ref string __result)
    {
        if (preparing == null || __instance == null) return;
        if (lockedTeam?.Pointer == __instance.Pointer && (__instance.MainSquad?.Count ?? 0) >= Five)
        {
            __result = null;
            return;
        }
        var team = GlobalValues.DataTeam;
        if (__instance.Id != team?.Id && __instance.Id != team?.GetAcademyTeam()?.Id) return;
        if (preparing.Team1Id != __instance.Id && preparing.Team2Id != __instance.Id) return;
        var entry = Read(__instance.Id, preparing.TournamentId);
        if (entry == null || string.IsNullOrEmpty(entry.StandIn) || entry.StandIn == __0) return;
        var player = DataBase<DataPlayers, DataPlayer>.Get(entry.StandIn);
        if (OnBench(__instance, entry, player) &&
            player.PhysicalStatus?.CurrentStatus is PhysicalStatusType.Active or PhysicalStatusType.OnEvent)
            __result = entry.StandIn;
    }
}

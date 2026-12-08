using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    // Managed-only worker: no Unity objects, native player wrappers or game RNG.
    private sealed record LadderGame(long Day, int Seed, string[] Ids, int Own, int Opp, float[] Ratings, int[] StartingElo, int ModelVersion = 0, int[] EloChanges = null);
    private sealed record RosterChange(Player[] Changed, string[] Removed);
    private sealed record RollbackArchive(Player[] InitialPlayers, Dictionary<long, RosterChange> RosterChanges);
    private sealed class LadderState
    {
        public LadderState() { }
        public int Version { get; set; } = 2;
        public long Day { get; set; }
        public Dictionary<string, FaceitTotals> Career { get; set; } = new();
        public bool CareerReady { get; set; }
        public long CareerFrom { get; set; }
        public long ArchiveFrom { get; set; }
        public int TalentBalance { get; set; }
        public long Origin { get; set; }
        public Player[] Players { get; set; }
        public Player[] InitialPlayers { get; set; }
        public string[] ActiveIds { get; set; }
        public Dictionary<long, RosterChange> RosterChanges { get; set; } = new();
        public Dictionary<string, int> Elo { get; set; } = new();
        public List<LadderGame> Games { get; set; } = new();
        public Dictionary<long, Dictionary<string, int>> Seasons { get; set; } = new();
        [System.Text.Json.Serialization.JsonIgnore]
        public bool RollbackDirty { get; set; }
    }
    private sealed record LadderView(long Day, Dictionary<string, int> Elo, LadderGame[] Games, Player[] Players,
        Dictionary<long, Dictionary<string, int>> Seasons, double Milliseconds, Dictionary<string, FaceitTotals> Career = null, long CareerFrom = 0, string ArchivePath = null, long ArchiveFrom = 0);
    private static volatile LadderView liveLadder;
    private static Task ladderWork = Task.CompletedTask;
    private static string ladderSlot;
    private static long queuedLadderDay = -1;
    private static LadderState ladderState;
    private static string ladderError;
    private static readonly Dictionary<string, LadderState> ladderStates = new();

    private static int LadderSeed(string slot, long day)
    {
        uint h = 2166136261;
        foreach (char c in slot) h = unchecked((h ^ c) * 16777619);
        return unchecked((int)(h ^ (uint)day * 2654435761u));
    }

    private static void QueueLadder(Player[] players, string slot, long day, long start, string path)
    {
        if (players.Length < 10) return;
        if (ladderSlot != slot)
        {
            // Old worker owns only its captured state/path and cannot publish to another slot.
            ladderSlot = slot; queuedLadderDay = -1; liveLadder = null;
        }
        if (queuedLadderDay == day) return;
        queuedLadderDay = day;
        string capturedSlot = slot;
        ladderWork = ladderWork.ContinueWith(_ =>
        {
            try
            {
                var state = LoadLadder(path, players, start, day);
                var clock = Stopwatch.StartNew();
                if (state.TalentBalance < 2)
                {
                    foreach (var p in players)
                        if (!importedFaceitElo.ContainsKey(DisplayNick(p)) && state.Elo.ContainsKey(p.Id))
                            state.Elo[p.Id] = Math.Max(state.Elo[p.Id], p.Elo);
                    state.TalentBalance = 2;
                }
                RecordRoster(state, players, day);
                string archive = path + ".history";
                if (state.ArchiveFrom == 0) state.ArchiveFrom = state.Games.Count > 0 ? state.Games.Min(g => g.Day) : state.Day + 1;
                if (initializedArchives.Add(archive))
                {
                    MigrateGamesAndRollback(state, archive);
                }
                AdvanceLadder(state, slot, day, (d, games) => ArchiveDay(archive, d, games));
                state.Games.RemoveAll(g => g.Day < state.Day - 1);
                WriteCompactState(path, archive, state);
                var view = new LadderView(state.Day, new(state.Elo), state.Games.ToArray(), state.Players,
                    new(state.Seasons), clock.Elapsed.TotalMilliseconds, new(state.Career), state.CareerFrom, archive, state.ArchiveFrom);
                if (ladderSlot == capturedSlot && queuedLadderDay == day) { liveLadder = view; ladderState = state; ladderError = null; }
            }
            catch (Exception e) { if (ladderSlot == capturedSlot) ladderError = e.Message; }
        }, TaskScheduler.Default);
    }

    private static void MigrateGamesAndRollback(LadderState state, string archive)
    {
        if (state.Games.Count > 0)
        {
            var byDay = new Dictionary<long, List<LadderGame>>();
            foreach (var g in state.Games)
            {
                if (!byDay.TryGetValue(g.Day, out var list)) byDay[g.Day] = list = new List<LadderGame>();
                list.Add(g);
            }
            foreach (var kv in byDay) ArchiveDay(archive, kv.Key, kv.Value);
        }
        EnsureRollbackLoaded(state, archive);
        if (state.InitialPlayers != null || (state.RosterChanges?.Count ?? 0) > 0)
            state.RollbackDirty = true;
    }

    private static void EnsureRollbackLoaded(LadderState state, string archive)
    {
        if (state.InitialPlayers != null && (state.RosterChanges?.Count ?? 0) > 0) return;
        string rbPath = Path.Combine(archive, "rollback.json.gz");
        if (!File.Exists(rbPath)) return;
        try
        {
            using var fs = File.OpenRead(rbPath);
            using var gz = new GZipStream(fs, CompressionMode.Decompress);
            var rb = JsonSerializer.Deserialize<RollbackArchive>(gz);
            if (rb == null) return;
            state.InitialPlayers ??= rb.InitialPlayers;
            if ((state.RosterChanges == null || state.RosterChanges.Count == 0) && rb.RosterChanges != null)
                state.RosterChanges = rb.RosterChanges;
        }
        catch { }
    }

    private static void WriteCompactState(string path, string archive, LadderState state)
    {
        string rbPath = Path.Combine(archive, "rollback.json.gz");
        if (state.RollbackDirty || !File.Exists(rbPath))
        {
            Directory.CreateDirectory(archive);
            var rb = new RollbackArchive(state.InitialPlayers ?? state.Players, state.RosterChanges ?? new());
            string rbTmp = rbPath + ".tmp";
            using (var rf = File.Create(rbTmp))
            using (var rzip = new GZipStream(rf, CompressionLevel.Fastest)) JsonSerializer.Serialize(rzip, rb);
            File.Move(rbTmp, rbPath, true);
            state.RollbackDirty = false;
        }
        var savedInitial = state.InitialPlayers;
        var savedChanges = state.RosterChanges;
        try
        {
            // Rollback metadata stays in .history/rollback.json.gz so CareerFiles never packs 11+ MB on every autosave.
            state.InitialPlayers = null;
            state.RosterChanges = null;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (var file = File.Create(temp))
            using (var zip = new GZipStream(file, CompressionLevel.Fastest)) JsonSerializer.Serialize(zip, state);
            File.Move(temp, path, true);
        }
        finally
        {
            state.InitialPlayers = savedInitial;
            state.RosterChanges = savedChanges ?? new();
        }
    }

    private static void QueueCompactExisting(string path, string slot)
    {
        if (!File.Exists(path) || new FileInfo(path).Length <= 1_500_000) return;
        ladderWork = ladderWork.ContinueWith(_ =>
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length <= 1_500_000) return;
                LadderState state;
                using (var file = File.OpenRead(path))
                using (var zip = new GZipStream(file, CompressionMode.Decompress))
                    state = JsonSerializer.Deserialize<LadderState>(zip);
                if (state?.Version != 2) return;
                string archive = path + ".history";
                if (state.ArchiveFrom == 0) state.ArchiveFrom = state.Games.Count > 0 ? state.Games.Min(g => g.Day) : state.Day + 1;
                if (initializedArchives.Add(archive))
                    MigrateGamesAndRollback(state, archive);
                state.Games.RemoveAll(g => g.Day < state.Day - 1);
                state.RollbackDirty = true;
                WriteCompactState(path, archive, state);
                ladderStates[path] = state;
                BetterPlugin.Instance.Log.LogInfo($"[Better/FACEIT] Compacted {Path.GetFileName(path)} for slot {slot} ({new FileInfo(path).Length / 1024} KB).");
            }
            catch (Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/FACEIT] Compact: " + e.Message); }
        }, TaskScheduler.Default);
    }

    private static LadderState LoadLadder(string path, Player[] players, long start, long day)
    {
        ladderStates.TryGetValue(path, out var state);
        if (state == null && File.Exists(path))
        {
            using var file = File.OpenRead(path);
            using var zip = new GZipStream(file, CompressionMode.Decompress);
            state = JsonSerializer.Deserialize<LadderState>(zip);
            if (state?.Version != 2) throw new InvalidDataException("Unsupported FACEIT state version");
        }
        if (state == null || state.Day > day)
        {
            if (state != null) EnsureRollbackLoaded(state, path + ".history");
            // Replaying a prior save never applies tomorrow's Elo to yesterday.
            var baseline = state != null && day >= state.Origin ? (state.InitialPlayers ?? players) : players;
            long origin = state?.Origin ?? start;
            origin = Math.Min(origin, day);
            state = new LadderState { Day = origin - 1, Origin = origin, Players = baseline, InitialPlayers = baseline,
                ActiveIds = baseline.Select(p => p.Id).ToArray(), Elo = baseline.ToDictionary(p => p.Id, p => p.Elo),
                RosterChanges = state?.RosterChanges?.Where(p => p.Key <= day).ToDictionary(p => p.Key, p => p.Value) ?? new(),
                RollbackDirty = true };
        }
        else EnsureRollbackLoaded(state, path + ".history");
        ladderStates[path] = state;
        return state;
    }

    private static void AdvanceLadder(LadderState state, string slot, long target, Action<long, List<LadderGame>> dayFinished = null)
    {
        EnsureCareerTotals(state);
        state.InitialPlayers ??= state.Players;
        state.ActiveIds ??= state.Players.Select(p => p.Id).ToArray();
        for (long day = state.Day + 1; day <= target; day++)
        {
            if (state.RosterChanges.TryGetValue(day, out var change))
            {
                var catalog = state.Players.ToDictionary(p => p.Id);
                var active = state.ActiveIds.ToHashSet(StringComparer.Ordinal);
                foreach (var p in change.Changed)
                {
                    int syncedElo = state.Elo.TryGetValue(p.Id, out int existingElo) ? existingElo : (state.Elo[p.Id] = p.Elo);
                    catalog[p.Id] = p with { Elo = syncedElo, Level = LevelFor(syncedElo) };
                    active.Add(p.Id);
                }
                foreach (var id in change.Removed) active.Remove(id);
                state.Players = catalog.Values.OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
                state.ActiveIds = active.OrderBy(id => id, StringComparer.Ordinal).ToArray();
            }
            var activeIds = state.ActiveIds.ToHashSet(StringComparer.Ordinal);
            var eligible = new List<Player>(state.Players.Length);
            for (int i = 0; i < state.Players.Length; i++)
                if (activeIds.Contains(state.Players[i].Id)) eligible.Add(state.Players[i]);
            if (eligible.Count < 10) { state.Day = day; continue; }
            if (SeasonOf(day) != SeasonOf(day - 1))
            {
                state.Seasons[SeasonOf(day - 1)] = new(state.Elo);
                foreach (string id in state.Elo.Keys.ToArray()) state.Elo[id] = 1000 + (int)((state.Elo[id] - 1000) * .8);
            }
            var rng = new Random(LadderSeed(slot, day));
            int count = rng.Next(1710, 2851);
            var pools = eligible.GroupBy(p => p.Region).Where(g => g.Count() >= 10)
                .Select(g => g.OrderBy(p => state.Elo[p.Id]).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray()).ToArray();
            if (pools.Length == 0) pools = new[] { eligible.OrderBy(p => state.Elo[p.Id]).ToArray() };
            var dayGames = new List<LadderGame>(count);
            for (int game = 0; game < count; game++)
            {
                var pool = pools[rng.Next(pools.Length)];
                int from = rng.Next(Math.Max(1, pool.Length - 9));
                int span = Math.Min(50, pool.Length - from);
                var indices = PickFaceitLobby(pool, from, span, day, rng);
                var lobby = new MatchPlayer[10];
                var gameIds = new string[10];
                var gameRatings = new float[10];
                var startingElo = new int[10];
                double elo0Sum = 0, elo1Sum = 0;
                for (int i = 0; i < 10; i++)
                {
                    var picked = pool[indices[i]];
                    int currentElo = state.Elo[picked.Id];
                    startingElo[i] = currentElo;
                    gameIds[i] = picked.Id;
                    gameRatings[i] = picked.Rating;
                    if (i < 5) elo0Sum += currentElo;
                    else elo1Sum += currentElo;
                    lobby[i] = new MatchPlayer { Player = picked with { Elo = currentElo, Level = LevelFor(currentElo) }, Team = i < 5 ? 0 : 1 };
                }
                int seed = rng.Next();
                var result = SimulateLobby(lobby, day, new Random(seed));
                AccumulateCareer(state, result);
                double elo0 = elo0Sum * 0.2;
                double elo1 = elo1Sum * 0.2;
                double expected = 1 / (1 + Math.Pow(10, (elo1 - elo0) / 400));
                double team0Sum = 0, team1Sum = 0;
                for (int i = 0; i < 5; i++) team0Sum += lobby[i].Rating(result.Rounds);
                for (int i = 5; i < 10; i++) team1Sum += lobby[i].Rating(result.Rounds);
                double[] teamRatings = { team0Sum * 0.2, team1Sum * 0.2 };
                var changes = new int[10];
                for (int i = 0; i < lobby.Length; i++)
                {
                    var p = lobby[i];
                    bool won = p.Team == 0 ? result.Won : !result.Won;
                    int adjustment = FaceitEloRules.Change(won, p.Team == 0 ? expected : 1 - expected, p.Rating(result.Rounds), teamRatings[p.Team]);
                    state.Elo[p.Player.Id] = Math.Max(100, startingElo[i] + adjustment);
                    changes[i] = state.Elo[p.Player.Id] - startingElo[i];
                }
                var entry = new LadderGame(day, seed, gameIds, result.OwnScore, result.OppScore, gameRatings, startingElo, 1, changes);
                state.Games.Add(entry);
                dayGames.Add(entry);
            }
            state.Day = day;
            dayFinished?.Invoke(day, dayGames);
            state.Games.RemoveAll(g => g.Day < day - 1);
        }
    }

    private static MapResult[] SharedFaceitHistory(Player player)
    {
        var view = liveLadder;
        if (view == null) return Array.Empty<MapResult>();
        var roster = view.Players.ToDictionary(p => p.Id);
        var output = new List<MapResult>(30);
        long targetSeason = SeasonOf(view.Day) - seasonOffset;
        long coveredMin = long.MaxValue;
        for (int i = view.Games.Length - 1; i >= 0 && output.Count < 30; i--)
        {
            var game = view.Games[i];
            if (game.Day < coveredMin) coveredMin = game.Day;
            if (SeasonOf(game.Day) == targetSeason && Array.IndexOf(game.Ids, player.Id) >= 0)
                output.Add(PlayerGame(game, player.Id, roster));
        }
        if (output.Count < 30 && view.ArchivePath != null)
        {
            long start = coveredMin == long.MaxValue ? view.Day : coveredMin - 1;
            long minDay = Math.Max(view.CareerFrom, view.Day - 30);
            for (long day = start; day >= minDay && output.Count < 30; day--)
            {
                if (SeasonOf(day) != targetSeason) continue;
                var daily = ReadArchiveDay(view.ArchivePath, day);
                if (daily == null) continue;
                for (int i = daily.Length - 1; i >= 0 && output.Count < 30; i--)
                {
                    if (Array.IndexOf(daily[i].Ids, player.Id) >= 0)
                        output.Add(PlayerGame(daily[i], player.Id, roster));
                }
            }
        }
        return output.ToArray();
    }

    private static MapResult PlayerGame(LadderGame game, string playerId, Dictionary<string,Player> roster)
    {
            var lobby = game.Ids.Select((id, i) =>
            {
                int elo = game.StartingElo[i];
                var player = roster.TryGetValue(id, out var existing)
                    ? existing with { Rating = game.Ratings[i], Elo = elo, Level = LevelFor(elo) }
                    : new Player(id, id, null, 20, elo, LevelFor(elo), "", "", game.Ratings[i], game.Ratings[i], 22, 26, "Rifler");
                return new MatchPlayer { Player = player, Team = i < 5 ? 0 : 1 };
            }).ToArray();
            // Recompute FaceitCombatStrength identically to AdvanceLadder so UI match outcome matches Elo delta.
            var match = SimulateLobby(lobby, game.Day, new Random(game.Seed), game.ModelVersion);
            var own = match.Detail.Players.First(p => p.Player.Id == playerId);
            bool flip = own.Team == 1;
            var detail = match.Detail;
            if (flip)
            {
                foreach (var p in detail.Players) p.Team = 1 - p.Team;
                detail = new MatchDetails(detail.Players, detail.Rounds.Select(r => r with { Winner = 1 - r.Winner, OwnCt = !r.OwnCt, OwnAlive = r.OppAlive, OppAlive = r.OwnAlive }).ToArray(), detail.Captain1, detail.Captain0);
            }
            return match with { Won = flip ? !match.Won : match.Won, OwnScore = flip ? match.OppScore : match.OwnScore,
                OppScore = flip ? match.OwnScore : match.OppScore, Kills = own.Kills, Deaths = own.Deaths, Assists = own.Assists,
                Hs = own.Hs, Damage = own.Damage, Rating = own.Rating(match.Rounds), Detail = detail, EloChange = SavedEloChange(game, Array.IndexOf(game.Ids, playerId)) };
    }

    private static void RecordRoster(LadderState state, Player[] rows, long day)
    {
        var old = state.Players.ToDictionary(p => p.Id);
        var active = (state.ActiveIds ?? state.Players.Select(p => p.Id).ToArray()).ToHashSet(StringComparer.Ordinal);
        var current = rows.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var changed = rows.Where(p => !active.Contains(p.Id) || !old.TryGetValue(p.Id, out var prev) ||
            prev with { Elo = p.Elo, GlobalRank = p.GlobalRank } != p).ToArray();
        var removed = active.Where(id => !current.Contains(id)).ToArray();
        if (changed.Length > 0 || removed.Length > 0)
        {
            (state.RosterChanges ??= new())[day] = new(changed, removed);
            state.RollbackDirty = true;
        }
    }
    private static int SavedEloChange(LadderGame game, int index)
    {
        if (game.EloChanges != null) return game.EloChanges[index];
        double a = 0, b = 0;
        for (int i = 0; i < 5; i++) { a += game.StartingElo[i]; b += game.StartingElo[i + 5]; }
        double expected = 1 / (1 + Math.Pow(10, (b - a) / 2000));
        int delta = (int)Math.Round(50 * ((game.Own > game.Opp ? 1 : 0) - expected));
        int before = game.StartingElo[index];
        return Math.Max(100, before + (index < 5 ? delta : -delta)) - before;
    }}






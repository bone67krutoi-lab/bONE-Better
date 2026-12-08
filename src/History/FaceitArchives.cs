using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private static readonly HashSet<string> initializedArchives = new();
    private static void ArchiveDay(string directory, long day, IEnumerable<LadderGame> games)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, day + ".json.gz"), temp = path + ".tmp";
        using (var file = File.Create(temp))
        using (var zip = new GZipStream(file, CompressionLevel.Fastest)) JsonSerializer.Serialize(zip, games.ToArray());
        File.Move(temp, path, true);
    }
    private static LadderGame[] ReadArchiveDay(string archivePath, long day)
    {
        if (string.IsNullOrEmpty(archivePath)) return null;
        string path = Path.Combine(archivePath, day + ".json.gz");
        if (!File.Exists(path)) return null;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var zip = new GZipStream(file, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<LadderGame[]>(zip);
    }
    private static (MapResult[] Recent, FaceitTotals Totals) PeriodHistory(LadderView view, Player player, long from, long season, bool allTime, CancellationToken cancellation = default)
    {
        var recentDays = view.Games.GroupBy(g => g.Day).ToDictionary(g => g.Key, g => g.ToArray());
        long minDay = Math.Max(from, view.CareerFrom);
        var roster = view.Players.ToDictionary(p => p.Id);
        if (allTime && season == long.MinValue && view.Career != null && view.Career.TryGetValue(player.Id, out var career))
        {
            var recentGames = new List<LadderGame>(30);
            for (long day = view.Day; day >= minDay && recentGames.Count < 30; day--)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!recentDays.TryGetValue(day, out var daily))
                    daily = ReadArchiveDay(view.ArchivePath, day);
                if (daily == null) continue;
                for (int i = daily.Length - 1; i >= 0 && recentGames.Count < 30; i--)
                    if (Array.IndexOf(daily[i].Ids, player.Id) >= 0) recentGames.Add(daily[i]);
            }
            var recentMaps = new MapResult[recentGames.Count];
            for (int i = 0; i < recentGames.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                recentMaps[i] = PlayerGame(recentGames[i], player.Id, roster);
            }
            return (recentMaps, career);
        }

        var games = new List<LadderGame>();
        for (long day = minDay; day <= view.Day; day++)
        {
            cancellation.ThrowIfCancellationRequested();
            if (season != long.MinValue && SeasonOf(day) != season) continue;
            if (!recentDays.TryGetValue(day, out var daily))
                daily = ReadArchiveDay(view.ArchivePath, day);
            if (daily == null) continue;
            for (int i = 0; i < daily.Length; i++)
                if (Array.IndexOf(daily[i].Ids, player.Id) >= 0) games.Add(daily[i]);
        }
        var maps = new MapResult[games.Count];
        for (int i = 0; i < games.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            maps[i] = PlayerGame(games[i], player.Id, roster);
        }
        var totals = TotalsFromMaps(maps);
        int recentCount = Math.Min(30, maps.Length);
        var tail = new MapResult[recentCount];
        for (int i = 0; i < recentCount; i++)
            tail[i] = maps[maps.Length - 1 - i];
        return (tail, totals);
    }
}


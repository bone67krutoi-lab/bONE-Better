using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;

namespace IamgriBetter.History;

internal static class TeamHistoryArchive
{
    internal sealed record Period(string Team, string TeamId, DateTime From, DateTime? To, bool Loan,
        string FromMonth, string ToMonth);
    private static readonly Lazy<Dictionary<(string Nick, string Surname), List<Period>>> builtIn = new(ReadBuiltIn);
    private static readonly Lazy<Dictionary<string, List<Period>>> imported = new(ReadImported);

    internal static IReadOnlyList<Period> For(DataPlayer player)
    {
        if (imported.Value.TryGetValue(player.Id, out var periods)) return periods;
        var identity = (HistoryRules.Nick(player.Nick), HistoryRules.Normalize(player.Surname));
        if (builtIn.Value.TryGetValue(identity, out periods)) return periods;
        return Array.Empty<Period>();
    }

    private static Dictionary<(string Nick, string Surname), List<Period>> ReadBuiltIn()
    {
        using var stream = typeof(TeamHistoryArchive).Assembly.GetManifestResourceStream("IamgriBetter.historical_team_stints.csv");
        using var reader = new StreamReader(stream);
        return Read(reader, "nick;surname;team;from;to;kind;source",
            cells => (HistoryRules.Nick(cells[0]), HistoryRules.Normalize(cells[1])), false);
    }

    private static Dictionary<string, List<Period>> ReadImported()
    {
        string path = Path.Combine(Paths.ConfigPath, "bONE-PlayerTeamHistory.csv");
        if (!File.Exists(path)) return new(StringComparer.Ordinal);
        try
        {
            using var reader = File.OpenText(path);
            return Read(reader, "player_id;team_id;team;from;to;kind;source", cells => cells[0], true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            BetterPlugin.Instance.Log.LogWarning($"[Better/Teams] {Path.GetFileName(path)}: {ex.Message}");
            return new(StringComparer.Ordinal);
        }
    }

    private static Dictionary<TKey, List<Period>> Read<TKey>(TextReader reader, string header,
        Func<string[], TKey> identity, bool hasTeamIds)
    {
        if (reader.ReadLine()?.Trim() != header) throw new FormatException("Invalid header.");
        var result = new Dictionary<TKey, List<Period>>();
        int lineNumber = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cells = line.Split(';', 7, StringSplitOptions.TrimEntries);
            if (cells.Length != 7 || cells[0].Length == 0 || cells[2].Length == 0 ||
                cells[5] is not ("team" or "loan") || cells[6].Length == 0 ||
                !TryDate(cells[3], false, out var from, out var fromMonth))
                throw new FormatException($"Invalid team history on line {lineNumber}.");
            DateTime? to = null;
            string toMonth = null;
            if (cells[4].Length != 0)
            {
                if (!TryDate(cells[4], true, out var end, out toMonth) || end < from)
                    throw new FormatException($"Invalid end date on line {lineNumber}.");
                to = end;
            }
            var key = identity(cells);
            if (!result.TryGetValue(key, out var periods)) result.Add(key, periods = new());
            var period = new Period(cells[2], hasTeamIds && cells[1].Length > 0 ? cells[1] : null,
                from, to, cells[5] == "loan", fromMonth, toMonth);
            if (!periods.Contains(period)) periods.Add(period);
        }
        return result;
    }

    private static bool TryDate(string value, bool end, out DateTime date, out string month)
    {
        month = null;
        if (DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return true;
        if (!DateTime.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return false;
        month = date.ToString("MM.yyyy", CultureInfo.InvariantCulture);
        if (end) date = date.AddDays(DateTime.DaysInMonth(date.Year, date.Month) - 1);
        return true;
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IamgriBetter.History;

internal static class HistoricalAutographs
{
    internal sealed record Edition(string Id, string Event, string Club, string Nick, DateTime Date);

    private static readonly Lazy<ILookup<string, Edition>> Catalog = new(Load);

    internal static IEnumerable<Edition> ForPlayer(string nick, DateTime careerStart)
    {
        if (string.IsNullOrWhiteSpace(nick) || careerStart == DateTime.MinValue)
            return Enumerable.Empty<Edition>();

        // The two November 2026 starts use different historical calendars.
        var cutoff = careerStart.Year == 2026 && careerStart.Month == 11 && careerStart.Day == 1
            ? new DateTime(2025, 12, 14) : careerStart.AddDays(-1);
        return Catalog.Value[HistoryRules.Nick(nick)].Where(edition => edition.Date.Date <= cutoff.Date);
    }

    private static ILookup<string, Edition> Load()
    {
        // Tournament and player metadata from ByMykel/CSGO-API. The game renders the autograph.
        using var resource = typeof(HistoricalAutographs).Assembly.GetManifestResourceStream("IamgriBetter.historical_autographs.tsv");
        using var reader = new StreamReader(resource ?? throw new InvalidDataException("Historical autograph catalog is missing."));
        var entries = new List<string[]>();
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split('\t');
            if (fields.Length == 6)
                entries.Add(fields);
        }
        return entries.SelectMany(row =>
            {
                var edition = new Edition(HistoryRules.IdPrefixForMajor + row[0], row[2], row[5], row[3],
                    DateTime.ParseExact(row[1], "yyyy-MM-dd", CultureInfo.InvariantCulture));
                return new[] { HistoryRules.Nick(row[3]), HistoryRules.Nick(row[4]) }.Distinct(StringComparer.Ordinal)
                    .Select(nick => (Nick: nick, Edition: edition));
            })
            .ToLookup(entry => entry.Nick, entry => entry.Edition, StringComparer.Ordinal);
    }
}

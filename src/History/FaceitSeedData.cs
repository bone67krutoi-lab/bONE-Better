using System;
using System.Collections.Generic;
using System.IO;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private static readonly Dictionary<string,int> importedFaceitElo = ReadFaceitElo();
    private static Dictionary<string,int> ReadFaceitElo()
    {
        var values = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        using var stream = typeof(FaceitScouting).Assembly.GetManifestResourceStream("faceit.elo.csv");
        if (stream == null) return values;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is string line)
        {
            var fields = line.Split(',');
            if (fields.Length == 2 && !line.StartsWith("#") && int.TryParse(fields[1], out int elo) && elo >= 100 && elo <= 10000) values.TryAdd(fields[0], elo);
        }
        return values;
    }
    private static int InitialFaceitElo(string nick, float rating, float potential, long day)
    {
        string account = Aliases.TryGetValue(nick, out string alias) ? alias : nick;
        if (importedFaceitElo.TryGetValue(account, out int elo)) return elo;
        // Unverified accounts get an explicitly modelled baseline, below the imported
        // elite, rather than a professional skill rating masquerading as live Elo.
        return Math.Clamp(Estimate(rating, potential, day, 100), 100, 3500);
    }
}

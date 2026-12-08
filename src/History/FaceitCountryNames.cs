using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace IamgriBetter.History;

internal static class FaceitCountryNames
{
    private static readonly Dictionary<string, string> names = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetGeoInfoW(int location, int kind, StringBuilder name, int capacity, int language);

    internal static string Russian(string country, string code)
    {
        if (string.IsNullOrWhiteSpace(country)) return "—";
        if (names.Count == 0) Load();
        return names.TryGetValue(country, out string name) || names.TryGetValue(code, out name) ? name : country;
    }

    private static void Load()
    {
        var buffer = new StringBuilder(160);
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            RegionInfo region;
            try { region = new RegionInfo(culture.Name); }
            catch (ArgumentException) { continue; }
            string code = region.ThreeLetterISORegionName;
            if (names.ContainsKey(code)) continue;
            if (GetGeoInfoW(region.GeoId, 8, buffer, buffer.Capacity, 1049) <= 0) continue;
            var name = buffer.ToString();
            names[code] = name;
            names[region.TwoLetterISORegionName] = name;
            names[region.EnglishName] = name;
        }
        names["RUS"] = names["RU"] = names["Russia"] = "Россия";
        names["USA"] = names["US"] = "США";
        names["GBR"] = names["GB"] = "Великобритания";
        names["KOR"] = names["KR"] = names["Korea"] = names["South Korea"] = "Южная Корея";
        names["XKX"] = names["XK"] = names["Kosovo"] = "Косово";
        names["TJK"] = names["TJ"] = names["Tajikistan"] = "Таджикистан";
    }
}

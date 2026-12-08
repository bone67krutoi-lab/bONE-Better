using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static float DrawCareerStatistics(GameObject content, DataPlayer player, bool ru, float width, float top)
    {
        try
        {
            if (player != null)
            {
                float end = DrawTournamentStatistics(content, player, ru, width, top);
                if (end > top) return end;
            }
        }
        catch (Exception e)
        {
            BetterPlugin.Instance.Log.LogDebug("[Better/FACEIT] Career statistics: " + e.Message);
        }
        var stats = player == null ? null : DataBase<PlayerStatsDatabase, EntityStats>.Get(player.Id)?.OverAll;
        int maps = stats?.MapPlayed ?? 0, rounds = stats?.RoundsPlayed ?? 0;
        var impact = stats?.CurrentImpactRating;
        double? rating = impact != null && impact.Count > 0 ? impact.Value : null;
        double PerRound(int value) => (double)value / rounds;
        string[] values =
        {
            rating.HasValue ? Number(rating.Value) : "—",
            maps.ToString("N0", LadderNumber),
            rounds > 0 ? Number(100 * PerRound(stats.KASTCount), "0.0") + "%" : "—",
            rounds > 0 ? Number(PerRound(stats.Damage), "0.0") : "—",
            rounds > 0 ? Number(PerRound(stats.Kills)) : "—",
            rounds > 0 ? Number(PerRound(stats.Deaths)) : "—",
            stats != null && stats.Kills > 0 ? Number(100.0 * stats.Headshots / stats.Kills, "0.0") + "%" : "—",
            "—"
        };
        string note = maps > 0
            ? (ru ? "Все сыгранные карты в этом сохранении" : "All maps played in this save")
            : (ru ? "Показатели появятся после первой сыгранной карты" : "Statistics appear after the first map played");
        return DrawCareerStatSummary(content, ru, width, top, note, values, rating) + 24;
    }

    private static float DrawTournamentStatistics(GameObject content, DataPlayer player, bool ru, float width, float top)
    {
        if (ui.Call("TourData", "AllNewestFirst", player) is not IEnumerable events) return top;
        var windowType = ui.Type("TourData").GetNestedType("Window", BindingFlags.NonPublic);
        if (windowType == null) return top;
        var total = Activator.CreateInstance(windowType, nonPublic: true);
        var recentEvents = new List<(string Name, int Place, int Maps, float Rating)>(6);
        var mapsField = windowType.GetField("Maps");
        var ratingField = windowType.GetField("RatingSum");
        if (mapsField == null || ratingField == null) return top;
        long today = GlobalValues.CurrentDate.Ticks / TimeSpan.TicksPerDay;
        foreach (object entry in events)
        {
            if (entry == null || EmSkinUi.Field<DateTime>(entry, "End").Ticks / TimeSpan.TicksPerDay > today) continue;
            bool collectRow = recentEvents.Count < 6;
            int previousMaps = collectRow ? (int)mapsField.GetValue(total) : 0;
            double previousRatingSum = collectRow ? (double)ratingField.GetValue(total) : 0;
            ui.Call("TourData", "Accumulate", total, entry);
            if (!collectRow) continue;
            int maps = (int)mapsField.GetValue(total) - previousMaps;
            if (maps <= 0) continue;
            string name = entry.GetType().GetProperty("Name")?.GetValue(entry) as string;
            if (string.IsNullOrEmpty(name)) continue;
            int place = entry.GetType().GetProperty("Place")?.GetValue(entry) is int value ? value : 0;
            double rating = ((double)ratingField.GetValue(total) - previousRatingSum) / maps;
            recentEvents.Add((name, place, maps, (float)rating));
        }

        int mapCount = EmSkinUi.Field<int>(total, "Maps"), rounds = EmSkinUi.Field<int>(total, "Rounds");
        if (mapCount == 0 || rounds == 0) return top;
        int kills = EmSkinUi.Field<int>(total, "Kills");
        double ratingValue = EmSkinUi.Field<double>(total, "RatingSum") / mapCount;
        double PerRound(string field) => EmSkinUi.Field<int>(total, field) / (double)rounds;
        string[] values =
        {
            Number(ratingValue), mapCount.ToString("N0", LadderNumber),
            Number(100 * PerRound("Kast"), "0.0") + "%", Number(PerRound("Damage"), "0.0"),
            Number(PerRound("Kills")), Number(PerRound("Deaths")),
            kills > 0 ? Number(100.0 * EmSkinUi.Field<int>(total, "Headshots") / kills, "0.0") + "%" : "—",
            EmSkinUi.Field<bool>(total, "MultiOk") ? Number(100 * PerRound("MultiRounds"), "0.0") + "%" : "—"
        };
        float y = DrawCareerStatSummary(content, ru, width, top,
            ru ? "Турнирные карты в этом сохранении" : "Tournament maps in this save", values, ratingValue);
        if (recentEvents.Count == 0) return y + 24;

        y += 20;
        Draw(content, "RecentEventsTitle", ru ? "Последние турниры" : "Recent tournaments", 0, y, width, 28, 17, true);
        y += 36;
        const float rowHeight = 36;
        float numberWidth = Math.Min(88, width * .17f);
        float nameWidth = width - 3 * numberWidth;
        DrawRow("Head", ru ? "Турнир" : "Tournament", ru ? "Место" : "Place", ru ? "Карты" : "Maps", ru ? "Рейтинг" : "Rating", true);
        for (int i = 0; i < recentEvents.Count; i++)
        {
            var item = recentEvents[i];
            DrawRow(i.ToString(CultureInfo.InvariantCulture), item.Name, item.Place > 0 ? item.Place.ToString("N0", LadderNumber) : "—",
                item.Maps.ToString("N0", LadderNumber), Number(item.Rating), false);
        }
        return y + 24;

        void DrawRow(string id, string name, string place, string maps, string rating, bool heading)
        {
            uint ink = heading ? ProfileMuted : Ladder.Text;
            LadderFill(content, "TournamentDivider" + id, 0, y, width, 1, ProfileEdge);
            Draw(content, "TournamentName" + id, name, 0, y, nameWidth - 8, rowHeight, 13, false, ink);
            Draw(content, "TournamentPlace" + id, place, nameWidth, y, numberWidth, rowHeight, 13, false, ink, TextAlignmentOptions.MidlineRight);
            Draw(content, "TournamentMaps" + id, maps, nameWidth + numberWidth, y, numberWidth, rowHeight, 13, false, ink, TextAlignmentOptions.MidlineRight);
            Draw(content, "TournamentRating" + id, rating, nameWidth + numberWidth * 2, y, numberWidth, rowHeight, 13, !heading, ink, TextAlignmentOptions.MidlineRight);
            y += rowHeight;
        }
    }

    private static float DrawCareerStatSummary(GameObject content, bool ru, float width, float top,
        string note, string[] values, double? rating)
    {
        string[] labels = { ru ? "Рейтинг" : "Rating", ru ? "Карты" : "Maps", "KAST", "ADR",
            "KPR", "DPR", "HS%", ru ? "Мультикиллы" : "Multi-kills" };
        Draw(content, "CareerStatisticsTitle", ru ? "Статистика карьеры" : "Career statistics",
            0, top, width, 28, 17, true);
        Draw(content, "CareerStatisticsScope", note, 0, top + 28, width, 24, 13, false, ProfileMuted);
        return ProfileMetrics(content, "CareerStatisticsMetric", top + 60, width, values, labels,
            rating.HasValue ? RatingColour((float)rating.Value) : ProfileMuted);
    }
}

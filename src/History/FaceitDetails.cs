using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static uint Green => ui.Colour("Good");
    private static uint Red => ui.Colour("Bad");
    private static GameObject details;
    private static object profileMatchChart;
    private static readonly List<IntPtr> detailClicks = new();
    private static readonly Dictionary<string, Sprite> mapIcons = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<int, Sprite> badgeIcons = new();
    private sealed record MapResult(DateTime Date, string Map, bool Won, int OwnScore, int OppScore,
        int Kills, int Deaths, int Assists, int Hs, int Damage, int Rounds, float Rating) { public MatchDetails Detail { get; init; } public int EloChange { get; init; } }

    private static void PrepareBadgeIcons()
    {
        foreach (int kind in new[] { 1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 })
        {
            if (badgeIcons.TryGetValue(kind, out var cached) && LadderArtAlive(cached)) continue;
            using var source = typeof(FaceitScouting).Assembly.GetManifestResourceStream("faceit.badges." + kind + ".rgba");
            using var reader = new BinaryReader(source ?? throw new InvalidDataException("FACEIT badge resource missing: " + kind));
            int w = reader.ReadInt32(), h = reader.ReadInt32();
            if (w < 1 || w > 256 || h < 1 || h > 256) throw new InvalidDataException("FACEIT badge dimensions");
            byte[] pixels = reader.ReadBytes(w * h * 4);
            if (pixels.Length != w * h * 4) throw new InvalidDataException("FACEIT badge truncated");
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try { texture.LoadRawTextureData(pin.AddrOfPinnedObject(), pixels.Length); }
            finally { pin.Free(); }
            texture.Apply(false, false);
            badgeIcons[kind] = LadderSprite(texture, "FACEIT badge " + kind);
        }
    }

    // Nine bundled images, decoded once on the Unity thread. No file/network requests on hover.
    private static void PrepareMapIcons()
    {
        var assembly = typeof(FaceitScouting).Assembly;
        foreach (string map in new[] { "ancient", "anubis", "cache", "dust2", "inferno", "mirage", "nuke", "overpass", "train" })
        {
            if (mapIcons.TryGetValue(map, out var cached) && LadderArtAlive(cached)) continue;
            using var source = assembly.GetManifestResourceStream("faceit.maps.de_" + map + ".png");
            if (source == null) continue;
            using var bytes = new MemoryStream();
            source.CopyTo(bytes);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, bytes.ToArray(), false)) { UnityEngine.Object.Destroy(tex); continue; }
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            mapIcons[map] = LadderSprite(tex, "FACEIT map " + map);
        }
    }

    private static void ClearDetails()
    {
        CloseMatch();
        ClearFaceitGauges();
        if (profileMatchChart != null)
        {
            ui.CallOn(profileMatchChart, "Destroy");
            profileMatchChart = null;
        }
        ui?.Forget(detailClicks);
        detailClicks.Clear();
        if (details != null) { details.SetActive(false); UnityEngine.Object.Destroy(details); }
        details = null;
    }

    private static GameObject Card(GameObject parent, string name, float x, float y, float w, float h, uint? fill = null, uint? line = null, float radius = 12)
    {
        var go = ui.New(name, parent.transform);
        ui.Place(go, x, y, w, h);
        ui.Dress(go, fill ?? Ladder.Well, line ?? Border, radius).raycastTarget = false;
        return go;
    }

    private static void DetailAction(GameObject go, Action click, Action<bool> hover = null)
    {
        var fill = go.GetComponent<Image>();
        fill.raycastTarget = true;
        var button = go.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        ui.Call("UiClicks", "OnClick", button, click);
        if (hover != null) ui.Call("UiClicks", "OnHover", button, hover);
        detailClicks.Add(button.Pointer);
    }

    private static uint RatingColour(float rating) => rating < .95f ? Red : rating > 1.10f ? Green : Ladder.Text;
    private static string Number(double value, string format = "0.00") => value.ToString(format, CultureInfo.InvariantCulture);

    private static void MapIcon(GameObject parent, string map, float x, float y, float size)
    {
        string key = map == "Dust" ? "dust2" : map.ToLowerInvariant();
        if (!mapIcons.TryGetValue(key, out var sprite) || !LadderArtAlive(sprite)) return;
        var go = ui.New("MapIcon", parent.transform);
        ui.Place(go, x, y, size, size);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    internal static string FormatMoney(int amount)
    {
        if (amount >= 1_000_000) return "$" + (amount / 1_000_000.0).ToString(amount >= 10_000_000 ? "0.0" : "0.00", CultureInfo.InvariantCulture) + "M";
        if (amount >= 1_000) return "$" + (amount / 1_000.0).ToString(amount >= 100_000 ? "0" : "0.#", CultureInfo.InvariantCulture) + "K";
        return "$" + amount.ToString(CultureInfo.InvariantCulture);
    }

    private static void RenderResults(GameObject parent, Player row, float width, float height)
    {
        bool ru = TournamentBulletins.Russian;
        PrepareBadgeIcons();
        PrepareLadderArt();
        PrepareMapIcons();
        long start = GlobalValues.StartGameDate.Ticks / TimeSpan.TicksPerDay;
        var period = RequestPeriod(row);
        var maps = period?.Recent ?? Array.Empty<MapResult>();
        var player = DataBase<DataPlayers, DataPlayer>.Get(row.Id);
        bool known = player != null && (FaceitCareerData.Known(player) || FaceitCareerData.Own(player));
        var seen = known ? FaceitCareerData.View(player) : default;
        int knowPct = player == null ? 0 : FaceitCareerData.Own(player) ? 100 : FaceitCareerData.KnowledgePct(player);
        const float pad = 20, bodyTop = 184;
        float w = width - 2 * pad;
        var season = Card(parent, "CareerSeason", pad, 12, w, 76, ProfileCanvas, ProfileEdge, 8);
        int rank = ChallengerRank(row);
        float scoreX = 24 + ProfileRank(season, row, 12, rank > 0 ? 26 : 19, rank);
        Draw(season, "SeasonLabel", SeasonLabel(SeasonOf(snapshot.Day) - seasonOffset, ru, false),
            scoreX, 6, Math.Max(0, w - scoreX - 132), 24, 13, false, ProfileMuted);
        Draw(season, "CareerElo", row.Elo.ToString("N0", LadderNumber) + " Elo", scoreX, 30, Math.Max(0, w - scoreX - 132), 36,
            26, true);
        Draw(season, "Sample", ru ? $"Матчи {maps.Length} / 30" : $"Matches {maps.Length} / 30",
            w - 124, 26, 112, 28,
            14, false, ProfileMuted, TextAlignmentOptions.MidlineRight);
        var scrollRoot = ui.New("ResultsScroll", parent.transform);
        ui.Place(scrollRoot, pad, bodyTop, w, Math.Max(80, height - bodyTop - 12));
        var viewport = ui.New("Viewport", scrollRoot.transform);
        ui.Inset(viewport, 0, 0, 0, 0);
        viewport.AddComponent<RectMask2D>();
        var hit = viewport.AddComponent<Image>();
        hit.color = Color.clear;
        hit.raycastTarget = true;
        var content = ui.New("Content", viewport.transform);
        ui.Place(content, 0, 0, w, 620);
        var scroll = scrollRoot.AddComponent<ScrollRect>();
        scroll.viewport = viewport.GetComponent<RectTransform>();
        scroll.content = content.GetComponent<RectTransform>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;

        float historyY = 128;
        if (maps.Length > 0)
        {
            float summaryEnd = DrawFaceitSummary(content, period?.Totals ?? new FaceitTotals(), ru, w, 0,
                ru ? "Статистика FACEIT" : "FACEIT statistics",
                PeriodLabels(ru)[profilePeriod] + (liveLadder != null && liveLadder.CareerFrom > 0 ? (ru ? " / история доступна с " : " / history available since ") + new DateTime((liveLadder.ArchiveFrom > 0 ? liveLadder.ArchiveFrom : liveLadder.CareerFrom) * TimeSpan.TicksPerDay).ToString("dd.MM.yyyy") : ""));
            const float chartHeight = 200;
            var graph = Card(content, "MatchRatingChart", 0, summaryEnd + 12, w, chartHeight, ProfileSurface, ProfileEdge, 10);
            DrawChart(graph, maps, w, chartHeight);
            historyY = summaryEnd + chartHeight + 32;
        }
        else
        {
            Draw(content, "RecentTitle", ru ? "Статистика по картам" : "Map statistics", 2, 0, w - 20, 26, 17, true);
            var emptyGraph = Card(content, "MatchRatingChart", 0, 32, w, 80, ProfileSurface, ProfileEdge, 10);
            string note = periodRequest?.IsFaulted == true ? (ru ? "Архив недоступен: см. журнал BepInEx" : "Archive unavailable: see BepInEx log") : periodRequest != null && !periodRequest.IsCompleted ? (ru ? "Загрузка статистики за период…" : "Loading period statistics…") : ladderError != null ? (ru ? "Ошибка FACEIT: см. журнал BepInEx" : "FACEIT error: see BepInEx log") : liveLadder == null || liveLadder.Day < snapshot.Day ? (ru ? "Симуляция FACEIT выполняется в фоне…" : "FACEIT simulation is running in the background…") : (ru ? "На эту дату матчей ещё нет" : "No matches on this date");
            Draw(emptyGraph, "ChartStatus", note, 16, 0, w - 32, 80, 14, false, ProfileMuted, TextAlignmentOptions.Midline);
        }

        float end = historyY;
        if (maps.Length > 0)
        {
            Draw(content, "HistoryTitle", ru ? "Последние матчи FACEIT" : "Recent FACEIT matches", 0, historyY, w, 28, 17, true);
            float rowY = historyY + 36;
            for (int i = 0; i < maps.Length; i++)
            {
                var match = maps[i];
                var line = Card(content, "Match" + i, 0, rowY, w, 56,
                    ProfileSurface, ProfileEdge, 10);
                MatchBackground(line, match.Map, w, 56);
                DetailAction(line, () => OpenMatch(match, w));
                Chip(line, "Result", match.Won ? "W" : "L", 12, 15, 28, match.Won ? Green : Red);
                string score = $"{match.OwnScore} : {match.OppScore}";
                Draw(line, "Score", score, 52, 8, 56, 40, 16, true);
                var mapText = Draw(line, "Map", match.Map == "Dust" ? "Dust 2" : match.Map, 120, 4, Math.Max(40, w - 380), 24, 14, true);
                Draw(line, "EloDelta", (match.EloChange > 0 ? "↑ +" : match.EloChange < 0 ? "↓ " : "→ ") + match.EloChange.ToString(CultureInfo.InvariantCulture) + " Elo",
                    Math.Min(w - 250, 132 + Math.Min(mapText.preferredWidth, Math.Max(40, w - 380))), 4, 125, 24, 13, true, match.EloChange > 0 ? Green : match.EloChange < 0 ? Red : ProfileMuted);
                Draw(line, "Date", match.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), 120, 28, w - 216, 20,
                    12, false, ProfileMuted);
                MapIcon(line, match.Map, w - 38, 16, 24);
                Draw(line, "Performance", Number(match.Rating), w - 120, 0, 68, 56, 15, true, RatingColour(match.Rating), TextAlignmentOptions.MidlineRight);
                rowY += 60;
            }
            end = rowY + 20;
        }


        end = CareerFacts(content, row, player, known, seen.Abi, seen.Low, seen.High, knowPct, ru, w, end);
        float publicEnd = DrawPublicHistory(content, row, ru, w, end + 16);
        ui.Place(content, 0, 0, w, publicEnd + 16);
        DrawPeriodFilter(parent, w, ru);
    }

    private static float CareerFacts(GameObject content, Player row, DataPlayer player, bool known,
        float ability, float low, float high, int knowledge, bool ru, float width, float y)
    {
        Draw(content, "CareerStatsTitle", ru ? "Данные карьеры" : "Career information", 0, y, width, 28, 17, true);
        int price = player != null ? FaceitCareerData.MarketValue(player) : 0;
        string salary = player != null && player.Salary > 0
            ? $"{FormatMoney(player.Salary)} / {(ru ? "мес" : "mo")}" : "—";
        string potential = high <= 0 || !known ? "—" : Math.Abs(high - low) < .05f
            ? $"{high:0.#} / 5" : $"{low:0.#}–{high:0.#} / 5";
        string country = CountryName(row.Country, ru);
        string[] values = {
            known ? $"{(ability > 0 ? ability : row.Rating / 4f):0.#} / 5" : "—",
            potential, price > 0 && row.Club != null ? FormatMoney(price) : "—", salary,
            player != null ? $"{player.Form}%" : "—", $"{knowledge}%",
            string.IsNullOrEmpty(country) ? "—" : country, row.Age.ToString(CultureInfo.InvariantCulture)
        };
        string[] labels = ru
            ? new[] { "Сила", "Потенциал", "Стоимость", "Зарплата", "Форма", "Знание игрока", "Страна", "Возраст" }
            : new[] { "Ability", "Potential", "Market value", "Salary", "Form", "Scouting knowledge", "Country", "Age" };
        return ProfileMetrics(content, "CareerMetric", y + 36, width, values, labels);
    }
    private static void Chip(GameObject parent, string name, string text, float x, float y, float w, uint colour)
    {
        var chip = Card(parent, name, x, y, w, 25, (colour & 0xFFFFFF00) | 0x28, 0, 6);
        Draw(chip, "Value", text, 0, 0, w, 25, 13, true, colour, TextAlignmentOptions.Center);
    }

    private static void DrawChart(GameObject graph, MapResult[] maps, float width, float height)
    {
        bool ru = TournamentBulletins.Russian;
        if (maps.Length == 1)
        {
            string message = ru ? $"Сыграна одна карта · рейтинг {Number(maps[0].Rating)}"
                : $"One map played · rating {Number(maps[0].Rating)}";
            Draw(graph, "ChartStatus", message, 16, 0, width - 32, height, 14, false, ProfileMuted, TextAlignmentOptions.Midline);
            return;
        }
        var chartType = ui.Type("LineChart");
        var pointType = ui.Core.GetType("LineChart+Point", throwOnError: true);
        profileMatchChart = Activator.CreateInstance(chartType, graph, 10f, 8f, width - 26f, height - 16f, detailClicks);

        var points = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(pointType));
        var value = pointType.GetField("V");
        var label = pointType.GetField("Label");
        var tip = pointType.GetField("Tip");
        var dot = pointType.GetField("Dot");
        for (int i = maps.Length - 1; i >= 0; i--)
        {
            var map = maps[i];
            var point = Activator.CreateInstance(pointType, nonPublic: true);
            value.SetValue(point, map.Rating);
            label.SetValue(point, map.Date.ToString("dd.MM", CultureInfo.InvariantCulture));
            string result = ru ? (map.Won ? "Победа" : "Поражение") : (map.Won ? "Win" : "Loss");
            string name = map.Map == "Dust" ? "Dust 2" : map.Map;
            tip.SetValue(point, $"{map.Date:dd.MM.yyyy} · {name} · {result} {map.OwnScore}:{map.OppScore}\n{(ru ? "Рейтинг" : "Rating")} {Number(map.Rating)} · K/D/A {map.Kills}/{map.Deaths}/{map.Assists}");
            dot.SetValue(point, map.Won ? Green : Red);
            points.Add(point);
        }
        chartType.GetField("Format").SetValue(profileMatchChart, "0.00");
        chartType.GetField("Baseline").SetValue(profileMatchChart, 1f);
        chartType.GetField("MinStep").SetValue(profileMatchChart, 0.05f);
        chartType.GetField("LastDotOnly").SetValue(profileMatchChart, true);
        ui.CallOn(profileMatchChart, "Colours", ProfileOrange, (ProfileOrange & 0xFFFFFF00u) | 0x4Au);
        ui.CallOn(profileMatchChart, "Set", points);
    }
}











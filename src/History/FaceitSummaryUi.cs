using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private static Texture2D faceitGaugeBackground;
    private static readonly List<Texture2D> profileGaugeTextures = new();
    private static void ClearFaceitGauges()
    {
        foreach (var texture in profileGaugeTextures) if (texture != null) UnityEngine.Object.Destroy(texture);
        profileGaugeTextures.Clear();
    }
    private static float DrawFaceitSummary(GameObject parent, FaceitTotals stats, bool ru, float width, float top, string title, string scope)
    {
        bool available = stats.Maps > 0;
        float panelHeight = width >= 600 ? 294 : 354;
        var card = Card(parent, "FaceitSummary", 0, top, width, panelHeight, ProfileSurface, ProfileEdge, 12);
        MatchText(card, "Title", title, 16, 10, width - 150, 28, 18, true);
        MatchText(card, "Maps", stats.Maps + (ru ? " карт" : " maps"), width - 134, 10, 118, 28, 13, false, ProfileMuted, TextAlignmentOptions.MidlineRight);
        MatchText(card, "Scope", scope, 16, 40, width - 32, 22, 12, false, ProfileMuted);
        if (faceitGaugeBackground == null) faceitGaugeBackground = (Texture2D)ui.Call("PlayerStats", "Gauge", null, 1f);
        float gaugeW = Math.Min(260, width - 40), gaugeH = gaugeW * 256 / 520;
        float gaugeX = (width - gaugeW) / 2, gaugeTop = 64;
        void Arc(string id, Texture texture, uint colour)
        {
            var go = ui.New(id, card.transform);
            ui.Place(go, gaugeX, gaugeTop, gaugeW, gaugeH);
            var image = go.AddComponent<RawImage>();
            image.texture = texture;
            image.color = LadderColour(colour);
            image.raycastTarget = false;
        }
        Arc("GaugeBackground", faceitGaugeBackground, ui.Colour("Well"));
        var fill = (Texture2D)ui.Call("PlayerStats", "Gauge", null, available ? Math.Clamp((float)stats.Kd / 2, 0, 1) : 0f);
        profileGaugeTextures.Add(fill);
        Arc("GaugeFill", fill, available ? RatingColour((float)stats.Kd) : ProfileMuted);
        MatchText(card, "KD", available ? Number(stats.Kd) : "—", gaugeX, gaugeTop + 40, gaugeW, 58, 42, true, uint.MaxValue, TextAlignmentOptions.Center);
        MatchText(card, "KDLabel", "K / D", gaugeX, gaugeTop + 98, gaugeW, 22, 12, true, ProfileMuted, TextAlignmentOptions.Center);
        string dash = "—";
        string[] labels = { ru ? "РЕЙТИНГ FACEIT" : "FACEIT RATING", "ADR", "HS%", "KPR", "DPR", ru ? "ПОБЕДЫ" : "WIN RATE" };
        string[] values = { available ? Number(stats.Rating) : dash, stats.Rounds > 0 ? Number(stats.Adr, "0.0") : dash,
            stats.Kills > 0 ? Number(100d * stats.Headshots / stats.Kills, "0") + "%" : dash,
            stats.Rounds > 0 ? Number((double)stats.Kills / stats.Rounds) : dash,
            stats.Rounds > 0 ? Number((double)stats.Deaths / stats.Rounds) : dash,
            available ? Number(100d * stats.Wins / stats.Maps, "0") + "%" : dash };
        int columns = width >= 600 ? 3 : 2;
        float cell = (width - 32) / columns, metricsTop = 194;
        for (int i = 0; i < values.Length; i++)
        {
            float x = 16 + (i % columns) * cell, y = metricsTop + (i / columns) * 46;
            MatchText(card, "Value" + i, values[i], x, y, cell, 25, 20, true, i == 0 && available ? RatingColour((float)stats.Rating) : uint.MaxValue, TextAlignmentOptions.Center);
            MatchText(card, "Label" + i, labels[i], x, y + 25, cell, 18, 11, true, ProfileMuted, TextAlignmentOptions.Center);
        }
        return top + panelHeight;
    }
    private static float DrawFaceitCareer(GameObject parent, Player player, bool ru, float width, float top)
    {
        var view = liveLadder;
        FaceitTotals stats = null;
        view?.Career?.TryGetValue(player.Id, out stats);
        string scope = view != null && view.CareerFrom > 0
            ? (ru ? "Накоплено с " : "Recorded since ") + new DateTime(view.CareerFrom * TimeSpan.TicksPerDay).ToString("dd.MM.yyyy")
            : (ru ? "Статистика обновится после фонового расчёта FACEIT" : "Statistics update after background FACEIT simulation");
        return DrawFaceitSummary(parent, stats ?? new FaceitTotals(), ru, width, top,
            ru ? "Статистика карьеры FACEIT" : "FACEIT career statistics", scope) + 24;
    }
}

using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static uint ProfileCanvas => ui.Colour("Page");
    private static uint ProfileSurface => ui.Colour("PanelBg");
    private static uint ProfilePortrait => ui.Colour("Well");
    private static uint ProfileEdge => ui.Colour("CardLine");
    private static uint ProfileMuted => ui.Colour("SoftText");
    private static uint ProfileOrange => ui.Accent;

    private static float ProfileRank(GameObject parent, Player row, float x, float y, int rank)
    {
        const float size = 38;
        if (rank > 0)
        {
            var badge = LadderFill(parent, "ProfileChallenger", x, y, 56, ChallengerHeight, uint.MaxValue);
            float width = SetChallengerBadge(badge, CreateChallengerNumber(badge.gameObject), rank);
            ui.Place(badge.gameObject, x, y, width, ChallengerHeight);
            return width;
        }
        var node = Card(parent, "ProfileSkill", x, y, size, size, ProfileCanvas, ProfileEdge, 8);
        var sprite = localLevels[row.Level - 1];
        if (sprite != null)
        {
            var icon = LadderFill(node, "SkillIcon", 4, 4, size - 8, size - 8, uint.MaxValue);
            icon.sprite = sprite;
            icon.preserveAspect = true;
        }
        else
            Draw(node, "Level", row.Level.ToString(CultureInfo.InvariantCulture), 0, 0, size, size,
                16, true, uint.MaxValue, TextAlignmentOptions.Midline);
        return size;
    }

    private static float ProfileMetrics(GameObject content, string id, float y, float width, string[] values, string[] labels, uint rating = uint.MaxValue)
    {
        const float gap = 28, rowHeight = 36;
        int columns = width >= 560 ? 2 : 1;
        float columnWidth = (width - (columns - 1) * gap) / columns;
        for (int i = 0; i < values.Length; i++)
        {
            float x = (i % columns) * (columnWidth + gap), top = y + (i / columns) * rowHeight;
            LadderFill(content, id + "Line" + i, x, top, columnWidth, 1, ProfileEdge);
            Draw(content, id + "Label" + i, labels[i], x, top, columnWidth * .52f, rowHeight, 13, false, ProfileMuted);
            Draw(content, id + "Value" + i, values[i], x + columnWidth * .54f, top, columnWidth * .46f,
                rowHeight, 15, true, i == 0 ? rating : uint.MaxValue, TextAlignmentOptions.MidlineRight);
        }
        return y + (values.Length + columns - 1) / columns * rowHeight;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static GameObject matchWindow;
    private static MapResult themedMatch;
    private static readonly List<IntPtr> matchClicks = new();
    private static readonly List<(Image Image, AspectRatioFitter Fit)> pendingMapFits = new();

    private static void FitMapBackgrounds()
    {
        if (matchWindow != null && matchLogos != null) ui.CallOn(matchLogos, "Tick", true);
        for (int i = pendingMapFits.Count - 1; i >= 0; i--)
        {
            var item = pendingMapFits[i];
            if (item.Image == null || item.Fit == null)
            {
                pendingMapFits.RemoveAt(i);
                continue;
            }
            var sprite = item.Image.sprite;
            if (sprite == null) continue;
            item.Fit.aspectRatio = sprite.rect.width / Math.Max(1f, sprite.rect.height);
            item.Image.enabled = true;
            pendingMapFits.RemoveAt(i);
        }
    }

    private static void CloseMatch()
    {
        ui?.Forget(matchClicks);
        matchClicks.Clear();
        if (matchWindow != null) { matchWindow.SetActive(false); UnityEngine.Object.Destroy(matchWindow); }
        matchWindow = null;
        themedMatch = null;
        matchLogos = null;
    }

    private static void MatchBackground(GameObject root, string map, float width, float height)
    {
        var clip = Card(root, "MapClip", 1, 1, width - 2, height - 2, 0xFFFFFFFF, 0, 9);
        clip.AddComponent<Mask>().showMaskGraphic = false;
        var picture = ui.New("MapBackground", clip.transform);
        ui.Inset(picture, 0, 0, 0, 0);
        var image = picture.AddComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = false;
        image.sprite = cachedImage?.Invoke(ImageLoaderType.MAP, map);
        // Cover the rounded viewport at the source aspect ratio; the mask crops
        // the excess instead of squeezing the whole map into a 56px row.
        var fit = picture.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = image.sprite != null
            ? image.sprite.rect.width / Math.Max(1f, image.sprite.rect.height) : 16f / 9f;
        image.enabled = image.sprite != null;
        pendingMapFits.Add((image, fit));
        var loader = picture.AddComponent<ImageLoader>();
        loader._logo = image;
        loader._type = ImageLoaderType.MAP;
        loader.Init(map, ImageLoaderType.MAP);
        var shade = Card(clip, "Readability", 0, 0, width - 2, height - 2, 0x10151FCC, 0, 0);
    }

    private static uint MatchSurface => ui.Colour("Card");
    private static uint MatchEdge => ui.Colour("CardLine");
    private static uint MatchMuted => ui.Colour("SoftText");
    private static object matchLogos;

    private static void MatchClick(GameObject root, Action action)
    {
        root.GetComponent<Image>().raycastTarget = true;
        var button = root.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        ui.Call("UiClicks", "OnClick", button, action);
        matchClicks.Add(button.Pointer);
    }

    private static TMP_Text MatchText(GameObject root, string name, string text, float x, float y, float w, float h,
        int size = 14, bool bold = false, uint ink = uint.MaxValue, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        var label = Draw(root, name, text, x, y, w, h, size, bold, ink, align);
        label.richText = false;
        // UiKit formats separators as rich text. Restore the literal source after
        // creating the label so markup cannot appear in plain-text match labels.
        label.text = text.Replace(" · ", " / ").Replace("★", "");
        label.overflowMode = TextOverflowModes.Ellipsis;
        return label;
    }

    private static void MatchPortrait(GameObject parent, Player player, float x, float y, float width, float height)
    {
        var frame = Card(parent, "MvpPortrait", x, y, width, height, ProfilePortrait, MatchEdge, 10);
        frame.AddComponent<RectMask2D>();
        matchLogos = Activator.CreateInstance(ui.Type("LogoKit"), nonPublic: true);
        var photo = ui.Call("Look", "NewPhoto", frame.transform, "Portrait", matchLogos);
        ui.Call("Look", "PlacePhoto", photo, 0f, 0f, width);
        ui.Call("Look", "SetPhoto", photo, matchLogos, player.Id, ProfilePortrait, DataBase<DataPlayers, DataPlayer>.Get(player.Id)?.TeamId);
        // Match EMSkin PostMatch.FrameMvp's tall portrait, rather than PlacePhoto's square.
        ui.Place(IamgriGrandSlam.EmSkinUi.Field<GameObject>(photo, "Go"), 0, 0, width, height);
        IamgriGrandSlam.EmSkinUi.Set(photo, "Size", height);
        bool face = IamgriGrandSlam.EmSkinUi.Field<bool>(photo, "Face");
        float size = height * (face ? .85f : 1f);
        var pic = IamgriGrandSlam.EmSkinUi.Field<Image>(IamgriGrandSlam.EmSkinUi.Field(photo, "Pic"), "Img");
        ui.Call("Trophies", "PlaceCentred", pic.rectTransform, (width - size) / 2f, height + 2f - size * 1.0425f, size, size * 1.0425f);
        var mosaic = IamgriGrandSlam.EmSkinUi.Field<Image>(photo, "Mosaic");
        ui.Place(mosaic.gameObject, (width - height) / 2f, 0, height, height);
        ui.CallOn(matchLogos, "Tick", true);
    }

    private static void OpenMatch(MapResult match, float unusedWidth)
    {
        CloseMatch();
        if (match.Detail == null || panel == null) return;
        PrepareBadgeIcons();
        PrepareLadderArt();
        themedMatch = match;
        bool ru = TournamentBulletins.Russian;
        var bounds = panel.GetComponent<RectTransform>().rect;
        float width = bounds.width, height = bounds.height;
        matchWindow = Card(panel, "FaceitPostMatch", 0, 0, width, height, MatchSurface, MatchEdge, 12);
        matchWindow.GetComponent<Image>().raycastTarget = true;
        var close = Card(matchWindow, "Back", width - 122, 10, 106, 36, MatchSurface, MatchEdge, 7);
        MatchText(close, "Label", ru ? "Закрыть" : "Close", 0, 0, 106, 36, 13, true, uint.MaxValue, TextAlignmentOptions.Center);
        MatchClick(close, CloseMatch);
        float w = width - 32;
        var scrollRoot = ui.New("MatchScroll", matchWindow.transform);
        ui.Place(scrollRoot, 16, 54, w, Math.Max(40, height - 66));
        var view = ui.New("Viewport", scrollRoot.transform);
        ui.Inset(view, 0, 0, 0, 0);
        view.AddComponent<RectMask2D>();
        view.AddComponent<Image>().color = Color.clear;
        var body = ui.New("Body", view.transform);
        var scroll = scrollRoot.AddComponent<ScrollRect>();
        scroll.viewport = view.GetComponent<RectTransform>();
        scroll.content = body.GetComponent<RectTransform>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;
        var data = match.Detail;
        var rounds = data.Rounds;
        var mvp = data.Mvp;
        string segment(int first, int count) => $"{rounds.Skip(first).Take(count).Count(r => r.Winner == 0)}:{rounds.Skip(first).Take(count).Count(r => r.Winner == 1)}";
        var header = Card(body, "Scoreboard", 0, 0, w, 116, MatchSurface, MatchEdge, 12);
        float mid = w / 2;
        MatchText(header, "Date", match.Date.ToString("dd.MM.yyyy"), mid - 95, 4, 190, 22, 12, false, MatchMuted, TextAlignmentOptions.Center);
        MatchText(header, "Competition", "FACEIT · BO1", mid - 95, 26, 190, 28, 17, true, uint.MaxValue, TextAlignmentOptions.Center);
        MatchText(header, "Finished", ru ? "Матч окончен" : "Match finished", mid - 95, 60, 190, 24, 14, true, MatchMuted, TextAlignmentOptions.Center);
        MatchText(header, "Team0", data.TeamName(0), 16, 30, Math.Max(20, mid - 180), 50, 21, true, uint.MaxValue, TextAlignmentOptions.MidlineRight);
        MatchText(header, "Score0", match.OwnScore.ToString(), mid - 158, 28, 60, 54, 34, true, match.Won ? Green : Red, TextAlignmentOptions.Center);
        MatchText(header, "Score1", match.OppScore.ToString(), mid + 98, 28, 60, 54, 34, true, match.Won ? Red : Green, TextAlignmentOptions.Center);
        MatchText(header, "Team1", data.TeamName(1), mid + 180, 30, Math.Max(20, mid - 196), 50, 21, true);
        MatchText(header, "Halves", (ru ? "Половины " : "Halves ") + segment(0, 12) + " / " + segment(12, 12) + (rounds.Length > 24 ? " · OT " + segment(24, rounds.Length - 24) : ""),
            12, 88, w - 24, 22, 12, false, MatchMuted, TextAlignmentOptions.Center);

        bool wide = w >= 1000;
        float mapW = wide ? w * .28f : w;
        var mapCard = Card(body, "SingleMap", 0, 128, mapW, 244, MatchSurface, MatchEdge, 12);
        MatchBackground(mapCard, match.Map, mapW, 244);
        MatchText(mapCard, "Map", match.Map == "Dust" ? "Dust 2" : match.Map, 16, 8, mapW - 32, 30, 18, true, uint.MaxValue, TextAlignmentOptions.Center);
        MatchText(mapCard, "Format", "BO1", 16, 40, mapW - 32, 24, 12, true, MatchMuted, TextAlignmentOptions.Center);
        MatchText(mapCard, "Team0", data.TeamName(0), 16, 106, mapW - 32, 28, 15, true);
        MatchText(mapCard, "Score0", match.OwnScore.ToString(), 16, 134, mapW - 32, 32, 25, true, match.Won ? Green : Red);
        MatchText(mapCard, "Team1", data.TeamName(1), 16, 176, mapW - 32, 28, 15, true, uint.MaxValue, TextAlignmentOptions.MidlineRight);
        MatchText(mapCard, "Score1", match.OppScore.ToString(), 16, 204, mapW - 32, 32, 25, true, match.Won ? Red : Green, TextAlignmentOptions.MidlineRight);

        float mvpX = wide ? mapW + 12 : 0, mvpY = wide ? 128 : 384;
        float mvpW = wide ? w - mvpX : w;
        var hero = Card(body, "MVP", mvpX, mvpY, mvpW, 244, MatchSurface, MatchEdge, 12);
        MatchText(hero, "Title", ru ? "MVP МАТЧА / ЛУЧШИЙ ADR" : "MATCH MVP / HIGHEST ADR", 16, 8, mvpW - 32, 24, 12, true, ui.Accent);
        MatchPortrait(hero, mvp.Player, 16, 44, 142, 184);
        float statX = 174, statW = mvpW - statX - 16;
        MatchText(hero, "Nick", mvp.Player.Nick, statX, 42, statW, 36, 26, true);
        MatchText(hero, "Team", data.TeamName(mvp.Team), statX, 80, statW, 24, 14, false, MatchMuted);
        string[] values = { Number(mvp.Rating(rounds.Length)), $"{mvp.Kills}/{mvp.Deaths}/{mvp.Assists}", Number((double)mvp.Damage / rounds.Length, "0.0"), Number(mvp.Kills > 0 ? 100d * mvp.Hs / mvp.Kills : 0, "0") + "%" };
        string[] labels = { ru ? "РЕЙТИНГ" : "RATING", "K / D / A", "ADR", "HS%" };
        float cell = (statW - 24) / 4;
        for (int i = 0; i < 4; i++)
        {
            var metric = Card(hero, "Metric" + i, statX + i * (cell + 8), 156, cell, 72, ProfileCanvas, MatchEdge, 9);
            MatchText(metric, "Label", labels[i], 10, 5, cell - 20, 20, 11, true, MatchMuted);
            MatchText(metric, "Value", values[i], 10, 28, cell - 20, 32, 20, true, i == 0 ? Green : uint.MaxValue);
        }
        float y = mvpY + 256;
        var leaders = new[] { data.Players.OrderByDescending(p => p.Kills).First(), data.Players.OrderByDescending(p => p.Damage).First(), data.Players.OrderByDescending(p => p.FirstKills).First() };
        string[] leaderTitles = ru ? new[] { "Больше убийств", "Больше урона", "Первые убийства" } : new[] { "Most kills", "Most damage", "First kills" };
        int[] leaderValues = { leaders[0].Kills, leaders[1].Damage, leaders[2].FirstKills };
        float leaderW = (w - 24) / 3;
        for (int i = 0; i < 3; i++)
        {
            var card = Card(body, "Leader" + i, i * (leaderW + 12), y, leaderW, 60, MatchSurface, MatchEdge, 9);
            MatchText(card, "Label", leaderTitles[i], 12, 4, leaderW - 70, 20, 12, false, MatchMuted);
            MatchText(card, "Nick", leaders[i].Player.Nick, 12, 26, leaderW - 80, 28, 15, true);
            MatchText(card, "Value", leaderValues[i].ToString(), leaderW - 70, 10, 58, 42, 23, true, uint.MaxValue, TextAlignmentOptions.MidlineRight);
        }
        y += 74;
        MatchText(body, "StatsTitle", ru ? "Статистика матча · Все раунды" : "Match statistics · All rounds", 0, y, w, 30, 17, true);
        y += 38;
        bool split = w >= 1000;
        float teamW = split ? (w - 16) / 2 : w;
        // Let the five player rows occupy the remaining viewport, without
        // padding it with extra panels or retaining the removed round history.
        float tableHeight = split ? Math.Max(280, height - 78 - y) : 280;
        float rowHeight = (tableHeight - 42) / 5;
        for (int team = 0; team < 2; team++)
            DrawMatchTeam(body, data, team, split ? team * (teamW + 16) : 0,
                y + (!split ? team * (tableHeight + 12) : 0), teamW, rounds.Length, ru, rowHeight);
        ui.Place(body, 0, 0, w, y + (split ? tableHeight : tableHeight * 2 + 12) + 12);
    }

    private static void DrawMatchTeam(GameObject body, MatchDetails data, int team, float x, float y, float width, int rounds, bool ru, float rowHeight)
    {
        var table = ui.New("TeamTable" + team, body.transform);
        ui.Place(table, x, y, width, 42 + rowHeight * 5);
        Card(table, "Head", 0, 0, width, 36, ui.Colour("Well"), 0, 10);
        var players = data.Players.Where(p => p.Team == team).OrderByDescending(p => p.Rating(rounds)).ToArray();
        MatchText(table, "Team", data.TeamName(team), 12, 0, width * .44f, 36, 15, true);
        string[] headers = { "K / D / A", "ADR", "HS%", ru ? "РЕЙТИНГ" : "RATING" };
        float[] xs = { .46f, .62f, .74f, .85f };
        float[] ws = { .16f, .12f, .11f, .14f };
        for (int i = 0; i < headers.Length; i++)
            MatchText(table, "Header" + i, headers[i], width * xs[i], 0, width * ws[i], 36, 11, true, MatchMuted, TextAlignmentOptions.Center);
        for (int n = 0; n < players.Length; n++)
        {
            var p = players[n];
            float rowY = 38 + n * rowHeight;
            float insetY = (rowHeight - 42) / 2;
            var skinRow = ui.Call("Look", "NewRow", table.transform, "Player" + p.Player.Id, (Action)(() => OpenFaceitParticipant(p.Player.Id)), matchClicks);
            ui.Call("Look", "PlaceRow", skinRow, 0f, rowY + insetY, width, 42f);
            ui.Call("Look", "MarkRow", skinRow, p.Player.Id == selected.Id, false);
            var row = IamgriGrandSlam.EmSkinUi.Field<GameObject>(skinRow, "Go");
            if (n < players.Length - 1) Card(table, "Divider" + n, 8, rowY + rowHeight - 1, width - 16, 1, MatchEdge, 0, 0);
            Flag(row, p.Player, 10, 14);
            float nameWidth = Math.Max(30, width * .46f - 82);
            var nick = MatchText(row, "Nick", p.Player.Nick, 40, 0, nameWidth, 42, 14, p == data.Mvp);
            float badgeX = 46 + Math.Min(nameWidth, nick.preferredWidth);
            var badge = ui.New("FaceitLevel", row.transform);
            ui.Place(badge, badgeX, 10, 24, 24);
            var levelImage = badge.AddComponent<Image>();
            int badgeLevel = Math.Clamp(p.Player.Elo > 0 ? LevelFor(p.Player.Elo) : p.Player.Level, 1, 10);
            var levelSprite = localLevels[badgeLevel - 1];
            if (LadderArtAlive(levelSprite))
            {
                levelImage.sprite = levelSprite;
            }
            else if (badgeIcons.TryGetValue(9 + badgeLevel, out var fallbackSprite) && LadderArtAlive(fallbackSprite))
            {
                levelImage.sprite = fallbackSprite;
                Draw(badge, "Value", badgeLevel.ToString(), 0, 0, 24, 24, 12, true, 0xFFFFFFFFu, TextAlignmentOptions.Midline);
            }
            else
            {
                levelImage.color = Color.clear;
            }
            levelImage.preserveAspect = true;
            levelImage.raycastTarget = false;
            string[] values = { $"{p.Kills}/{p.Deaths}/{p.Assists}", Number((double)p.Damage / rounds, "0.0"), Number(p.Kills > 0 ? 100d * p.Hs / p.Kills : 0, "0") + "%", Number(p.Rating(rounds)) };
            for (int i = 0; i < values.Length; i++)
            {
                if (i == 3)
                {
                    var pill = ui.Call("Look", "NewPill", row.transform, "Rating", 13f);
                    ui.Call("Look", "SetRating", pill, p.Rating(rounds), true);
                    float pillWidth = Math.Min(54f, width * ws[i] - 8);
                    ui.Call("Look", "PlacePill", pill, width * xs[i] + (width * ws[i] - pillWidth) / 2f, 10f, pillWidth, 22f);
                }
                else MatchText(row, "Stat" + i, values[i], width * xs[i] - 6, 0, width * ws[i], 42, 13, false, uint.MaxValue, TextAlignmentOptions.Center);
            }
        }
    }
    private static void OpenFaceitParticipant(string id)
    {
        var row = leaderboard.FirstOrDefault(p => p.Id == id);
        if (row == null) return;
        CloseMatch();
        selected = row;
        scoutStatus = null;
        Render();
    }
}



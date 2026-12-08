using System;
using System.Collections.Generic;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Issue = IamgriBetter.History.PlayerAutographs.Issue;

namespace IamgriBetter.History;

internal sealed class StickerDetails
{
    private readonly EmSkinUi ui;
    private readonly GameObject stage;
    private readonly TMP_Text player, team, finish, tournament, dates, winner, winnerLabel;
    private readonly Image photo, heroLine;
    private readonly RawImage glow;
    private readonly ImageLoader clubLogo, eventLogo, winnerLogo;
    private readonly Button[] eventLinks, winnerLinks;
    private readonly List<TMP_Text> fixedText = new();
    private readonly float stageWidth, side;
    private StickerView preview;
    private static Texture2D glowTexture;

    internal StickerDetails(EmSkinUi ui, GameObject parent, List<IntPtr> clicks,
        float x, float y, float width, float height, Action expand, Action openEvent)
    {
        this.ui = ui;
        var card = ui.New("StickerDetails", parent.transform);
        ui.Place(card, x, y, width, height);
        ui.Dress(card, ui.Colour("Well")).raycastTarget = false;
        var content = card;
        float bodyHeight = Math.Max(458f, height);
        if (bodyHeight > height)
        {
            var viewport = ui.New("DetailViewport", card.transform);
            ui.Inset(viewport, 0, 0, 0, 0);
            ((Image)ui.Call("UiKit", "AddImage", viewport, null, 0u)).raycastTarget = true;
            var rect = viewport.GetComponent<RectTransform>();
            viewport.AddComponent<RectMask2D>();
            content = ui.New("DetailContent", viewport.transform);
            ui.Place(content, 0, 0, width, bodyHeight);
            var scroll = viewport.AddComponent<ScrollRect>();
            scroll.viewport = rect;
            scroll.content = content.GetComponent<RectTransform>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;
        }

        const float pad = 14f;
        uint soft = ui.Colour("SoftText");
        stageWidth = width - pad * 2f;
        float heroHeight = Math.Clamp(bodyHeight * .30f, 118f, 270f);
        var hero = Surface(content, "PlayerHero", pad, pad, stageWidth, heroHeight, ui.Colour("PanelBg"));
        var light = ui.New("ClubGlow", hero.transform);
        ui.Inset(light, 1f, 1f, 1f, 1f);
        glowTexture ??= (Texture2D)ui.Call("UiKit", "Paint", 64, 64, (Func<float, float, float>)((px, py) =>
            Math.Clamp(1f - MathF.Sqrt((px - 44f) * (px - 44f) + (py - 29f) * (py - 29f)) / 45f, 0f, 1f)));
        glow = (RawImage)ui.Call("UiKit", "AddRawImage", light, glowTexture, ui.Accent);
        glow.raycastTarget = false;

        float portraitWidth = Math.Min(heroHeight * 1.03f, stageWidth * .42f);
        var photoObject = ui.New("PlayerPortrait", hero.transform);
        ui.Place(photoObject, stageWidth - portraitWidth - 6f, 4f, portraitWidth, heroHeight - 5f);
        photo = (Image)ui.Call("UiKit", "AddImage", photoObject, null, uint.MaxValue);
        photo.preserveAspect = true;
        photo.raycastTarget = false;
        photo.enabled = false;

        float identityWidth = stageWidth - portraitWidth - 22f;
        float logoSide = Math.Clamp(heroHeight * .43f, 48f, 112f);
        const float identityLeft = 14f;
        const float captionHeight = 19f;
        float nickSize = Math.Min(Math.Clamp(identityWidth * .30f, 38f, 114f), heroHeight - logoSide - 46f);
        float nickHeight = nickSize + 10f;
        float identityY = (heroHeight - nickHeight - logoSide - captionHeight) / 2f;
        float clubY = identityY + nickHeight;
        player = Text(hero, "PlayerName", nickSize, true, uint.MaxValue,
            identityLeft, identityY, identityWidth, nickHeight);
        player.alignment = TextAlignmentOptions.Center;
        // Match the Grand Slam winner name rendered by MailTop20.
        player.characterSpacing = -1.5f;
        player.fontSizeMin = Math.Max(18f, nickSize * .36f);
        player.fontSizeMax = nickSize;
        player.enableAutoSizing = true;
        clubLogo = Logo(hero, "ReleaseClub", ImageLoaderType.TEAM,
            identityLeft + (identityWidth - logoSide) / 2f, clubY, logoSide);
        team = Text(hero, "TeamName", 13f, false, soft,
            identityLeft, clubY + logoSide, identityWidth, captionHeight);
        team.alignment = TextAlignmentOptions.Center;
        var divider = ui.New("HeroAccent", hero.transform);
        ui.Place(divider, 14f, heroHeight - 3f, stageWidth - 28f, 2f);
        heroLine = (Image)ui.Call("UiKit", "AddImage", divider, null, ui.Accent);
        heroLine.raycastTarget = false;

        float stageY = 2f * pad + heroHeight;
        float footerY = bodyHeight - 148f;
        float stageHeight = footerY - stageY - pad;
        side = Math.Min(stageWidth - 16f, stageHeight - 34f);
        stage = Surface(content, "StickerStage", pad, stageY, stageWidth, stageHeight, ui.Colour("PanelBg"));
        finish = Text(stage, "Finish", 13f, true, soft, 12f, stageHeight - 31f, stageWidth - 155f, 24f);
        float buttonWidth = Math.Min(130f, stageWidth * .48f);
        var expandButton = ui.Call("GearKit", "Button", stage.transform, "ExpandSticker", ModLocale.Pick("3D-просмотр", "3D view"), 13f, false, expand, clicks);
        ui.Call("GearKit", "PlaceButton", expandButton, stageWidth - buttonWidth - 10f,
            stageHeight - 37f, buttonWidth, 30f);

        var footer = Surface(content, "MajorFacts", pad, footerY, stageWidth, 134f, ui.Colour("PanelBg"));
        float textWidth = stageWidth - 72f;
        eventLogo = Logo(footer, "Organizer", ImageLoaderType.TOURNAMENT, 12f, 12f, 42f);
        tournament = Text(footer, "Major", 19f, true, uint.MaxValue, 64f, 8f, textWidth, 28f);
        dates = Text(footer, "Dates", 13f, false, soft, 64f, 36f, textWidth, 21f);
        var rule = ui.New("Separator", footer.transform);
        ui.Place(rule, 12f, 62f, stageWidth - 24f, 1f);
        ((Image)ui.Call("UiKit", "AddImage", rule, null, 0xFFFFFF26u)).raycastTarget = false;
        winnerLogo = Logo(footer, "ChampionLogo", ImageLoaderType.TEAM, 12f, 77f, 42f);
        winnerLabel = Text(footer, "WinnerLabel", 11f, true, ui.Colour("Gold"), 64f, 73f, textWidth, 20f);
        winnerLabel.text = ModLocale.Pick("ПОБЕДИТЕЛЬ МАЖОРА", "MAJOR WINNER");
        winner = Text(footer, "Champion", 17f, true, uint.MaxValue, 64f, 94f, textWidth, 25f);
        eventLinks = new[] { Link(eventLogo.gameObject, clicks, openEvent), Link(tournament.gameObject, clicks, openEvent) };
        winnerLinks = new[] { Link(winnerLogo.gameObject, clicks, openEvent), Link(winner.gameObject, clicks, openEvent) };
    }

    internal void Show(Issue issue, string club, int grade, string gradeName, TMP_FontAsset font,
        string date, string organizer, string championId, string champion, bool canOpen, bool changedEdition)
    {
        if (preview == null)
        {
            preview = StickerView.Create(stage.transform, side, true);
            preview.BakeSide = 512;
            preview.transform.SetAsFirstSibling();
            // Keep the art above the stage surface and behind its controls.
            preview.transform.SetSiblingIndex(1);
            ui.Place(preview.gameObject, (stageWidth - side) / 2f, 0f, side, side);
            var pointer = ui.New("StickerPointerArea", stage.transform);
            ui.Place(pointer, 0f, 0f, stageWidth, side);
            preview.PointerArea = pointer.GetComponent<RectTransform>();
            if (preview._turnedFace != null) preview._turnedFace.raycastTarget = true;
        }
        if (changedEdition)
        {
            player.text = issue.Nick;
            team.text = club;
            uint accent = DataBase<DataTeams, DataTeam>.Get(issue.Club) != null
                ? (uint)ui.Call("Theme", "TeamColour", issue.Club) : ui.Accent;
            ui.Tint(glow, (accent & 0xFFFFFF00u) | 0x72u);
            ui.Tint(heroLine, (accent & 0xFFFFFF00u) | 0xB0u);
            SetLogo(clubLogo, issue.Club, ImageLoaderType.TEAM);
            SetLogo(eventLogo, organizer, ImageLoaderType.TOURNAMENT);
            SetLogo(winnerLogo, championId, ImageLoaderType.TEAM);
            tournament.text = issue.Event + (canOpen ? " ›" : "");
            dates.text = date;
            winner.text = champion ?? "—";
            tournament.fontStyle = canOpen ? FontStyles.Bold | FontStyles.Underline : FontStyles.Bold;
            winner.fontStyle = canOpen && champion != null ? FontStyles.Bold | FontStyles.Underline : FontStyles.Bold;
            foreach (var link in eventLinks) link.interactable = canOpen;
            foreach (var link in winnerLinks) link.interactable = canOpen && champion != null;
        }
        finish.text = gradeName;
        preview.ShowAutograph(issue.Nick, issue.Club, (StickerRarity)grade, font);
    }

    internal void SetPortrait(Sprite sprite)
    {
        photo.sprite = sprite;
        photo.enabled = sprite != null;
    }

    internal void ReleaseText()
    {
        foreach (var text in fixedText)
            if (text != null) ui.Call("Fonts", "ExemptSize", text, false);
    }

    private GameObject Surface(GameObject parent, string name, float x, float y, float w, float h, uint color)
    {
        var go = ui.New(name, parent.transform);
        ui.Place(go, x, y, w, h);
        ui.Dress(go, color).raycastTarget = false;
        return go;
    }

    private ImageLoader Logo(GameObject parent, string name, ImageLoaderType type, float x, float y, float size)
    {
        var go = ui.New(name, parent.transform);
        ui.Place(go, x, y, size, size);
        var image = (Image)ui.Call("UiKit", "AddImage", go, null, uint.MaxValue);
        image.preserveAspect = true;
        image.enabled = false;
        var loader = go.AddComponent<ImageLoader>();
        loader._logo = image;
        loader._type = type;
        return loader;
    }

    private static void SetLogo(ImageLoader loader, string id, ImageLoaderType type)
    {
        loader._logo.sprite = null;
        loader.gameObject.SetActive(!string.IsNullOrWhiteSpace(id));
        if (!loader.gameObject.activeSelf) return;
        loader._logo.enabled = true;
        if (type == ImageLoaderType.TOURNAMENT && OrganizerArtwork.For(id) is Sprite supplied)
        {
            loader.enabled = false;
            loader._logo.sprite = supplied;
            loader._logo.color = Color.white;
            return;
        }
        loader.enabled = true;
        if (type == ImageLoaderType.TOURNAMENT) loader.InitTournamentByLogoKey(id);
        else loader.Init(id, type, true);
    }

    private Button Link(GameObject go, List<IntPtr> clicks, Action open)
    {
        var graphic = go.GetComponent<Graphic>();
        graphic.raycastTarget = true;
        var button = go.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        ui.Call("UiClicks", "OnClick", button, open);
        clicks.Add(button.Pointer);
        return button;
    }

    private TMP_Text Text(GameObject parent, string name, float size, bool bold, uint tint,
        float x, float y, float width, float height)
    {
        var text = ui.Text(parent, name, "", size, bold, tint);
        ui.Call("Fonts", "ExemptSize", text, true);
        fixedText.Add(text);
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        ui.Place(text, x, y, width, height);
        return text;
    }
}

using System;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;

using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static class Ladder
    {
        internal static uint Page => ui.Colour("Page");
        internal static uint Panel => ui.Colour("PanelBg");
        internal static uint Card => ui.Colour("Card");
        internal static uint Well => ui.Colour("Well");
        internal static uint HeadBg => ui.Colour("HeadBg");
        internal static uint RowAlt => ui.Colour("RowAlt");
        internal static uint Line => ui.Colour("Line");
        internal static uint ControlLine => ui.Colour("CardLine");
        internal const uint Text = 0xF5F5F5FF;
        internal static uint Heading => ui.Colour("SoftText");
        internal static uint Secondary => ui.Colour("SoftText");
        internal static uint Placeholder => ui.Colour("DimText");
        internal static uint Accent => ProfileOrange;
        internal static uint Hover => ui.Colour("Hover");
        internal const float Header = 32, Row = 48, Tabs = 40;
        internal const float Pad = 24, RankX = 12, PlayerX = 64, PortraitSlot = 44, NickX = PlayerX + PortraitSlot + 8;
        internal const float AvatarSize = 36, FlagWidth = 22, FlagHeight = 16;
        internal const float SkillSize = 24, Radius = 6;
        internal const float TabsTop = 12, TabMaxWidth = 152, CountWidth = 128;
        internal const float FilterGap = 8, ControlHeight = 36, ControlsBottom = 16, ResetWidth = 84, PageButton = 32;
        internal const float Country = .56f, Skill = .79f;
        internal const int NormalSize = 14, SecondarySize = 12;

        internal static readonly uint[] LevelColors = { 0xEEEEEEFF, 0x1CE400FF, 0x1CE400FF, 0xFFC800FF, 0xFFC800FF,
            0xFFC800FF, 0xFFC800FF, 0xFF6309FF, 0xFF6309FF, 0xEF2828FF };
    }

    private readonly record struct LadderColumns(float Width)
    {
        public float Country => Width * Ladder.Country;
        public float Skill => Width * Ladder.Skill;
        public float Elo => Width - 16 - EloWidth / 2;
        public float CountryWidth => Math.Min(Width * .23f, 172);
        public float EloWidth => Math.Min(Width * .124f, 104);
        public float NickWidth => Mathf.Max(32, Country - CountryWidth / 2 - Ladder.NickX - 8);
    }

    private static float ladderTableWidth;
    private static readonly NumberFormatInfo LadderNumber = new() { NumberGroupSeparator = "\u00a0", NumberDecimalDigits = 0 };
    private static Sprite ladderDisc;
    private static readonly Sprite[] localLevels = new Sprite[10];
    private static readonly Sprite[] challengerCapsules = new Sprite[4];
    private const float ChallengerHeight = 24;
    private static Texture2D challengerGlyphAtlas;

    private static Color32 LadderColour(uint rgba) => new((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);

    private static TMP_Text LadderText(GameObject parent, string id, string value, float x, float y, float w, float h,
        int size, bool bold, uint colour, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        var text = Draw(parent, id, value, x, y, w, h, size, bold, colour, align);
        StyleLadderText(text, size, colour);
        return text;
    }

    private static void StyleLadderText(TMP_Text text, int size, uint colour)
    {
        text.enableAutoSizing = false;
        ui.Call("Fonts", "SetSize", text, (float)size);
        text.characterSpacing = 0;
        text.color = LadderColour(colour);
    }
    private static Image LadderFill(GameObject parent, string id, float x, float y, float w, float h, uint colour)
    {
        var node = ui.New(id, parent.transform);
        ui.Place(node, x, y, w, h);
        var image = node.AddComponent<Image>();
        image.color = LadderColour(colour);
        image.raycastTarget = false;
        return image;
    }

    private static GameObject LadderTab(string id, string title, float x, float y, float w, Action click)
    {
        var surface = LadderFill(panel, id, x, y, w, Ladder.Tabs, 0).gameObject;
        var overlay = LadderFill(surface, "Hover", 0, 0, w, Ladder.Tabs - 2, Ladder.Hover);
        overlay.gameObject.SetActive(false);
        var label = LadderText(surface, "Label", title, 8, 0, w - 16, Ladder.Tabs - 2,
            Ladder.NormalSize, false, Ladder.Secondary);
        LadderFill(surface, "Underline", 8, Ladder.Tabs - 2, Mathf.Min(w - 16, label.preferredWidth), 2, Ladder.Accent);
        Bind(surface, click);
        var button = surface.GetComponent<Button>();
        ui.Call("UiClicks", "OnHover", button, (Action<bool>)(on => overlay.gameObject.SetActive(on)));
        return surface;
    }

    private static GameObject LadderButton(GameObject parent, string id, string label, float x, float y, float width,
        float height, bool filled, Action click)
    {
        var node = ui.New(id, parent.transform);
        ui.Place(node, x, y, width, height);
        ui.Dress(node, filled ? Ladder.Well : 0, filled ? Ladder.ControlLine : 0, Ladder.Radius);
        var overlay = LadderFill(node, "Hover", 0, 0, width, height, Ladder.Hover);
        overlay.gameObject.SetActive(false);
        LadderText(node, "Label", label, 0, 0, width, height, Ladder.NormalSize, true,
            filled ? Ladder.Text : Ladder.Secondary, TextAlignmentOptions.Midline);
        Bind(node, click);
        ui.Call("UiClicks", "OnHover", node.GetComponent<Button>(), (Action<bool>)(on => overlay.gameObject.SetActive(on)));
        return node;
    }

    private static void StyleLadderPicker(object picker)
    {
        // Keep UiPicker's original button, callbacks and popup; only reskin its closed field.
        if (picker.GetType().GetProperty("Field")?.GetValue(picker) is not GameObject field) return;
        var background = field.GetComponent<Image>();
        var border = field.transform.Find("EMCardLine")?.GetComponent<Image>();
        var sample = ui.New("FilterSkinSample", field.transform);
        ui.Inset(sample, 0, 0, 0, 0);
        var skin = ui.Dress(sample, Ladder.Well, Ladder.Line, Ladder.Radius);
        CopyLadderImageStyle(background, skin);
        CopyLadderImageStyle(border, sample.transform.Find("EMCardLine")?.GetComponent<Image>());
        sample.SetActive(false);
        UnityEngine.Object.Destroy(sample);
        var caption = field.transform.Find("Caption")?.GetComponent<TMP_Text>();
        if (caption != null)
            StyleLadderText(caption, Ladder.NormalSize, Ladder.Text);
        var arrow = field.transform.Find("Arrow")?.GetComponent<RawImage>();
        if (arrow != null) arrow.color = LadderColour(Ladder.Secondary);
    }

    private static void CopyLadderImageStyle(Image target, Image source)
    {
        if (target == null || source == null) return;
        target.sprite = source.sprite;
        target.type = source.type;
        target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        target.color = source.color;
    }

    private static void PrepareLadderArt()
    {
        // Managed references can outlive their native sprites after a skin reload.
        // Validate each asset separately so a lost sprite can be recreated.
        if (!LadderArtAlive(ladderDisc)) ladderDisc = LadderCircle("FACEIT avatar mask", 0);
        for (int i = 0; i < localLevels.Length; i++)
            if (!LadderArtAlive(localLevels[i]))
                localLevels[i] = LoadLocalBadge($"skill_level_{i + 1}.png");
        for (int i = 0; i < challengerCapsules.Length; i++)
        {
            if (LadderArtAlive(challengerCapsules[i])) continue;
            string name = $"challenger-capsule-{i + 1}.png";
            using var stream = typeof(FaceitScouting).Assembly.GetManifestResourceStream("faceit.badges." + name);
            if (stream == null) throw new InvalidDataException(name);
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, bytes.ToArray(), false))
            {
                UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException(name);
            }
            challengerCapsules[i] = LadderSprite(texture, name, new Vector4(42, 0, 84, 0));
        }
    }

    private static bool LadderArtAlive(Sprite sprite) => sprite != null && sprite.texture != null;

    private static Sprite LoadLocalBadge(string name)
    {
        byte[] data = null;
        string path = Path.Combine(BepInEx.Paths.BepInExRootPath, "emskin", name);
        if (File.Exists(path))
        {
            try { data = File.ReadAllBytes(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        if (data == null)
        {
            using var stream = typeof(FaceitScouting).Assembly.GetManifestResourceStream("faceit.badges." + name);
            if (stream != null)
            {
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                data = copy.ToArray();
            }
        }
        if (data == null) return null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (ImageConversion.LoadImage(texture, data, false))
            return LadderSprite(texture, name);
        UnityEngine.Object.Destroy(texture);
        return null;
    }

    private static Sprite LadderCircle(string name, float stroke)
    {
        const int resolution = 48;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        float radius = resolution / 2f - 1;
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            float distance = new Vector2(x + .5f - resolution / 2f, y + .5f - resolution / 2f).magnitude;
            float alpha = Mathf.Clamp01(radius + .5f - distance);
            if (stroke > 0) alpha *= Mathf.Clamp01(distance - radius + stroke * 2 + .5f);
            texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        texture.Apply(false, true);
        return LadderSprite(texture, name);
    }

    private static Sprite LadderSprite(Texture2D texture, string name, Vector4 border = default)
    {
        texture.name = name;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f),
            100, 0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return sprite;
    }

    private static void BuildLadderPortrait(GameObject parent, Player player, float rowHeight)
    {
        const float size = Ladder.AvatarSize;
        float x = Ladder.PlayerX + (Ladder.PortraitSlot - size) / 2;
        float y = (rowHeight - size) / 2;
        var clip = LadderFill(parent, "Avatar", x, y, size, size, Ladder.Line);
        clip.sprite = ladderDisc;
        clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var initial = LadderText(clip.gameObject, "Initial", player.Nick.Substring(0, 1).ToUpperInvariant(), 0, 0,
            size, size, 16, true, Ladder.Secondary, TextAlignmentOptions.Midline);
        // Crop cleanly centered on upper torso/face inside circular avatar.
        float portraitSize = size * 1.55f;
        var image = ImageSlot(clip.gameObject, "Portrait", ImageLoaderType.PLAYER, player.Id,
            (size - portraitSize) / 2, -size * .08f, portraitSize, portraitSize);
        if (image.sprite != null) initial.gameObject.SetActive(false);
        else pendingImages.Add((image, initial.gameObject));
    }

    private static void BuildLadderFlag(GameObject parent, Player player, LadderColumns columns, float rowHeight, bool russian)
    {
        if (string.IsNullOrEmpty(player.Country)) return;
        float x = columns.Country - columns.CountryWidth / 2;
        LadderText(parent, "Country", CountryName(player.Country, russian), x + Ladder.FlagWidth + 8,
            0, columns.CountryWidth - Ladder.FlagWidth - 8, rowHeight, Ladder.SecondarySize, false, Ladder.Secondary);
        var flag = ui.New("FlagClip", parent.transform);
        ui.Place(flag, x, (rowHeight - Ladder.FlagHeight) / 2, Ladder.FlagWidth, Ladder.FlagHeight);
        ui.Dress(flag, Ladder.Text, 0, 4).raycastTarget = false;
        flag.AddComponent<Mask>().showMaskGraphic = false;
        var image = ImageSlot(flag, "Flag", ImageLoaderType.FLAG, player.Country, 0, 0, Ladder.FlagWidth, Ladder.FlagHeight);
        image.preserveAspect = false;
    }
    private static int ChallengerRank(Player player) =>
        seasonOffset == 0 && player.Level == 10 && player.GlobalRank is > 0 and <= 1000 ? player.GlobalRank : 0;

    // Image glyphs are independent of EMSkin's TMP font and size refresh.
    private static RawImage[] CreateChallengerNumber(GameObject parent)
    {
        if (challengerGlyphAtlas == null)
        {
            using var source = typeof(FaceitScouting).Assembly.GetManifestResourceStream("faceit.badges.challenger-geist-glyphs.png");
            if (source == null) throw new InvalidDataException("Challenger glyph atlas missing");
            using var bytes = new MemoryStream();
            source.CopyTo(bytes);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, bytes.ToArray(), true))
            {
                UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException("Could not load Challenger glyph atlas");
            }
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            challengerGlyphAtlas = texture;
        }

        var glyphs = new RawImage[5];
        for (int i = 0; i < glyphs.Length; i++)
        {
            var glyph = ui.New("RankGlyph" + i, parent.transform).AddComponent<RawImage>();
            glyph.texture = challengerGlyphAtlas;
            glyph.raycastTarget = false;
            glyphs[i] = glyph;
        }
        return glyphs;
    }

    private static float SetChallengerBadge(Image image, RawImage[] glyphs, int rank)
    {
        const float padding = 6, emblemWidth = 22, glyphWidth = 11, glyphAdvance = 9.5f, glyphHeight = 20;
        string number = "#" + rank.ToString(CultureInfo.InvariantCulture);
        for (int i = 0; i < glyphs.Length; i++)
        {
            var glyph = glyphs[i];
            bool visible = i < number.Length;
            glyph.enabled = visible;
            if (!visible) continue;
            int index = i == 0 ? 0 : number[i] - '0' + 1;
            glyph.uvRect = new Rect(index / 11f, 0, 1 / 11f, 1);
            ui.Place(glyph.gameObject, padding + i * glyphAdvance, (ChallengerHeight - glyphHeight) / 2,
                glyphWidth, glyphHeight);
        }
        image.sprite = challengerCapsules[Math.Min(rank, 4) - 1];
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 3.5f;
        return (number.Length - 1) * glyphAdvance + glyphWidth + padding + emblemWidth;
    }

    private static void StyleLadderSkill(RankingRow row, float center, float height, int rank, int level, bool challenger)
    {
        row.Challenger.SetActive(challenger);
        float top = (height - Ladder.SkillSize) / 2;
        if (!challenger)
        {
            row.LevelPlate.SetActive(true);
            row.LevelIcon.sprite = localLevels[level - 1];
            row.LevelIcon.enabled = row.LevelIcon.sprite != null;
            row.Level.text = row.LevelIcon.enabled ? "" : level.ToString(CultureInfo.InvariantCulture);
            ui.Place(row.LevelPlate, center - Ladder.SkillSize / 2, top, Ladder.SkillSize, Ladder.SkillSize);
            row.Level.color = LadderColour(Ladder.LevelColors[level - 1]);
            return;
        }

        row.LevelPlate.SetActive(false);
        float width = SetChallengerBadge(row.ChallengerFill, row.ChallengerRank, rank);
        ui.Place(row.Challenger, center - width / 2, (height - ChallengerHeight) / 2, width, ChallengerHeight);
    }
}

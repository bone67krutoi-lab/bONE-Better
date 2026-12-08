using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private static readonly string[] clubMapIds =
        { "Inferno", "Cache", "Mirage", "Dust", "Nuke", "Ancient", "Anubis", "Overpass", "Train" };
    private static readonly Dictionary<string, Texture2D> clubMapTextures = new(StringComparer.Ordinal);
    private static ConfigEntry<string> clubBackdrop;
    private static RawImage clubBackground;
    private static Image clubMapSource;
    private static string loadingClubMap;
    private static float mapLoadDeadline;
    private static bool clubMapPicker, clubInspect;
    private static int clubFilter;

    private static void DrawClubInventory(Wallet wallet, string path, float width)
    {
        clubBackdrop ??= BetterPlugin.Instance.Config.Bind("Inventory", "ClubBackdrop", "Inferno", "Map backdrop in club inventory. Empty disables it.");
        const float left = 24, top = 78;
        float height = drawnSize.y - top - 20;
        var stage = Surface(panel, "ClubGrid", left, top, width, height, ui.Colour("Well"), 0, 12);
        stage.AddComponent<Mask>().showMaskGraphic = true;
        DrawClubBackdrop(stage, width, height);

        var all = CatalogProducts.Where(item => wallet.Owned.GetValueOrDefault(item.Id) > 0)
            .Concat(wallet.Drops.Where(drop => drop.Key != reel?.InstanceId).Select(drop => DropProduct(drop.Key, drop.Value)))
            .ToArray();
        int total = all.Sum(item => Quantity(wallet, item.Id));
        float backdropW = Mathf.Min(212, width * .40f);
        Text(stage, Local("Инвентарь клуба", "Club inventory"), 18, 12, width - backdropW - 44, 35, 25, true);
        Button(stage, "ClubBackdrop", Local("Фон · ", "Backdrop · ") + ClubMapName(clubBackdrop.Value),
            width - backdropW - 18, 14, backdropW, 36, clubMapPicker, () => { clubMapPicker = !clubMapPicker; Render(); }, translucent: true);
        string[] labels = { Local("Все", "All"), Local("Скины", "Skins"), Local("Кейсы", "Cases"), Local("Ключи", "Keys") };
        bool headerFilters = width >= 820;
        float optionW = Mathf.Min(106, (width - (headerFilters ? backdropW + 260 : 166)) / labels.Length);
        float filtersW = optionW * labels.Length + 8;
        Text(stage, string.IsNullOrEmpty(status) ? Local("Предметов · ", "Items · ") + total.ToString("N0") : status,
            filtersW + 28, 76, width - filtersW - 46, 39, 15, false, TextAlignmentOptions.MidlineRight);
        var filters = Surface(stage, "ClubFilters", headerFilters ? width - backdropW - filtersW - 34 : 18,
            headerFilters ? 12 : 76, filtersW, 39, (ui.Colour("Well") & 0xFFFFFF00u) | 0x68u, 0, 8);
        for (int i = 0; i < labels.Length; i++)
        {
            int filter = i;
            Choice(filters, "ClubFilter" + i, labels[i], 4 + i * optionW, 4, optionW, 31, clubFilter == i, () =>
            {
                clubFilter = filter;
                clubMapPicker = false;
                clubInspect = false;
                collectionPage = 0;
                status = "";
                Render();
            });
            var tabBackground = filters.transform.Find("ClubFilter" + i).GetComponent<Image>();
            var tint = tabBackground.color;
            tint.a *= clubFilter == i ? .78f : .45f;
            tabBackground.color = tint;
        }
        var items = all.Where(item => clubFilter switch
        {
            1 => item.Wear.HasValue,
            2 => item.Group == "case",
            3 => item.Group == "key",
            _ => true
        }).ToArray();

        DrawClubTiles(stage, items, wallet, width, height);
        if (clubMapPicker) DrawClubMapPicker(stage, width, backdropW);
        if (clubInspect)
        {
            var selected = Array.Find(all, item => item.Id == selectedId);
            if (selected != null)
            {
                DrawClubInspect(selected, wallet, path, width, height);
                if (issuePicker) DrawIssuePicker(selected, path, width, height);
            }
            else clubInspect = clubMenu = false;
        }
        DrawReel();
    }

    private static void DrawClubTiles(GameObject stage, Product[] items, Wallet wallet, float width, float height)
    {
        const float pad = 18, gap = 12, gridTop = 129;
        if (items.Length == 0)
        {
            Text(stage, clubFilter == 0 ? Local("Инвентарь пока пуст", "Your inventory is empty")
                : Local("В этой категории пока пусто", "No items in this category"), pad, gridTop, width - 2 * pad, 38, 19, true);
            if (clubFilter == 0)
                Button(stage, "BrowseClubMarket", Local("На торговую площадку", "Browse marketplace"), pad, gridTop + 43, 220, 38, false,
                    () => { tab = 1; clubMapPicker = false; Render(); });
            return;
        }

        float gridW = width - 2 * pad;
        int columns = Mathf.Clamp(Mathf.FloorToInt((gridW + gap) / 184), 2, 7);
        float tileW = (gridW - gap * (columns - 1)) / columns;
        float tileH = Mathf.Clamp(tileW * .84f, 146, 202);
        int visibleRows = Mathf.Clamp(Mathf.FloorToInt((height - gridTop - 49 + gap) / (tileH + gap)), 1, 5);
        int perPage = visibleRows * columns;
        int pageCount = (items.Length + perPage - 1) / perPage;
        int focused = Array.FindIndex(items, item => item.Id == selectedId);
        if (clubInspect && focused >= 0) collectionPage = focused / perPage;
        collectionPage = Mathf.Clamp(collectionPage, 0, pageCount - 1);
        int start = collectionPage * perPage;
        for (int i = 0; i < Math.Min(perPage, items.Length - start); i++)
        {
            var item = items[start + i];
            bool equipped = wallet.Equipped == item.Id;
            bool focus = clubInspect && item.Id == selectedId;
            var tile = ActionSurface(stage, "ClubItem-" + item.Id, pad + i % columns * (tileW + gap),
                gridTop + i / columns * (tileH + gap), tileW, tileH,
                (ui.Colour("Well") & 0xFFFFFF00u) | 0x78u, focus ? SelectionLine : QuietLine, 9,
                () => ShowClubInspect(item, false));
            rightClicks[tile.GetComponent<Button>().Pointer] = () => ShowClubInspect(item, true);
            DrawClubTile(tile, item, Quantity(wallet, item.Id), equipped, tileW, tileH, wallet.Issued.ContainsKey(item.Id));
        }
        if (pageCount > 1)
        {
            float y = height - 43;
            Text(stage, $"{collectionPage + 1} / {pageCount}", width - 132, y, 72, 32, 15, true, TextAlignmentOptions.Center);
            if (collectionPage > 0) Button(stage, "PreviousItems", "‹", width - 166, y, 32, 32, false, () => ChangeClubPage(-1));
            if (collectionPage + 1 < pageCount) Button(stage, "NextItems", "›", width - 58, y, 32, 32, false, () => ChangeClubPage(1));
        }
    }

    private static void ChangeClubPage(int delta)
    {
        collectionPage += delta;
        clubMapPicker = false;
        Render();
    }

    private static void DrawClubTile(GameObject tile, Product item, int quantity, bool equipped, float width, float height, bool issued = false)
    {
        float imageH = height - 57;
        uint rarity = item.Rarity == 0 ? ui.Colour("Line") : item.Rarity;
        var frame = Surface(tile, "ItemArtwork", 5, 5, width - 10, imageH,
            (ui.Colour("PanelBg") & 0xFFFFFF00u) | 0x38u, 0, 6);
        DrawRarityGlow(frame, item.Rarity, width - 10, imageH, opacity: 112);
        DrawArt(frame, ArtOf(item), 10, 9, width - 30, imageH - 18);
        Surface(tile, "ItemCaption", 5, imageH + 5, width - 10, height - imageH - 10,
            (ui.Colour("Well") & 0xFFFFFF00u) | 0xC8u, 0, 5);
        Surface(tile, "ItemRarity", 5, imageH + 3, width - 10, 3, rarity, 0, 1);
        if (quantity > 1 || equipped || issued)
        {
            string mark = issued ? Local("Выдан", "Issued") : equipped ? Local("Выбран", "Selected") : $"×{quantity}";
            float markW = issued || equipped ? 78 : 44;
            var badge = Surface(tile, "ItemMark", width - markW - 10, 10, markW, 22,
                equipped ? ui.Accent : ui.Colour("Well"), 0, 5);
            Text(badge, mark, 4, 0, markW - 8, 22, 14, true, TextAlignmentOptions.Center,
                equipped ? (uint)ui.Static("ButtonSkin", "OnAccent") : uint.MaxValue);
        }
        Text(tile, ProductName(item), 11, height - 47, width - 22, 23, 16, true);
        string detail = item.Wear is decimal wear ? WearCodes[WearGrade(wear)] + "  " + wear.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture)
            : item.Group == "case" ? Local("Кейс", "Case") : Local("Ключ", "Key");
        Text(tile, detail, 11, height - 25, width - 22, 20, 14, false);
    }

    private static void ShowClubInspect(Product item, bool actions)
    {
        selectedId = item.Id;
        clubInspect = true;
        clubMenu = actions;
        issuePicker = false;
        clubMapPicker = false;
        status = "";
        Render();
    }

    private static void DrawClubInspect(Product item, Wallet wallet, string path, float width, float height)
    {
        var shade = ui.New("ClubInspectShade", panel.transform);
        ui.Inset(shade, 0, 0, 0, 0);
        var blocker = shade.AddComponent<Image>();
        blocker.color = new Color(0, 0, 0, .60f);
        blocker.raycastTarget = true;
        float sheetW = Mathf.Min(1030, width - 28);
        float sheetH = Mathf.Clamp(height - 24, 382, 670);
        var sheet = Surface(shade, "ClubInspect", (drawnSize.x - sheetW) / 2, (drawnSize.y - sheetH) / 2,
            sheetW, sheetH, ui.Colour("PanelBg"), ui.Colour("Line"), 14);
        Button(sheet, "CloseClubInspect", "×", sheetW - 49, 12, 36, 34, false, () =>
        {
            clubInspect = clubMenu = issuePicker = false;
            Render();
        }, translucent: true);
        Text(sheet, ProductName(item), 18, 9, sheetW - 80, 42, 23, true);
        float artHeight = sheetH - 237;
        var preview = Surface(sheet, "ClubInspectArtwork", 16, 57, sheetW - 32, artHeight, ui.Colour("Well"), 0, 10);
        DrawRarityGlow(preview, item.Rarity, sheetW - 32, artHeight);
        DrawArt(preview, ArtOf(item) + "-large", 20, 14, sheetW - 72, artHeight - 28, 1.65f);
        float dataY = 62 + artHeight;
        if (item.Wear is decimal wear) DrawWear(sheet, wear, 20, dataY, sheetW - 40);
        else Text(sheet, Local("В наличии · ", "Owned · ") + Quantity(wallet, item.Id), 20, dataY, sheetW - 40, 35, 17, false);
        if (wallet.Issued.TryGetValue(item.Id, out var recipient))
            Text(sheet, Local("У игрока ", "Issued to ") + (DataBase<DataPlayers, DataPlayer>.Get(recipient)?.Nick ?? recipient),
                20, dataY + 45, sheetW - 40, 20, 14, false, TextAlignmentOptions.MidlineRight);
        DrawClubActions(sheet, item, wallet, path, dataY + 58, sheetW);
        if (!string.IsNullOrEmpty(status))
            Text(sheet, status, 20, sheetH - 24, sheetW - 40, 19, 14, false, TextAlignmentOptions.MidlineRight);
    }

    private static string ClubMapName(string id) => id switch
    {
        "Dust" => "Dust II",
        null or "" => Local("Без карты", "None"),
        _ => id
    };

    private static void DrawClubMapPicker(GameObject stage, float width, float buttonWidth)
    {
        var picker = Surface(stage, "ClubMaps", width - buttonWidth - 18, 54, buttonWidth,
            12 + (clubMapIds.Length + 1) * 32, ui.Colour("Well"), ui.Colour("Line"), 9);
        picker.GetComponent<Image>().raycastTarget = true;
        for (int i = 0; i <= clubMapIds.Length; i++)
        {
            string id = i == clubMapIds.Length ? "" : clubMapIds[i];
            Choice(picker, "ClubMap-" + (id == "" ? "None" : id), ClubMapName(id), 6, 6 + i * 32, buttonWidth - 12, 30,
                clubBackdrop.Value == id, () => { clubBackdrop.Value = id; clubMapPicker = false; Render(); });
        }
    }

    private static void DrawClubBackdrop(GameObject stage, float width, float height)
    {
        string map = clubBackdrop.Value;
        if (!clubMapIds.Contains(map)) return;
        var picture = ui.New("ClubMapBackdrop", stage.transform);
        ui.Inset(picture, 0, 0, 0, 0);
        clubBackground = picture.AddComponent<RawImage>();
        clubBackground.raycastTarget = false;
        clubBackground.enabled = false;
        clubBackground.color = new Color(1, 1, 1, .84f);
        var fit = picture.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        if (clubMapTextures.TryGetValue(map, out var texture) && texture != null) SetClubBackdrop(texture);
        else
        {
            var source = ui.New("ClubMapSource", stage.transform);
            clubMapSource = source.AddComponent<Image>();
            clubMapSource.raycastTarget = false;
            clubMapSource.enabled = false;
            var loader = source.AddComponent<ImageLoader>();
            loader._logo = clubMapSource;
            loader._type = ImageLoaderType.MAP;
            loader.Init(map, ImageLoaderType.MAP);
            loadingClubMap = map;
            mapLoadDeadline = Time.unscaledTime + 4;
        }
        Surface(stage, "ClubBackdropShade", 0, 0, width, height, 0x0F132196u, 0, 0);
    }

    private static void SetClubBackdrop(Texture2D texture)
    {
        clubBackground.GetComponent<AspectRatioFitter>().aspectRatio = texture.width / (float)texture.height;
        clubBackground.texture = texture;
        clubBackground.enabled = true;
    }

    private static void PumpClubBackdrop()
    {
        if (clubMapSource == null || clubBackground == null) return;
        var sprite = clubMapSource.sprite;
        if (sprite == null && Time.unscaledTime < mapLoadDeadline) return;
        UnityEngine.Object.Destroy(clubMapSource.gameObject);
        clubMapSource = null;
        if (sprite == null) return;
        try
        {
            var blurred = BlurClubMap(sprite);
            clubMapTextures[loadingClubMap] = blurred;
            SetClubBackdrop(blurred);
        }
        catch (Exception ex) { BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Map backdrop: " + ex.Message); }
    }

    private static Texture2D BlurClubMap(Sprite sprite)
    {
        var source = sprite.texture;
        var area = sprite.rect;
        const int width = 384;
        int height = Mathf.Clamp(Mathf.RoundToInt(width * area.height / area.width), 90, 384);
        var reduced = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var output = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(source, reduced, new Vector2(area.width / source.width, area.height / source.height),
                new Vector2(area.x / source.width, area.y / source.height));
            RenderTexture.active = reduced;
            output.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            Color32[] pixels = output.GetPixels32();
            var work = new Color32[pixels.Length];
            BlurMapAxis(pixels, work, width, height, horizontal: true);
            BlurMapAxis(work, pixels, width, height, horizontal: false);
            output.SetPixels32(pixels);
            output.Apply(false, true);
            output.filterMode = FilterMode.Bilinear;
            output.wrapMode = TextureWrapMode.Clamp;
            return output;
        }
        catch { UnityEngine.Object.Destroy(output); throw; }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(reduced);
        }
    }

    private static void BlurMapAxis(Color32[] source, Color32[] target, int width, int height, bool horizontal)
    {
        const int radius = 2;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int r = 0, g = 0, b = 0;
            for (int offset = -radius; offset <= radius; offset++)
            {
                int sx = horizontal ? Math.Clamp(x + offset, 0, width - 1) : x;
                int sy = horizontal ? y : Math.Clamp(y + offset, 0, height - 1);
                var colour = source[sy * width + sx];
                r += colour.r;
                g += colour.g;
                b += colour.b;
            }
            const int count = 2 * radius + 1;
            target[y * width + x] = new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private const string StateKey = "bone:club-items:v2:";
    private sealed record UnboxedItem(string Id, string Name, decimal Wear, int Tier, bool StatTrak, int? MarketPrice = null);
    private sealed record PoolItem(string Id, string Name, decimal Min, decimal Max, bool StatTrak, int Tier);
    private sealed record CasePool(string Id, string Key, PoolItem[] Pool);
    private sealed record Reveal(UnboxedItem Winner, UnboxedItem[] Strip, string InstanceId);
    private static readonly int[] TierWeights = { 3125, 625, 125, 25, 10 };
    private static readonly uint[] TierColours = { 0x638CF5FF, 0x9E7AF4FF, 0xE66CCDFF, 0xF47B7FFF, 0xFFD378FF };
    private static readonly Dictionary<IntPtr, Action> rightClicks = new();
    private static CasePool[] pools;
    private static bool clubMenu;
    private static Reveal reel;
    private static RectTransform tape;
    private static float reelStart, reelDistance;
    private static GameObject playerPanel;
    private static string inventoryPlayer;
    private static int inventoryDay;
    private static float inventoryTop;
    private static Product[] personalSkins;
    private static Product[][] loadoutPools;
    private static readonly string[] LoadoutGroups =
        { "Knife", "Gloves", "AK-47", "M4A1-S", "M4A4", "AWP", "USP-S", "Glock-18", "Desert Eagle" };

    private static Product[] WithLoadout(uint seed, int day)
    {
        loadoutPools ??= LoadoutGroups.Select(group => personalSkins.Where(p => group switch
        {
            "Knife" => p.Category == 4,
            "Gloves" => p.Category == 5,
            _ => p.Name.StartsWith(group + " | ", StringComparison.Ordinal)
        }).ToArray()).ToArray();
        var result = new List<Product>();
        for (int i = 0; i < loadoutPools.Length; i++)
        {
            var pool = loadoutPools[i];
            if (pool.Length == 0) continue;
            int index = PersonalSkinHoldings.LoadoutIndex(seed, day, ItemHash(LoadoutGroups[i]), pool.Length);
            result.Add(pool[index]);
        }
        result.AddRange(PersonalSkinHoldings.At(seed, day, personalSkins.Length).Select(index => personalSkins[index]));
        return result.DistinctBy(item => item.Id).ToArray();
    }

    private static long InventoryMarketValue(Product item)
    {
        var reference = inventoryDefinitions.GetValueOrDefault(ArtOf(item)) ?? item;
        double condition = item.Wear is decimal wear && reference.Wear is decimal anchor ? WearPriceFactor(wear, anchor) : 1;
        return MarketQuote(reference, inventoryDay, condition);
    }


    private static bool CanChangeInventory(string path) => StorePath() == path &&
        !CalendarController.IsDayBeingComputed && CalendarController.Instance?.IsDayInProgress != true;

    private static void Commit(Wallet wallet, int dollars = 0, string description = null)
    {
        var club = GlobalValues.DataTeam ?? throw new InvalidOperationException("No active club");
        var keys = club.SentContractExpiryKeys ??= new();
        string entry = StateKey + JsonSerializer.Serialize(wallet with { Credits = 0 });
        int index = -1;
        string previous = null;
        for (int i = 0; i < keys.Count; i++)
        {
            if (keys[i]?.StartsWith(StateKey, StringComparison.Ordinal) != true) continue;
            index = i; previous = keys[i]; break;
        }
        var finance = dollars == 0 ? null : FinancesEventEngine.Instance ?? throw new InvalidOperationException("Finance unavailable");
        int balance = dollars == 0 ? 0 : DataFinances.Get(BudgetType.OPERATIONAL);
        if (dollars < 0 && balance < -dollars) throw new InvalidOperationException("Insufficient operations budget");
        if (index < 0) keys.Add(entry);
        else keys[index] = entry;
        try
        {
            if (dollars != 0)
            {
                finance.FinanceOperation(dollars, FinanceType.SHOP, description);
                if (DataFinances.Get(BudgetType.OPERATIONAL) != balance + dollars)
                    throw new InvalidOperationException("Operations budget did not receive the expected transaction");
            }
        }
        catch
        {
            if (dollars == 0 || DataFinances.Get(BudgetType.OPERATIONAL) == balance)
            {
                if (index < 0) keys.Remove(entry);
                else keys[index] = previous;
            }
            throw;
        }
    }

    private static string ArtOf(Product p) => p.Art ?? p.Id;
    private static int Quantity(Wallet wallet, string id) => wallet.Drops.ContainsKey(id) ? 1 : wallet.Owned.GetValueOrDefault(id);
    private static Dictionary<string, Product> inventoryDefinitions;

    private static Product DropProduct(string id, UnboxedItem item)
    {
        inventoryDefinitions ??= CatalogProducts.ToDictionary(product => product.Id, StringComparer.Ordinal);
        inventoryDefinitions.TryGetValue(item.Id, out var definition);
        return new Product(id, (item.StatTrak ? "StatTrak™ " : "") + item.Name,
            item.MarketPrice ?? new[] { 35, 100, 250, 600, 1500 }[item.Tier],
            item.MarketPrice.HasValue ? "market" : "drop", item.Wear, item.Id,
            definition?.Category ?? 1, definition?.Rarity ?? TierColours[item.Tier]);
    }

    internal static void OpenClubInventory()
    {
        MainWindows.Instance?.SwitchWindows(WindowKey);
        if (window == null || !window.gameObject.activeInHierarchy) return;
        tab = 2;
        selectedId = null;
        collectionPage = clubFilter = 0;
        clubInspect = clubMenu = clubMapPicker = issuePicker = false;
        Render();
    }

    private static void AttachInventoryViews(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(Button), nameof(UnityEngine.UI.Button.OnPointerClick)),
            prefix: new HarmonyMethod(typeof(InventoryShop), nameof(HandleRightClick)));
        harmony.Patch(AccessTools.Method(ui.Type("PlayerFrame"), "OnTab"),
            prefix: new HarmonyMethod(typeof(InventoryShop), nameof(ClosePlayerInventory)));
        harmony.Patch(AccessTools.Method(ui.Type("PlayerFrame"), "Teardown"),
            prefix: new HarmonyMethod(typeof(InventoryShop), nameof(ClosePlayerInventory)));
    }

    private static bool HandleRightClick(Button __instance, PointerEventData __0)
    {
        if (__0?.button != PointerEventData.InputButton.Right || panel == null || !panel.activeInHierarchy ||
            !rightClicks.TryGetValue(__instance.Pointer, out var action)) return true;
        action();
        return false;
    }

    private static void DrawClubActions(GameObject host, Product product, Wallet wallet, string path, float y, float width)
    {
        bool skin = product.Wear.HasValue;
        float slotW = Mathf.Min(176, (width - 56) / 2);
        if (product.Group == "case")
        {
            var pool = LoadPools().FirstOrDefault(p => p.Id == product.Id);
            if (pool != null && wallet.Owned.GetValueOrDefault(pool.Key) > 0)
                Button(host, "Unbox-" + product.Id, Local("Открыть кейс", "Open case"), 20, y, slotW, 36, true,
                    () => OpenCase(pool, path), translucent: true, icon: "case");
            else Text(host, Local("Нужен подходящий ключ", "Matching key required"), 20, y, width - 40, 35, 14, false);
            Text(host, Local("Редкий особый предмет · 0,256%", "Rare special item · 0.256%"), 20, y + 40, width - 40, 22, 13, false);
        }
        if (!clubMenu)
        {
            float actionsY = product.Group == "case" ? y + 66 : y;
            Button(host, "ClubActions", Local("Действия с предметом", "Item actions"), 20, actionsY,
                Mathf.Min(192, width - 40), 36, false, () => { clubMenu = true; Render(); }, translucent: true);
            if (wallet.Equipped == product.Id && width >= 440)
                Text(host, Local("Выбран клубом", "Selected by club"), 224, actionsY, width - 244, 36, 14, false);
        }
        if (!clubMenu) return;
        float menuY = product.Group == "case" ? y + 66 : y;
        var menu = Surface(host, "ClubItemActions", 16, menuY - 5, width - 32, 46, ui.Colour("PanelBg"), ui.Colour("Line"), 12);
        if (wallet.Issued.ContainsKey(product.Id))
        {
            Button(menu, "ReturnClubItem", Local("Вернуть в клуб", "Return to club"), 4, 4, slotW, 36, false,
                () => SetItemRecipient(product, path, null), translucent: true, icon: "return");
            return;
        }
        int resale = ClubResaleQuote(product);
        Button(menu, "SellClubItem", Local("Продать ", "Sell ") + Credits(resale), 4, 4, slotW, 36, false,
            () => ClubAction(product, path, resale), translucent: true, icon: "sell");
        if (skin)
            Button(menu, "IssueClubItem", Local("Выдать игроку", "Issue to player"), 12 + slotW, 4, slotW, 36, true,
                () => { issuePicker = true; Render(); }, translucent: true, icon: "issue");
    }

    private static void ClubAction(Product product, string path, int resale)
    {
        try
        {
            if (!CanChangeInventory(path)) return;
            var wallet = ReadWallet(path);
            int owned = Quantity(wallet, product.Id);
            if (owned == 0 || wallet.Issued.ContainsKey(product.Id)) return;
            if (resale > 0)
            {
                if (resale != ClubResaleQuote(product))
                {
                    status = Local("Цена изменилась. Проверьте сумму", "Price changed. Review the amount.");
                    Render();
                    return;
                }
                if (!wallet.Drops.Remove(product.Id))
                {
                    if (owned == 1) wallet.Owned.Remove(product.Id);
                    else wallet.Owned[product.Id] = owned - 1;
                }
                if (wallet.Equipped == product.Id) wallet = wallet with { Equipped = null };
                Commit(wallet, resale, ProductName(product));
                status = Local("Продано · ", "Sold · ") + Credits(resale);
            }
            else Commit(wallet with { Equipped = wallet.Equipped == product.Id ? null : product.Id });
            clubMenu = false;
        }
        catch (Exception ex) { BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Club action: " + ex.Message); }
        Render();
    }

    private static int ClubResaleQuote(Product item)
    {
        inventoryDefinitions ??= CatalogProducts.ToDictionary(product => product.Id, StringComparer.Ordinal);
        var reference = inventoryDefinitions.GetValueOrDefault(ArtOf(item)) ?? item;
        double condition = item.Wear is decimal wear && reference.Wear is decimal anchor ? WearPriceFactor(wear, anchor) : 1;
        return Math.Max(1, (int)((long)MarketQuote(reference, MarketDay, condition) * 7 / 10));
    }

    private static CasePool[] LoadPools()
    {
        if (pools != null) return pools;
        return pools = ReadInventoryResource<CasePool[]>("case-pools.json")
            .Concat(ReadInventoryResource<CasePool[]>("extra-case-pools.json")).ToArray();
    }

    private static UnboxedItem Roll(PoolItem item)
    {
        decimal wear = decimal.Round(item.Min + (item.Max - item.Min) * RandomNumberGenerator.GetInt32(1_000_000) / 1_000_000m, 6);
        return new(item.Id, item.Name, wear, item.Tier, item.StatTrak && RandomNumberGenerator.GetInt32(10) == 0);
    }

    private static PoolItem DrawPoolItem(PoolItem[][] tiers)
    {
        int roll = RandomNumberGenerator.GetInt32(3910);
        int tier = 0;
        while (roll >= TierWeights[tier]) roll -= TierWeights[tier++];
        var candidates = tiers[tier];
        return candidates[RandomNumberGenerator.GetInt32(candidates.Length)];
    }

    private static void OpenCase(CasePool pool, string path)
    {
        try
        {
            if (!CanChangeInventory(path) || reel != null) return;
            var wallet = ReadWallet(path);
            int cases = wallet.Owned.GetValueOrDefault(pool.Id), keys = wallet.Owned.GetValueOrDefault(pool.Key);
            if (cases < 1 || keys < 1) return;
            var byTier = pool.Pool.GroupBy(item => item.Tier).OrderBy(group => group.Key).Select(group => group.ToArray()).ToArray();
            var winner = Roll(DrawPoolItem(byTier));
            // Repeat a small set of decoys to keep the first frame light.
            var decoys = new UnboxedItem[10];
            for (int i = 0; i < decoys.Length; i++) decoys[i] = Roll(DrawPoolItem(byTier));
            var strip = new UnboxedItem[32];
            for (int i = 0; i < strip.Length; i++)
                strip[i] = i == 27 ? winner : decoys[RandomNumberGenerator.GetInt32(decoys.Length)];
            string id = "drop-" + Guid.NewGuid().ToString("N");
            wallet.Owned[pool.Id] = cases - 1;
            wallet.Owned[pool.Key] = keys - 1;
            wallet.Drops.Add(id, winner);
            Commit(wallet);
            reel = new(winner, strip, id);
            reelStart = Time.unscaledTime;
            Render();
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Open case: " + ex.Message);
            status = Local("Кейс не открыт", "Case could not be opened");
            Render();
        }
    }

    private static void DrawReel()
    {
        if (reel == null) return;
        var shade = ui.New("CaseShade", panel.transform);
        ui.Inset(shade, 0, 0, 0, 0);
        var blocker = shade.AddComponent<Image>();
        blocker.color = new Color(0, 0, 0, .7f);
        float w = Mathf.Min(1260, drawnSize.x - 40);
        const float sheetHeight = 394, reelHeight = 241, reelY = 68;
        var sheet = Surface(shade, "CaseReveal", (drawnSize.x - w) / 2, (drawnSize.y - sheetHeight) / 2,
            w, sheetHeight, ui.Colour("PanelBg"), ui.Colour("Line"), 14);
        Text(sheet, Local("Открытие кейса", "Case opening"), 20, 10, w - 40, 43, 26, true);
        var viewport = Surface(sheet, "ReelViewport", 20, reelY, w - 40, reelHeight, ui.Colour("Well"), 0, 8);
        viewport.AddComponent<RectMask2D>();
        const int pitch = 185;
        var strip = ui.New("ReelStrip", viewport.transform);
        ui.Place(strip, 0, 0, reel.Strip.Length * pitch, reelHeight);
        tape = strip.GetComponent<RectTransform>();
        for (int i = 0; i < reel.Strip.Length; i++)
        {
            var item = reel.Strip[i];
            var tile = Surface(strip, "ReelTile", i * pitch, 8, pitch - 7, reelHeight - 16, ui.Colour("PanelBg"), 0, 8);
            string[] name = item.Name.Split(" | ", 2, StringSplitOptions.None);
            DrawRarityGlow(tile, TierColours[item.Tier], pitch - 7, 167, opacity: 108);
            DrawArt(tile, item.Id, 10, 10, pitch - 27, 150);
            Text(tile, name[0], 10, 161, pitch - 27, 24, 15, false);
            Text(tile, name.Length == 2 ? name[1] : item.Name, 10, 184, pitch - 27, 27, 17, true);
            Surface(tile, "Tier", 10, 215, pitch - 27, 3, TierColours[item.Tier], 0, 1);
        }
        reelDistance = 27 * pitch + (pitch - 7) / 2f - (w - 40) / 2f;
        Surface(sheet, "MarkerTop", w / 2 - 2, reelY - 9, 4, 26, ui.Accent, 0, 1);
        Surface(sheet, "MarkerBottom", w / 2 - 2, reelY + reelHeight - 16, 4, 26, ui.Accent, 0, 1);
        Button(sheet, "SkipCaseReel", Local("Показать результат", "Show result"), w - 222, 332, 202, 44, false, FinishReel, translucent: true);
    }

    private static bool AdvanceReel()
    {
        if (reel == null || tape == null) return false;
        float elapsed = Time.unscaledTime - reelStart;
        float progress = Mathf.Clamp01(elapsed / 4.1f);
        float easing = 1 - Mathf.Pow(1 - progress, 3.25f);
        tape.anchoredPosition = new Vector2(-reelDistance * easing, 0);
        if (elapsed >= 4.65f) FinishReel();
        return true;
    }

    private static void FinishReel()
    {
        if (reel == null) return;
        selectedId = reel.InstanceId;
        status = Local("Выпало: ", "Received: ") + reel.Winner.Name;
        clubFilter = 0;
        clubInspect = true;
        clubMenu = issuePicker = false;
        reel = null;
        tape = null;
        Render();
    }

    internal static bool PlayerInventoryOpen => playerPanel != null;

    internal static void OpenPlayerInventory(DataPlayer player, Transform parent, float y)
    {
        ClosePlayerInventory();
        if (player == null || parent == null) return;
        inventoryPlayer = player.Id;
        inventoryDay = MarketDay;
        inventoryTop = y;
        playerPanel = ui.New("PlayerInventory", parent);
        ui.Inset(playerPanel, 16, 16, y, 12);
        ui.Dress(playerPanel, ui.Colour("PanelBg"), ui.Colour("Line"), 16).raycastTarget = true;
        float width = playerPanel.GetComponent<RectTransform>().rect.width;
        Text(playerPanel, Local("Инвентарь игрока", "Player inventory"), 20, 14, width - 140, 38, 24, true);
        Product[] assigned;
        Product[] personal;
        try
        {
            var wallet = ReadWallet(StorePath());
            inventoryDefinitions ??= CatalogProducts.ToDictionary(product => product.Id, StringComparer.Ordinal);
            personalSkins ??= CatalogProducts.Where(product => product.Wear.HasValue)
                .OrderBy(product => product.Id, StringComparer.Ordinal).ToArray();
            uint seed = ItemHash(SlotController.CurrentSlot + "|" + player.Id);
            personal = WithLoadout(seed, inventoryDay);
            assigned = wallet.Issued.Where(entry => entry.Value == player.Id && Quantity(wallet, entry.Key) > 0)
                .Select(entry => wallet.Drops.TryGetValue(entry.Key, out var item) ? DropProduct(entry.Key, item)
                    : inventoryDefinitions.GetValueOrDefault(entry.Key)).Where(item => item != null).ToArray();
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Player inventory: " + ex.Message);
            Text(playerPanel, Local("Инвентарь не удалось загрузить", "Inventory could not be loaded"), 20, 62, width - 40, 35, 17, false);
            return;
        }
        var items = assigned.Concat(personal).ToArray();
        Text(playerPanel, Local("Стоимость инвентаря", "Inventory value") + " · $" + items.Sum(InventoryMarketValue).ToString("N0"),
            20, 48, width - 40, 27, 16, false);
        Text(playerPanel, items.Length.ToString(), width - 122, 18, 102, 32, 16, false, TextAlignmentOptions.MidlineRight);
        if (items.Length == 0)
        {
            Text(playerPanel, Local("Игроку пока не выданы скины", "No skins have been issued to this player"),
                20, 84, width - 40, 36, 17, false);
            return;
        }
        float gridW = width - 32;
        int columns = Mathf.Clamp(Mathf.FloorToInt(gridW / 195), 2, 6);
        float cardW = (gridW - 12 - (columns - 1) * 12) / columns;
        float cardH = Mathf.Clamp(cardW * .84f, 150, 210);
        int rows = (items.Length + columns - 1) / columns;
        float viewH = Mathf.Max(70, playerPanel.GetComponent<RectTransform>().rect.height - 104);
        var grid = ItemScroll(playerPanel, "PlayerItemScroll", 16, 84, gridW, viewH, rows * (cardH + 12) - 12, out _);
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var card = Surface(grid, "PlayerItem-" + item.Id, i % columns * (cardW + 12), i / columns * (cardH + 12),
                cardW, cardH, ui.Colour("Well"), QuietLine, 10);
            DrawClubTile(card, item, 1, false, cardW, cardH, issued: i < assigned.Length);
        }
    }

    internal static void SyncPlayerInventory(DataPlayer player)
    {
        if (playerPanel == null) return;
        if (player?.Id != inventoryPlayer || !playerPanel.activeInHierarchy) ClosePlayerInventory();
        else if (inventoryDay != MarketDay) OpenPlayerInventory(player, playerPanel.transform.parent, inventoryTop);
    }

    internal static void ClosePlayerInventory()
    {
        inventoryPlayer = null;
        if (playerPanel == null) return;
        playerPanel.SetActive(false);
        UnityEngine.Object.Destroy(playerPanel);
        playerPanel = null;
    }
}




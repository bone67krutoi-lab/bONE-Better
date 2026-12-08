using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using BepInEx;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private const string WindowKey = "boneinventory";
    private static EmSkinUi ui;
    private static HomeWindow window;
    private static GameObject panel;
    private static int tab;
    private static string status = "";
    private static readonly List<IntPtr> clicks = new();
    private static readonly List<IntPtr> gridClicks = new();
    private static GameObject marketResults;
    private static readonly Dictionary<string, (Texture2D Texture, Rect Bounds, long Used)> textures = new();
    private readonly record struct PendingArt(RawImage Image, string Id, float X, float Y, float Width, float Height, float MaxScale);
    private static readonly LinkedList<PendingArt> artQueue = new();
    private static long artAccess;
    private static Texture2D sidebarIcon, rarityGlow;
    private static string selectedId, pendingId, marketSelection;
    private static int marketCategory, collectionPage, marketPage, marketWear = -1, marketOrder;
    private static string marketQuery = "", minPrice = "", maxPrice = "";
    private static bool marketDirty;
    private static uint drawnAccent;
    private static Vector2 drawnSize;
    private static int drawnCredits = int.MinValue;
    private static string drawnPath;
    private static float refreshAt;

    private sealed record Product(string Id, string Name, int Price, string Group, decimal? Wear = null, string Art = null,
        int Category = 1, uint Rarity = 0);
    private static readonly Product[] Products =
    {
        new("crate-4698", "Fracture Case", 1, "case"),
        new("key-1387", "Fracture", 3, "key"),
        new("crate-4818", "Dreams & Nightmares Case", 1, "case"),
        new("key-1391", "Dreams & Nightmares", 3, "key"),
        new("skin-48e1c7c5df5e", "AK-47 | Slate", 240, "skin", 0.167831m),
        new("skin-d6cf8565026b", "AWP | Atheris", 455, "skin", 0.091204m),
        new("skin-3901933d5e47", "USP-S | Cortex", 310, "skin", 0.281941m),
        new("skin-8e45a15cf7f5", "M4A1-S | Printstream", 960, "skin", 0.188472m),
        new("skin-91a429af4a60", "AK-47 | Redline", 740, "skin", 0.224159m),
        new("skin-da5da69785da", "Glock-18 | Fade", 1480, "skin", 0.034167m),
        new("skin-06e2ad662c73", "Five-SeveN | Hyper Beast", 520, "skin", .183469m),
        new("skin-09205674e246", "AK-47 | Asiimov", 1080, "skin", .147228m),
        new("skin-318f343e125d", "SSG 08 | Dragonfire", 560, "skin", .081461m),
        new("skin-32a30647e564", "Desert Eagle | Printstream", 1000, "skin", .116839m),
        new("skin-4280698b46ee", "AUG | Momentum", 350, "skin", .270715m),
        new("skin-491a70af3255", "P250 | See Ya Later", 435, "skin", .158112m),
        new("skin-6e390882e9a0", "Glock-18 | Vogue", 290, "skin", .088151m),
        new("skin-74e670c4b279", "AK-47 | Neon Rider", 1180, "skin", .111628m),
        new("skin-7b1ef066823d", "AWP | Neo-Noir", 780, "skin", .176613m),
        new("skin-7b3af96bd1e4", "M4A1-S | Decimator", 590, "skin", .124070m),
        new("skin-a79b5b4ad623", "Desert Eagle | Mecha Industries", 365, "skin", .058027m),
        new("skin-ba052cf18c66", "AK-47 | Bloodsport", 1370, "skin", .049361m),
        new("skin-bb633c21fc25", "AWP | Asiimov", 1300, "skin", .273961m),
        new("skin-d2ff95e10b1f", "USP-S | Blueprint", 320, "skin", .242615m),
        new("skin-db4de1c248fa", "AWP | Wildfire", 980, "skin", .224987m),
        new("skin-e5f08d307bdd", "SSG 08 | Fever Dream", 240, "skin", .129430m),
        new("skin-e8144faeae9f", "M4A4 | Neo-Noir", 525, "skin", .207782m),
        new("skin-ea2876c00b6b", "FAMAS | Mecha Industries", 300, "skin", .418071m)
    };

    private sealed record Wallet(int Version, int Credits, Dictionary<string, int> Owned,
        Dictionary<string, UnboxedItem> Drops = null, string Equipped = null, HashSet<string> SoldLots = null,
        Dictionary<string, string> Issued = null);

    internal static void Attach(EmSkinUi skin, Harmony harmony)
    {
        ClearPanel();
        if (window != null) UnityEngine.Object.Destroy(window.gameObject);
        window = null;
        panel = null;
        marketResults = null;
        marketScroll = null;
        clicks.Clear();
        gridClicks.Clear();
        rightClicks.Clear();
        marketStock.Clear();
        cart.Clear();
        cartOwner = default;
        cartOpen = false;
        activeLot = null;
        lotPage = 0;
        selectedId = pendingId = marketSelection = null;
        status = "";
        marketDirty = false;
        clubInspect = clubMenu = clubMapPicker = issuePicker = false;
        issueLogos = null;
        reel = null;
        tape = null;
        stockDay = -1;
        drawnCredits = int.MinValue;
        drawnPath = null;
        ui = skin;
        HarmonyMethod Hook(string method) => new(typeof(InventoryShop), method);
        harmony.Patch(AccessTools.Method(typeof(MainWindows), "SwitchWindows", new[] { typeof(string) }), prefix: Hook(nameof(Navigate)));
        harmony.Patch(AccessTools.Method(typeof(MainWindows), "Show", new[] { typeof(Windows) }), postfix: Hook(nameof(Shown)));
        harmony.Patch(AccessTools.Method(typeof(HomeWindow), "Renew"), prefix: Hook(nameof(Renew)));
        harmony.Patch(AccessTools.Method(typeof(HomeWindow), "GetFirstTitle"), prefix: Hook(nameof(Title)));
        harmony.Patch(AccessTools.Method(typeof(HomeWindow), "GetSecondTitle"), prefix: Hook(nameof(Subtitle)));
        AttachInventoryViews(harmony);
    }

    private static string Local(string ru, string en) => TournamentBulletins.Russian ? ru : en;
    private static string Name => Local("Предметы", "Items");

    internal static void AddSidebar(EmSkinUi skin, IList items, float y)
    {
        if (ui != skin) return;
        ((IDictionary)skin.Static("Sidebar", "Fallback"))[WindowKey] = Name;
        var icons = (IDictionary)skin.Static("Sidebar", "_icons");
        icons["nav-" + WindowKey] = sidebarIcon ??= MakeMarketIcon();
        icons["nav-" + WindowKey + "-glow"] = sidebarIcon;
        items.Insert(items.Count - 1, skin.Call("Sidebar", "NewItem", WindowKey, y));
    }

    private static bool Navigate(MainWindows __instance, string __0)
    {
        if (__0 != WindowKey) return true;
        if (__instance?._windows == null || string.IsNullOrEmpty(SlotController.CurrentSlot)) return false;
        try
        {
            var parent = __instance.transform.Find("Windows");
            if (parent == null) return false;
            if (window == null || window.transform.parent != parent)
            {
                if (window != null) UnityEngine.Object.Destroy(window.gameObject);
                var root = ui.New("BoneItemsWindow", parent, false);
                ui.Inset(root, 0, 0, 0, 0);
                window = root.AddComponent<HomeWindow>();
                if (window == null)
                {
                    UnityEngine.Object.Destroy(root);
                    return false;
                }
                tab = 0;
            }
            __instance._windows[WindowKey] = window;
            return true;
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Navigation: " + ex.Message);
            return false;
        }
    }

    private static bool IsShop(Windows value) => window != null && value != null && window.Pointer == value.Pointer;
    private static bool Renew(HomeWindow __instance) => !IsShop(__instance);
    private static bool Title(HomeWindow __instance, ref string __result)
    {
        if (!IsShop(__instance)) return true;
        __result = Name;
        return false;
    }
    private static bool Subtitle(HomeWindow __instance, ref string __result)
    {
        if (!IsShop(__instance)) return true;
        __result = "";
        return false;
    }
    private static void Shown(Windows __0)
    {
        if (IsShop(__0))
        {
            status = "";
            Render();
        }
        else
        {
            pendingId = marketSelection = null;
            reel = null;
            clubMenu = cartOpen = clubMapPicker = clubInspect = issuePicker = false;
            ClearPanel();
            ClosePlayerInventory();
        }
    }

    private static string StorePath()
    {
        var slot = SlotController.CurrentSlot;
        if (string.IsNullOrWhiteSpace(slot) || slot != Path.GetFileName(slot))
            throw new InvalidOperationException("No active career");
        return Path.Combine(Paths.ConfigPath, "bONE-Inventory", slot + ".json");
    }

    private static Wallet ReadWallet(string path)
    {
        var club = GlobalValues.DataTeam ?? throw new InvalidOperationException("No active club");
        Wallet state = null;
        var keys = club.SentContractExpiryKeys;
        for (int i = 0; keys != null && i < keys.Count; i++)
        {
            string entry = keys[i];
            if (entry?.StartsWith(StateKey, StringComparison.Ordinal) != true) continue;
            state = JsonSerializer.Deserialize<Wallet>(entry[StateKey.Length..]);
            break;
        }
        if (state == null && File.Exists(path)) state = JsonSerializer.Deserialize<Wallet>(File.ReadAllText(path));
        state ??= new Wallet(2, 0, new Dictionary<string, int>(StringComparer.Ordinal));
        if (state.Version is not (1 or 2) || state.Owned == null) throw new InvalidDataException("Invalid inventory");
        return state with { Version = 2, Credits = DataFinances.Get(BudgetType.OPERATIONAL),
            Drops = state.Drops ?? new Dictionary<string, UnboxedItem>(StringComparer.Ordinal),
            SoldLots = state.SoldLots ?? new HashSet<string>(StringComparer.Ordinal),
            Issued = state.Issued ?? new Dictionary<string, string>(StringComparer.Ordinal) };
    }

    private static void Buy(Product product, int expectedBalance, string path)
    {
        try
        {
            if (!CanChangeInventory(path))
            {
                status = Local("Подождите, идёт смена дня", "Wait for the day transition to finish.");
                Render();
                return;
            }
            var wallet = ReadWallet(path);
            int owned = wallet.Owned.GetValueOrDefault(product.Id);
            int livePrice = MarketQuote(Array.Find(ContainerProducts, item => item.Id == product.Id) ?? product, MarketDay);
            if (product.Price != livePrice)
            {
                status = Local("Цена обновилась. Проверьте сумму", "Price changed. Review the total.");
                Render();
                return;
            }
            if (wallet.Credits < livePrice)
            {
                status = Local("Не хватает средств в операционном бюджете", "Insufficient operations budget");
                Render();
                return;
            }
            if (product.Wear.HasValue && owned != 0)
            {
                status = Local("Предмет уже есть в инвентаре", "Item already in inventory");
                Render();
                return;
            }
            wallet.Owned[product.Id] = checked(owned + 1);
            Commit(wallet, -livePrice, ProductName(product));
            pendingId = null;
            status = Local("Куплено: ", "Purchased: ") + ProductName(product);
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Purchase: " + ex.Message);
            status = Local("Покупка не проведена", "Purchase could not be completed");
        }
        Render();
    }
    private static void ClearPanel()
    {
        ClearMarketPriceChart();
        CareerClicks.Forget(clicks);
        ui?.Forget(clicks);
        clicks.Clear();
        rightClicks.Clear();
        ClearMarketResults();
        if (panel == null) return;
        panel.SetActive(false);
        UnityEngine.Object.Destroy(panel);
        panel = null;
        clubMapSource = null;
        clubBackground = null;
        issueLogos = null;
    }

    private static void ClearMarketResults()
    {
        CareerClicks.Forget(gridClicks);
        ui?.Forget(gridClicks);
        gridClicks.Clear();
        if (marketResults == null) return;
        marketResults.SetActive(false);
        UnityEngine.Object.Destroy(marketResults);
        marketResults = null;
    }

    private static string ProductName(Product product) =>
        product.Group == "key" ? Local("Ключ · ", "Key · ") + product.Name : product.Name;

    internal static void Tick()
    {
        PumpArtwork();
        if (window == null || panel == null || !panel.activeInHierarchy) return;
        PumpClubBackdrop();
        if (issueLogos != null) ui.CallOn(issueLogos, "Tick", true);
        if (AdvanceReel()) return;
        if (Time.unscaledTime < refreshAt) return;
        refreshAt = Time.unscaledTime + .15f;
        if (marketDirty || drawnAccent != ui.Accent || drawnSize != panel.GetComponent<RectTransform>().rect.size
            || (stockDay != MarketDay && !CalendarController.IsDayBeingComputed)
            || drawnCredits != DataFinances.Get(BudgetType.OPERATIONAL)
            || !string.Equals(drawnPath, StorePath(), StringComparison.Ordinal)) Render();
    }

    private static void Render()
    {
        if (window == null) return;
        marketDirty = false;
        ClearPanel();
        panel = ui.New("InventoryStore", window.transform);
        marketScroll = null;
        ui.Inset(panel, 12, 12, 10, 12);
        ui.Dress(panel, ui.Colour("PanelBg"), ui.Colour("Line"), 14);
        drawnAccent = ui.Accent;
        drawnSize = panel.GetComponent<RectTransform>().rect.size;
        float content = drawnSize.x - 48;
        if (content < 440) return;

        string path;
        Wallet wallet;
        try { path = StorePath(); wallet = ReadWallet(path); UpdateMarketDate(); SyncCart(path, wallet); drawnPath = path; drawnCredits = wallet.Credits; }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Load: " + ex.Message);
            Text(panel, Local("Инвентарь не удалось загрузить", "Inventory could not be loaded"), 24, 24, content, 36, 16, false);
            return;
        }

        string[] labels = { Local("Кейсы", "Cases"), Local("Торговая площадка", "Marketplace"), Local("Инвентарь клуба", "Club inventory") };
        float tabWidth = Mathf.Min(176, (content - 154) / 3);
        var tabs = Surface(panel, "ItemTabs", 24, 21, tabWidth * 3 + 8, 40, ui.Colour("Well"), 0, 9);
        var budget = Surface(panel, "OperationsBalance", content - 100, 14, 124, 54, ui.Colour("Well"), 0, 9);
        Text(budget, Local("Операции", "Operations"), 12, 4, 100, 18, 12, false, TextAlignmentOptions.MidlineRight);
        Text(budget, Credits(wallet.Credits), 12, 21, 100, 26, 19, true, TextAlignmentOptions.MidlineRight);
        for (int i = 0; i < labels.Length; i++)
        {
            int target = i;
            float x = 4 + i * tabWidth;
            Tab(tabs, "ItemTab" + i, labels[i], x, 4, tabWidth, 32, i == tab, () =>
            {
                tab = target;
                clubMenu = cartOpen = clubMapPicker = clubInspect = issuePicker = false;
                reel = null;
                clubFilter = 0;
                marketSelection = null;
                collectionPage = 0;
                selectedId = pendingId = null;
                status = "";
                Render();
            });
        }

        if (tab == 1)
        {
            Button(panel, "MarketCart", Local("Корзина", "Cart") + (cart.Count == 0 ? "" : " · " + cart.Count),
                content - 260, 21, 148, 40, cartOpen, () =>
                {
                    if (!cartOpen && marketScroll != null) marketScrollPosition = marketScroll.verticalNormalizedPosition;
                    cartOpen = !cartOpen;
                    status = "";
                    Render();
                });
            if (cartOpen) { RenderMarketCart(wallet, path, content); return; }
            var inspected = marketSelection == null ? null : CatalogProducts.FirstOrDefault(item => item.Id == marketSelection);
            if (inspected != null) RenderMarketLots(inspected, wallet, path, content);
            else RenderMarket(content, wallet);
            return;
        }

        if (tab == 2)
        {
            DrawClubInventory(wallet, path, content);
            return;
        }

        DrawCaseStore(wallet, path, content);
    }

    private static void RenderMarket(float content, Wallet wallet)
    {
        const float left = 24, top = 84;
        const float filtersW = 220;
        float gridX = left + filtersW + 16;
        float gridW = content - filtersW - 16;
        string[] categories = { Local("Все", "All"), Local("Винтовки", "Rifles"), Local("Снайперские", "Snipers"),
            Local("Пистолеты", "Pistols"), Local("Ножи", "Knives"), Local("Перчатки", "Gloves"), Local("Прочее", "Other") };
        float chipW = (gridW - 8) / categories.Length;
        var group = Surface(panel, "MarketCategories", gridX, top, gridW, 40, ui.Colour("Well"), 0, 9);
        for (int i = 0; i < categories.Length; i++)
        {
            int filter = i;
            Tab(group, "MarketFilter" + i, categories[i], 4 + chipW * i, 4, chipW, 32, i == marketCategory, () =>
            {
                marketCategory = filter;
                RefreshMarket();
            });
        }

        var filters = Surface(panel, "MarketFilters", left, top, filtersW, 388, ui.Colour("PanelBg"), ui.Colour("Line"), 12);
        Text(filters, Local("Фильтры", "Filters"), 16, 8, 188, 30, 18, true);
        Surface(filters, "FiltersRule", 16, 44, 188, 1, QuietLine, 0, 0);
        Text(filters, Local("Цена, $", "Price, $"), 16, 54, 188, 24, 14, true);
        MarketInput(filters, "MinPrice", minPrice, Local("От", "Min"), 16, 84, 90, 34, v => minPrice = v, numeric: true);
        MarketInput(filters, "MaxPrice", maxPrice, Local("До", "Max"), 114, 84, 90, 34, v => maxPrice = v, numeric: true);
        Text(filters, Local("Износ", "Wear"), 16, 130, 188, 26, 14, true);
        for (int i = -1; i < WearCodes.Length; i++)
        {
            int grade = i;
            Choice(filters, "Wear" + (i + 1), i < 0 ? Local("Любой", "Any") : WearName(i), 12, 160 + (i + 1) * 28,
                196, 26, marketWear == i, () => { marketWear = grade; RefreshMarket(); });
        }
        Button(filters, "ClearMarketFilters", Local("Сбросить фильтры", "Clear filters"), 16, 340, 188, 32, false, () =>
        {
            marketCategory = marketOrder = 0;
            marketWear = -1;
            marketQuery = minPrice = maxPrice = "";
            RefreshMarket();
        });

        float orderW = gridW >= 420 ? 145 : 104;
        MarketInput(panel, "MarketSearch", marketQuery, Local("Оружие или скин", "Weapon or finish"),
            gridX, 132, gridW - orderW - 8, 36, value => marketQuery = value);
        string order = marketOrder == 0 ? Local("Цена ↑", "Price ↑")
            : marketOrder == 1 ? Local("Цена ↓", "Price ↓") : "Float ↑";
        Button(panel, "MarketOrder", order, gridX + gridW - orderW, 132, orderW, 36, false, () =>
        {
            marketOrder = (marketOrder + 1) % 3;
            RefreshMarket();
        });

        int min = int.TryParse(minPrice, out int a) ? a : 0;
        int max = int.TryParse(maxPrice, out int b) ? b : int.MaxValue;
        string query = marketQuery.Trim();
        var offers = new List<Product>(CatalogProducts.Length);
        foreach (var item in CatalogProducts)
        {
            if (!item.Wear.HasValue || (marketCategory != 0 && marketCategory != item.Category)
                || (query.Length > 0 && !item.Name.Contains(query, StringComparison.OrdinalIgnoreCase))) continue;
            var stock = StockFor(item);
            MarketLot lot = null;
            for (int i = 0; i < stock.Length; i++)
            {
                var candidate = stock[i];
                if (!wallet.SoldLots.Contains(candidate.Id) && candidate.Price >= min && candidate.Price <= max
                    && (marketWear < 0 || WearGrade(candidate.Wear) == marketWear))
                {
                    lot = candidate;
                    break;
                }
            }
            if (lot != null) offers.Add(item with { Price = lot.Price, Wear = lot.Wear });
        }
        offers.Sort((x, y) =>
        {
            int comparison = marketOrder switch
            {
                1 => y.Price.CompareTo(x.Price),
                2 => x.Wear.Value.CompareTo(y.Wear.Value),
                _ => x.Price.CompareTo(y.Price)
            };
            if (comparison != 0) return comparison;
            comparison = StringComparer.OrdinalIgnoreCase.Compare(x.Name, y.Name);
            return comparison != 0 ? comparison : StringComparer.Ordinal.Compare(x.Id, y.Id);
        });
        Text(panel, Local("Предложения", "Offers"), gridX, 174, gridW - 92, 28, 20, true);
        Text(panel, offers.Count.ToString("N0"), gridX + gridW - 88, 174, 88, 28, 18, true, TextAlignmentOptions.MidlineRight);
        if (offers.Count == 0)
        {
            Text(panel, min > max ? Local("Минимальная цена выше максимальной", "Minimum price exceeds maximum")
                : Local("По этим фильтрам ничего не найдено", "No matches for these filters"), gridX, 222, gridW, 28, 16, true);
            return;
        }

        DrawMarketResults(offers, wallet, gridX, gridW);
    }

    private static void DrawMarketResults(List<Product> offers, Wallet wallet, float gridX, float gridW)
    {
        ClearMarketResults();
        marketResults = ui.New("MarketResults", panel.transform);
        ui.Inset(marketResults, 0, 0, 0, 0);
        int firstClick = clicks.Count;
        const float gap = 12, cardsTop = 208;
        int columns = Mathf.Clamp(Mathf.FloorToInt((gridW + gap) / 184), 1, Screen.width < 1440 ? 5 : 6);
        float cardW = (gridW - gap * (columns - 1)) / columns;
        float cardH = Mathf.Clamp(cardW * .97f, 152, 192);
        int rowCount = Mathf.Clamp(Mathf.FloorToInt((drawnSize.y - cardsTop - 56) / (cardH + gap)), 1, 6);
        int perPage = columns * rowCount;
        int pageCount = (offers.Count + perPage - 1) / perPage;
        marketPage = Mathf.Clamp(marketPage, 0, pageCount - 1);
        int first = marketPage * perPage;
        for (int i = 0; i < Math.Min(perPage, offers.Count - first); i++)
        {
            var item = offers[first + i];
            var card = ActionSurface(marketResults, "Market-" + item.Id, gridX + i % columns * (cardW + gap), cardsTop + i / columns * (cardH + gap),
                cardW, cardH, ui.Colour("Well"), 0u, 10, () => InspectProduct(item));
            DrawSkinCard(card, item, cardW, cardH, Local("от ", "from ") + Credits(item.Price));
        }

        if (pageCount > 1)
        {
            float y = drawnSize.y - 44;
            float x = gridX + gridW - 190;
            Surface(marketResults, "PageRule", gridX, y - 6, gridW, 1, QuietLine, 0, 0);
            MarketInput(marketResults, "MarketPageNumber", (marketPage + 1).ToString(), "", x + 40, y, 54, 30,
                value => { if (int.TryParse(value, out int page)) marketPage = Math.Clamp(page, 1, pageCount) - 1; }, numeric: true, resetPage: false);
            Text(marketResults, "/ " + pageCount, x + 102, y, 48, 30, 15, false);
            if (marketPage > 0) Button(marketResults, "MarketPageBack", "‹", x, y, 32, 30, false, () => { marketPage--; DrawMarketResults(offers, wallet, gridX, gridW); });
            if (marketPage + 1 < pageCount) Button(marketResults, "MarketPageNext", "›", x + 158, y, 32, 30, false, () => { marketPage++; DrawMarketResults(offers, wallet, gridX, gridW); });
        }
        int newCount = clicks.Count - firstClick;
        gridClicks.AddRange(clicks.GetRange(firstClick, newCount));
        clicks.RemoveRange(firstClick, newCount);
    }

    private static int WearGrade(decimal wear) => wear < .07m ? 0 : wear < .15m ? 1 : wear < .38m ? 2 : wear < .45m ? 3 : 4;

    private static void RefreshMarket()
    {
        marketPage = 0;
        marketSelection = pendingId = null;
        status = "";
        Render();
    }

    private static void MarketInput(GameObject parent, string id, string value, string placeholder, float x, float y,
        float width, float height, Action<string> changed, bool numeric = false, bool resetPage = true, bool refresh = true)
    {
        var inputObject = Surface(parent, id, x, y, width, height, ui.Colour("Well"), ui.Colour("Line"), 8);
        var image = inputObject.GetComponent<Image>();
        image.raycastTarget = true;
        var viewport = ui.New("Viewport", inputObject.transform);
        ui.Inset(viewport, 10, 10, 0, 0);
        var text = ui.Text(viewport, "Value", "", 14, false, uint.MaxValue);
        var hint = ui.Text(viewport, "Hint", placeholder, 13, false, ui.Colour("SoftText"));
        ui.Inset(text.gameObject, 0, 0, 0, 0);
        ui.Inset(hint.gameObject, 0, 0, 0, 0);
        text.raycastTarget = hint.raycastTarget = false;
        text.enableWordWrapping = false;
        hint.enableWordWrapping = false;
        var field = inputObject.AddComponent<TMP_InputField>();
        field.targetGraphic = image;
        field.textViewport = viewport.GetComponent<RectTransform>();
        field.textComponent = text;
        field.placeholder = hint;
        field.fontAsset = text.font;
        field.characterLimit = numeric ? 7 : 64;
        if (numeric) field.contentType = TMP_InputField.ContentType.IntegerNumber;
        field.text = value;
        field.onEndEdit.AddListener(Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction<string>>(
            (Action<string>)(next =>
            {
                if (refresh && value == next) return;
                changed(next);
                if (!refresh) return;
                if (resetPage) marketPage = 0;
                marketSelection = pendingId = null;
                marketDirty = true;
            })));
    }

    private static void InspectRow(GameObject parent, string label, string value, float y, float width)
    {
        Text(parent, label, 16, y, width * .36f, 32, 16, false);
        Text(parent, value, 16 + width * .36f, y, width * .64f, 32, 16, true, TextAlignmentOptions.MidlineRight);
        Surface(parent, "DetailRule", 16, y + 34, width, 1, QuietLine, 0, 0);
    }

    private static string CategoryName(int category) => category switch
    {
        1 => Local("Винтовка", "Rifle"), 2 => Local("Снайперская винтовка", "Sniper rifle"),
        3 => Local("Пистолет", "Pistol"), 4 => Local("Нож", "Knife"), 5 => Local("Перчатки", "Gloves"),
        _ => Local("Оружие", "Weapon")
    };

    private static string WearName(int grade) => grade switch
    {
        0 => Local("Прямо с завода", "Factory New"), 1 => Local("Немного поношенное", "Minimal Wear"),
        2 => Local("После полевых испытаний", "Field-Tested"), 3 => Local("Поношенное", "Well-Worn"),
        _ => Local("Закалённое в боях", "Battle-Scarred")
    };

    private static string RarityName(uint rarity) => rarity switch
    {
        0xb0c3d9ff => Local("Ширпотреб", "Consumer Grade"),
        0x5e98d9ff => Local("Промышленное качество", "Industrial Grade"),
        0x4b69ffff => Local("Армейское качество", "Mil-Spec"),
        0x8847ffff => Local("Запрещённое", "Restricted"),
        0xd32ce6ff => Local("Засекреченное", "Classified"),
        0xeb4b4bff => Local("Тайное", "Covert"),
        0xe4ae39ff => Local("Контрабанда", "Contraband"),
        _ => "—"
    };
    private static uint QuietLine => Blend(ui.Colour("PanelBg"), ui.Colour("Line"), .28f);
    private static uint SelectionFill => Blend(ui.Colour("PanelBg"), ui.Accent, .12f);
    private static uint SelectionLine => Blend(ui.Colour("Line"), ui.Accent, .54f);
    private static uint Blend(uint bottom, uint top, float amount)
    {
        uint Channel(int shift) => (uint)Mathf.RoundToInt(Mathf.Lerp((bottom >> shift) & 255, (top >> shift) & 255, amount));
        return Channel(24) << 24 | Channel(16) << 16 | Channel(8) << 8 | 255u;
    }

    private static readonly string[] WearCodes = { "FN", "MW", "FT", "WW", "BS" };
    private static readonly float[] WearLimits = { 0, .07f, .15f, .38f, .45f, 1 };
    private static readonly uint[] WearColours = { 0x68D8EBFF, 0x9CD655FF, 0xE2C459FF, 0xED9159FF, 0xE9636DFF };

    private static void DrawWear(GameObject parent, decimal wear, float x, float y, float width)
    {
        int grade = WearGrade(wear);
        Text(parent, Local("Износ", "Wear") + " · " + WearCodes[grade], x, y, width * .50f, 24, 14, false);
        Text(parent, wear.ToString("0.000000", CultureInfo.InvariantCulture), x + width * .50f, y, width * .50f, 24, 16, true, TextAlignmentOptions.MidlineRight);
        DrawWearScale(parent, wear, x, y + 32, width);
    }

    private static void DrawWearScale(GameObject parent, decimal wear, float x, float y, float width)
    {
        for (int i = 0; i < WearColours.Length; i++)
        {
            float start = WearLimits[i] * width;
            float end = WearLimits[i + 1] * width;
            Surface(parent, "WearRange" + i, x + start, y + 5, Mathf.Max(1, end - start - 1), 5, WearColours[i], 0, 1);
        }
        float marker = x + Mathf.Clamp(width * (float)wear, 2, width - 2);
        Surface(parent, "WearMarkerEdge", marker - 2, y, 4, 15, ui.Colour("Well"), 0, 1);
        Surface(parent, "WearMarker", marker - 1, y + 1, 2, 13, uint.MaxValue, 0, 0);
    }

    private static void DrawSkinCard(GameObject card, Product item, float width, float height, string price = null)
    {
        string[] name = item.Name.Split(" | ", 2, StringSplitOptions.None);
        decimal wear = item.Wear.Value;
        if (price != null) DrawRarityGlow(card, item.Rarity, width, height - 60);
        if (item.Rarity != 0) Surface(card, "Rarity", 0, 12, 3, height - 24, item.Rarity, 0, 1);
        DrawArt(card, ArtOf(item), 16, 29, width - 32, height - 107);
        string condition = WearCodes[WearGrade(wear)];
        if (price != null) condition += "  " + wear.ToString("0.0000", CultureInfo.InvariantCulture);
        Text(card, condition, 12, 5, width - 24, 22, 15, false);
        Text(card, name.Length == 2 ? name[0] : Local("Предмет", "Item"), 12, height - 70, width - 24, 19, 15, false);
        Text(card, name.Length == 2 ? name[1] : item.Name, 12, height - 51, width - 24, 24, 18, true);
        Text(card, price ?? wear.ToString("0.000000", CultureInfo.InvariantCulture), 12, height - 26, width - 24, 22,
            price == null ? 14 : 16, price != null);
    }

    private static void DrawRarityGlow(GameObject parent, uint rarity, float width, float height, byte opacity = 57)
    {
        if (rarity == 0) return;
        if (rarityGlow == null)
        {
            const int size = 48;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1;
                float dy = (y + .5f) / size * 2 - 1;
                float fade = Mathf.Clamp01(1 - dx * dx - dy * dy);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * fade * fade));
            }
            rarityGlow = new Texture2D(size, size, TextureFormat.RGBA32, false);
            rarityGlow.SetPixels32(pixels);
            rarityGlow.wrapMode = TextureWrapMode.Clamp;
            rarityGlow.Apply(false, true);
        }
        var image = ui.New("RarityGlow", parent.transform).AddComponent<RawImage>();
        image.texture = rarityGlow;
        image.color = new Color32((byte)(rarity >> 24), (byte)(rarity >> 16), (byte)(rarity >> 8), opacity);
        image.raycastTarget = false;
        ui.Place(image.gameObject, 4, 4, width - 8, height - 8);
    }
    private static string Credits(int amount) => "$" + amount.ToString("N0");

    private static GameObject Surface(GameObject parent, string name, float x, float y, float w, float h, uint fill, uint line, float radius)
    {
        var go = ui.New(name, parent.transform);
        ui.Place(go, x, y, w, h);
        ui.Dress(go, fill, line, radius).raycastTarget = false;
        return go;
    }

    private static void DrawArt(GameObject card, string id, float x, float y, float width, float height, float maxScale = float.MaxValue)
    {
        var image = ui.New("Art", card.transform).AddComponent<RawImage>();
        image.raycastTarget = false;
        image.enabled = false;
        var request = new PendingArt(image, id, x, y, width, height, maxScale);
        if (textures.TryGetValue(id, out var data)) ApplyArtwork(request, data);
        else if (id.EndsWith("-large", StringComparison.Ordinal)) artQueue.AddFirst(request);
        else artQueue.AddLast(request);
    }

    private static void PumpArtwork()
    {
        int decoded = 0;
        while (artQueue.First is { } node && decoded < 3)
        {
            var request = node.Value;
            artQueue.RemoveFirst();
            if (request.Image == null || !request.Image.gameObject.activeInHierarchy) continue;
            if (!textures.TryGetValue(request.Id, out var data))
            {
                decoded++;
                data = DecodeArtwork(request.Id);
            }
            if (data.Texture != null) ApplyArtwork(request, data);
        }
    }

    private static (Texture2D Texture, Rect Bounds, long Used) DecodeArtwork(string id)
    {
        using var stream = OpenItemArtwork(id)
            ?? (id.EndsWith("-large", StringComparison.Ordinal) ? OpenItemArtwork(id[..^6]) : null);
        if (stream == null) return default;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        var tex = new Texture2D(2, 2);
        if (!ImageConversion.LoadImage(tex, bytes.ToArray(), false))
        {
            UnityEngine.Object.Destroy(tex);
            return default;
        }
        var pixels = tex.GetPixels32().ToArray();
        int width = tex.width, height = tex.height;
        int left = width, right = 0, bottom = height, top = 0;
        for (int sy = 0; sy < height; sy++)
        for (int sx = 0; sx < width; sx++)
        {
            if (pixels[sy * width + sx].a < 18) continue;
            left = Math.Min(left, sx);
            right = Math.Max(right, sx);
            bottom = Math.Min(bottom, sy);
            top = Math.Max(top, sy);
        }
        var bounds = right > left && top > bottom
            ? new Rect((float)left / width, (float)bottom / height, (float)(right - left + 1) / width, (float)(top - bottom + 1) / height)
            : new Rect(0, 0, 1, 1);
        tex.Apply(false, true);
        if (textures.Count >= 128)
        {
            var oldest = textures.MinBy(entry => entry.Value.Used);
            UnityEngine.Object.Destroy(oldest.Value.Texture);
            textures.Remove(oldest.Key);
        }
        return (tex, bounds, 0);
    }

    private static void ApplyArtwork(PendingArt request, (Texture2D Texture, Rect Bounds, long Used) artData)
    {
        textures[request.Id] = (artData.Texture, artData.Bounds, ++artAccess);
        var image = request.Image;
        image.texture = artData.Texture;
        image.uvRect = artData.Bounds;
        float sourceW = artData.Texture.width * artData.Bounds.width;
        float sourceH = artData.Texture.height * artData.Bounds.height;
        float scale = Math.Min(request.MaxScale, Math.Min(request.Width / sourceW, request.Height / sourceH));
        float w = sourceW * scale, h = sourceH * scale;
        ui.Place(image.gameObject, request.X + (request.Width - w) / 2, request.Y + (request.Height - h) / 2, w, h);
        image.enabled = true;
    }

    private static Texture2D MakeMarketIcon()
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        // A single-color silhouette, supersampled for the small sidebar slot.
        var outline = new Vector2[] { new(3,24), new(12,28), new(22,28), new(25,30), new(34,30),
            new(35,32), new(37,32), new(37,28), new(45,28), new(45,25), new(34,25),
            new(31,23), new(31,18), new(28,12), new(24,14), new(27,20), new(26,23),
            new(22,23), new(21,17), new(17,17), new(18,23), new(12,23), new(3,19) };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int coverage = 0;
            for (int sy = 0; sy < 4; sy++)
            for (int sx = 0; sx < 4; sx++)
            {
                float px = x + (sx + .5f) / 4, py = y + (sy + .5f) / 4;
                bool inside = false;
                for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                {
                    var a = outline[i]; var b = outline[j];
                    if ((a.y > py) != (b.y > py) && px < (b.x - a.x) * (py - a.y) / (b.y - a.y) + a.x) inside = !inside;
                }
                if (inside) coverage++;
            }
            texture.SetPixel(x, y, new Color(1, 1, 1, coverage / 16f));
        }
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.Apply(false, true);
        return texture;
    }
    private static string InventoryLabel(string value) => (value ?? "").Replace(" · ", " / ").Replace("★", "").TrimStart();

    private static void Text(GameObject root, string value, float x, float y, float w, float h, float size, bool bold,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, uint? color = null)
    {
        var text = ui.Text(root, "Text", InventoryLabel(value), size, bold,
            color ?? (bold ? uint.MaxValue : ui.Colour("SoftText")), alignment);
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        ui.Place(text, x, y, w, h);
    }

    private static void Button(GameObject root, string id, string value, float x, float y, float w, float h, bool selected,
        Action action, bool translucent = true, string icon = null)
    {
        uint rest = root == panel ? ui.Colour("Well") : ui.Colour("PanelBg");
        uint fill = selected ? ui.Accent : rest;
        if (translucent) fill = (fill & 0xFFFFFF00u) | (selected ? 0xD8u : 0x96u);
        var go = ActionSurface(root, id, x, y, w, h, fill, selected ? 0u : QuietLine, 8, action);
        uint ink = selected ? (uint)ui.Static("ButtonSkin", "OnAccent") : uint.MaxValue;
        if (icon != null) DrawItemIcon(go, icon, h, ink);
        var label = ui.Text(go, "Label", InventoryLabel(value), 14, selected, ink, TextAlignmentOptions.Center);
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        float inset = icon == null ? 6 : 29;
        ui.Place(label, inset, 0, w - inset - 6, h);
    }

    private static void Choice(GameObject root, string id, string value, float x, float y, float w, float h, bool selected, Action action)
    {
        var go = ActionSurface(root, id, x, y, w, h, selected ? SelectionFill : ui.Colour("Well"), selected ? SelectionLine : 0u, 6, action);
        if (selected) Surface(go, "Selection", 0, 6, 2, h - 12, ui.Accent, 0, 1);
        Text(go, value, 10, 0, w - 20, h, 14, selected);
    }

    private static void Tab(GameObject root, string id, string value, float x, float y, float w, float h, bool active, Action action)
    {
        var go = ActionSurface(root, id, x, y, w, h, active ? SelectionFill : ui.Colour("Well"), 0u, 6, action);
        var label = ui.Text(go, "Label", value, 15, active, active ? uint.MaxValue : ui.Colour("SoftText"), TextAlignmentOptions.Center);
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        ui.Place(label, 4, 0, w - 8, h);
    }

    private static GameObject ActionSurface(GameObject root, string id, float x, float y, float w, float h,
        uint fill, uint line, float radius, Action action)
    {
        var go = Surface(root, id, x, y, w, h, fill, line, radius);
        var image = go.GetComponent<Image>();
        image.raycastTarget = true;
        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        ui.Call("UiClicks", "OnClick", button, action);
        CareerClicks.Bind(button, action);
        clicks.Add(button.Pointer);
        return go;
    }
}







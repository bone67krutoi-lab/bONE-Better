using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private sealed record MarketLot(string Id, Product Item, decimal Wear, int Price);
    private static readonly Dictionary<string, MarketLot[]> marketStock = new(StringComparer.Ordinal);
    private static Dictionary<string, decimal[]> floatRanges;
    private static readonly Dictionary<string, MarketLot> cart = new(StringComparer.Ordinal);
    private static (string Path, string Club) cartOwner;
    private static bool cartOpen;
    private static string activeLot;
    private static int lotPage;
    private static string lotPriceMin = "", lotPriceMax = "", lotFloatMin = "", lotFloatMax = "";
    private static bool invalidLotRange;
    private static ScrollRect marketScroll;
    private static float marketScrollPosition = 1;

    private static void ResetLotView()
    {
        activeLot = null;
        lotPage = 0;
        lotPriceMin = lotPriceMax = lotFloatMin = lotFloatMax = "";
        invalidLotRange = false;
        marketScrollPosition = 1;
    }

    private static void InspectProduct(Product product)
    {
        marketSelection = product.Id;
        pendingId = null;
        status = "";
        ResetLotView();
        activeLot = Array.Find(StockFor(product), lot => lot.Price == product.Price && lot.Wear == product.Wear)?.Id;
        Render();
    }

    private static MarketLot[] StockFor(Product item)
    {
        if (marketStock.TryGetValue(item.Id, out var stock)) return stock;
        if (floatRanges == null)
        {
            using var stream = typeof(InventoryShop).Assembly.GetManifestResourceStream("inventory.shop.market-float-ranges.json");
            floatRanges = JsonSerializer.Deserialize<Dictionary<string, decimal[]>>(stream);
        }
        floatRanges.TryGetValue(item.Id, out var range);
        decimal anchor = item.Wear.Value;
        decimal low = range?[0] ?? anchor;
        decimal high = range?[1] ?? anchor;
        anchor = Math.Clamp(anchor, low, high);
        int supply = range == null ? 0 : (int)range[2];
        uint hash = ItemHash(item.Id);
        int cycle = (stockDay + (int)(hash % 7)) / 7;
        var rng = new System.Random(unchecked((int)(hash + (uint)cycle * 747796405u)));
        int count = supply > 0
            ? Math.Clamp(16 + (int)(Math.Log10(1d + supply) * 13) + rng.Next(-4, 5), 14, 86)
            : item.Price >= 1000 ? rng.Next(12, 21) : rng.Next(18, 34);
        stock = new MarketLot[count];
        for (int i = 0; i < count; i++)
        {
            decimal sample = low + (high - low) * (decimal)rng.NextDouble();
            if (i % 3 != 0) sample = sample * .45m + anchor * .55m;
            decimal wear = i == 0 ? anchor : Math.Clamp(decimal.Round(sample, 6), low, high);
            double factor = WearPriceFactor(wear, anchor);
            double premium = i == 0 ? 1 : .86 + rng.NextDouble() * .43;
            if (wear < .01m && anchor >= .01m) premium *= 1.18;
            int price = MarketQuote(item.Price, hash, stockDay, factor * premium);
            stock[i] = new MarketLot($"{item.Id}:{cycle}:{i}", item, wear, price);
        }
        Array.Sort(stock, (a, b) => a.Price != b.Price ? a.Price.CompareTo(b.Price) : a.Wear.CompareTo(b.Wear));
        return marketStock[item.Id] = stock;
    }

    private static void SyncCart(string path, Wallet wallet)
    {
        var owner = (path, GlobalValues.DataTeam?.Id);
        if (cartOwner != owner)
        {
            cartOwner = owner;
            cart.Clear();
            cartOpen = false;
            ResetLotView();
        }
        foreach (var previous in cart.Values.ToArray())
        {
            var current = wallet.SoldLots.Contains(previous.Id) ? null : Array.Find(StockFor(previous.Item), lot => lot.Id == previous.Id);
            if (current == null) cart.Remove(previous.Id);
            else cart[previous.Id] = current;
        }
    }

    private static void ToggleCartLot(MarketLot lot)
    {
        if (!cart.Remove(lot.Id)) cart.Add(lot.Id, lot);
        status = "";
        RememberMarketScroll();
        Render();
    }

    private static void PurchaseLots(MarketLot[] lots, string path)
    {
        try
        {
            if (!CanChangeInventory(path))
            {
                status = Local("Подождите, идёт смена дня", "Wait for the day transition to finish.");
                RememberMarketScroll();
                Render();
                return;
            }
            if (stockDay != MarketDay)
            {
                status = Local("Цены обновились. Проверьте сумму", "Prices changed. Review the total.");
                Render();
                return;
            }
            var wallet = ReadWallet(path);
            long total = lots.Sum(lot => (long)lot.Price);
            if (lots.Length == 0 || total > wallet.Credits)
                status = Local("Не хватает средств в операционном бюджете", "Insufficient operations budget");
            else if (lots.Any(lot => wallet.SoldLots.Contains(lot.Id)))
                status = Local("Часть лотов уже продана", "Some lots have already sold");
            else
            {
                foreach (var lot in lots)
                {
                    if (!wallet.SoldLots.Add(lot.Id)) throw new InvalidOperationException("Duplicate market lot");
                    wallet.Drops.Add("market-" + lot.Id, new UnboxedItem(lot.Item.Id, lot.Item.Name, lot.Wear, 0, false, lot.Price));
                }
                Commit(wallet, -(int)total, lots.Length == 1 ? lots[0].Item.Name : Local("Покупка скинов", "Skin purchase"));
                foreach (var lot in lots) cart.Remove(lot.Id);
                status = Local("Куплено · ", "Purchased · ") + Credits((int)total);
            }
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Market purchase: " + ex.Message);
            status = Local("Покупку не удалось провести", "Purchase could not be completed");
        }
        RememberMarketScroll();
        Render();
    }

    private static void RememberMarketScroll()
    {
        if (!cartOpen && marketScroll != null) marketScrollPosition = marketScroll.verticalNormalizedPosition;
    }

    private static GameObject MarketScroll(float top, float width, float height, float position, float bottom = 20)
    {
        return ItemScroll(panel, "MarketScroll", 24, top, width, Mathf.Max(60, drawnSize.y - top - bottom),
            height, out marketScroll, position);
    }

    private static GameObject ItemScroll(GameObject parent, string name, float x, float y, float width, float viewHeight,
        float height, out ScrollRect scroll, float position = 1)
    {
        var root = ui.New(name, parent.transform);
        ui.Place(root, x, y, width, viewHeight);
        var viewport = ui.New("Viewport", root.transform);
        ui.Inset(viewport, 0, 0, 0, 0);
        viewport.AddComponent<RectMask2D>();
        var background = viewport.AddComponent<Image>();
        background.color = Color.clear;
        background.raycastTarget = true;
        var body = ui.New("MarketContent", viewport.transform);
        ui.Place(body, 0, 0, width - 12, height);
        scroll = root.AddComponent<ScrollRect>();
        scroll.viewport = viewport.GetComponent<RectTransform>();
        scroll.content = body.GetComponent<RectTransform>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 34;
        var rail = Surface(root, "ScrollRail", 0, 0, 5, 1, QuietLine, 0, 2);
        var railRect = rail.GetComponent<RectTransform>();
        railRect.anchorMin = new Vector2(1, 0);
        railRect.anchorMax = Vector2.one;
        railRect.offsetMin = new Vector2(-5, 0);
        railRect.offsetMax = Vector2.zero;
        var handle = ui.New("Handle", rail.transform);
        ui.Inset(handle, 0, 0, 0, 0);
        var grip = ui.Dress(handle, ui.Colour("Line"), 0, 2);
        grip.raycastTarget = true;
        var bar = rail.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle.GetComponent<RectTransform>();
        bar.targetGraphic = grip;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        scroll.verticalNormalizedPosition = position;
        return body;
    }

    private static (bool Valid, decimal Value) ParseLotBound(string text, decimal fallback, decimal ceiling)
    {
        if (string.IsNullOrWhiteSpace(text)) return (true, fallback);
        bool valid = decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out decimal value) && value >= 0 && value <= ceiling;
        return (valid, value);
    }

    private static MarketLot[] FilterLots(MarketLot[] stock)
    {
        var a = ParseLotBound(lotPriceMin, 0, int.MaxValue);
        var b = ParseLotBound(lotPriceMax, int.MaxValue, int.MaxValue);
        var c = ParseLotBound(lotFloatMin, 0, 1);
        var d = ParseLotBound(lotFloatMax, 1, 1);
        invalidLotRange = !a.Valid || !b.Valid || !c.Valid || !d.Valid || a.Value > b.Value || c.Value > d.Value;
        return invalidLotRange ? Array.Empty<MarketLot>() : stock.Where(lot =>
            lot.Price >= a.Value && lot.Price <= b.Value && lot.Wear >= c.Value && lot.Wear <= d.Value).ToArray();
    }

    private static void RenderMarketLots(Product item, Wallet wallet, string path, float width)
    {
        Button(panel, "CloseMarketInspect", Local("‹  К предложениям", "‹  Back to offers"), 24, 76, 182, 36, false, () =>
        {
            marketSelection = null;
            status = "";
            Render();
        });
        Text(panel, status, 220, 76, width - 382, 36, 16, false, TextAlignmentOptions.MidlineRight);

        var available = StockFor(item).Where(lot => !wallet.SoldLots.Contains(lot.Id)).ToArray();
        var filtered = FilterLots(available);
        var selected = Array.Find(filtered, lot => lot.Id == activeLot) ?? filtered.FirstOrDefault();
        float w = width - 12;
        float heroHeight = w >= 740 ? 268 : 285;
        float tableY = 54 + heroHeight + 20;
        const int rowsPerPage = 8;
        int pages = Math.Max(1, (filtered.Length + rowsPerPage - 1) / rowsPerPage);
        lotPage = Math.Clamp(lotPage, 0, pages - 1);
        float tableHeight = 138 + Math.Max(1, Math.Min(rowsPerPage, filtered.Length)) * 52 + (pages > 1 ? 36 : 0);
        float chartY = tableY + tableHeight + 18;
        float relatedY = chartY + PriceHistoryHeight + 18;
        int columns = w >= 840 ? 4 : w >= 590 ? 3 : 2;
        var related = CatalogProducts.Where(other => other.Wear.HasValue && other.Category == item.Category && other.Id != item.Id)
            .OrderBy(other => Math.Abs((long)other.Price - item.Price))
            .Select(other => Array.Find(StockFor(other), lot => !wallet.SoldLots.Contains(lot.Id)))
            .Where(lot => lot != null).Take(columns).ToArray();
        var body = MarketScroll(124, width, relatedY + (related.Length > 0 ? 248 : 0), marketScrollPosition);
        Button(panel, "JumpPriceHistory", Local("История цены", "Price history"), width - 150, 76, 174, 36, false, () =>
        {
            float range = marketScroll.content.rect.height - marketScroll.viewport.rect.height;
            if (range > 0) marketScroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(chartY / range);
        });
        Text(body, item.Name, 0, 0, w, 44, 30, true);

        float previewWidth = Mathf.Min(600, w * (w >= 740 ? .40f : .32f));
        float detailsWidth = w - previewWidth - 14;
        var preview = Surface(body, "MarketArtwork", 0, 54, previewWidth, heroHeight, ui.Colour("Well"), 0, 12);
        DrawRarityGlow(preview, item.Rarity, previewWidth, heroHeight);
        DrawArt(preview, ArtOf(item) + "-large", 14, 14, previewWidth - 28, heroHeight - 28, 1.45f);
        var info = Surface(body, "MarketInspect", previewWidth + 14, 54, detailsWidth, heroHeight, ui.Colour("Well"), 0, 12);
        float track = detailsWidth - 32;
        InspectRow(info, Local("Категория", "Category"), CategoryName(item.Category), 10, track);
        InspectRow(info, Local("Редкость", "Rarity"), RarityName(item.Rarity), 46, track);
        InspectRow(info, Local("Состояние", "Exterior"), selected == null ? "—" : WearName(WearGrade(selected.Wear)), 82, track);
        if (selected != null)
        {
            DrawWear(info, selected.Wear, 16, 130, track);
            float buyY = heroHeight - 56;
            float priceWidth = Mathf.Min(140, track * .29f);
            float buttonWidth = Mathf.Min(170, (track - priceWidth - 16) / 2);
            Text(info, Credits(selected.Price), 16, buyY, priceWidth, 40, 23, true);
            bool added = cart.ContainsKey(selected.Id);
            Button(info, "AddMarketLot", added ? Local("Убрать", "Remove") : Local("В корзину", "Add to cart"),
                24 + priceWidth, buyY, buttonWidth, 40, false, () => ToggleCartLot(selected));
            if (selected.Price <= wallet.Credits)
                Button(info, "BuyMarketLot", Local("Купить сейчас", "Buy now"), 32 + priceWidth + buttonWidth, buyY,
                    buttonWidth, 40, true, () => PurchaseLots(new[] { selected }, path));
            else
                Text(info, Local("Мало средств", "Insufficient funds"), 32 + priceWidth + buttonWidth, buyY,
                    track - priceWidth - buttonWidth - 16, 40, 14, false);
        }

        var table = Surface(body, "MarketLots", 0, tableY, w, tableHeight, ui.Colour("Well"), 0, 12);
        Text(table, Local("Лоты в продаже", "Listings"), 16, 8, w - 164, 34, 21, true);
        Text(table, $"{filtered.Length} / {available.Length}", w - 130, 8, 114, 34, 16, false, TextAlignmentOptions.MidlineRight);
        DrawLotFilters(table, w);
        Text(table, Local("Состояние", "Exterior"), 16, 101, w * .31f, 27, 14, false);
        Text(table, "Float", w * .37f, 101, w * .20f, 27, 14, false);
        Text(table, Local("Цена ↑", "Price ↑"), w * .69f, 101, w * .15f, 27, 14, false);
        for (int i = 0; i < rowsPerPage && lotPage * rowsPerPage + i < filtered.Length; i++)
        {
            var lot = filtered[lotPage * rowsPerPage + i];
            bool isSelected = lot == selected;
            var row = ActionSurface(table, "MarketLot-" + lot.Id, 8, 132 + i * 52, w - 16, 48,
                isSelected ? SelectionFill : ui.Colour("PanelBg"), isSelected ? SelectionLine : 0, 8, () =>
                {
                    activeLot = lot.Id;
                    RememberMarketScroll();
                    Render();
                });
            int grade = WearGrade(lot.Wear);
            Text(row, WearCodes[grade], 10, 4, 38, 40, 16, true, color: WearColours[grade]);
            if (w >= 580) Text(row, WearName(grade), 52, 4, w * .34f - 52, 40, 15, false);
            float column = w * .37f - 8;
            Text(row, lot.Wear.ToString("0.000000", CultureInfo.InvariantCulture), column, 2, w * .26f, 23, 16, true);
            DrawWearScale(row, lot.Wear, column, 26, w * .25f);
            Text(row, Credits(lot.Price), w * .69f - 8, 4, w * .17f, 40, 17, true);
            string action = isSelected ? Local("Выбран", "Selected") : cart.ContainsKey(lot.Id) ? Local("В корзине", "In cart") : Local("Выбрать", "Select");
            Text(row, action, w * .86f - 8, 4, w * .14f - 16, 40, 14, isSelected, TextAlignmentOptions.MidlineRight);
        }
        if (filtered.Length == 0)
            Text(table, invalidLotRange ? Local("Проверьте диапазоны цены и float (0–1)", "Check the price and float ranges (0–1)")
                    : Local("По этим условиям нет лотов", "No listings match these filters"), 16, 138, w - 32, 38, 16, false);
        if (pages > 1)
        {
            float y = tableHeight - 37;
            Text(table, Local("Стр. ", "Page ") + $"{lotPage + 1} / {pages}", w - 154, y, 100, 30, 15, false, TextAlignmentOptions.Center);
            if (lotPage > 0) Button(table, "LotsPrevious", "‹", w - 186, y, 32, 30, false, () => ChangeLotPage(-1));
            if (lotPage + 1 < pages) Button(table, "LotsNext", "›", w - 54, y, 32, 30, false, () => ChangeLotPage(1));
        }

        DrawPriceHistory(body, item, chartY, w, () => { RememberMarketScroll(); Render(); });
        if (related.Length == 0) return;
        Text(body, Local("Из той же категории", "From the same category"), 0, relatedY, w, 34, 21, true);
        float cardWidth = (w - (columns - 1) * 12) / columns;
        for (int i = 0; i < related.Length; i++)
        {
            var lot = related[i];
            var card = ActionSurface(body, "Related-" + lot.Item.Id, i * (cardWidth + 12), relatedY + 38, cardWidth, 210,
                ui.Colour("Well"), 0, 10, () => InspectProduct(lot.Item with { Wear = lot.Wear, Price = lot.Price }));
            DrawSkinCard(card, lot.Item with { Wear = lot.Wear }, cardWidth, 210, Local("от ", "from ") + Credits(lot.Price));
        }
    }

    private static void ChangeLotPage(int direction)
    {
        lotPage += direction;
        RememberMarketScroll();
        Render();
    }

    private static void DrawLotFilters(GameObject parent, float width)
    {
        bool showReset = width >= 580;
        float fieldWidth = Mathf.Min(154, (width - (showReset ? 260 : 164)) / 4);
        const int spacing = 8;
        float x = 16;
        MarketInput(parent, "LotPriceMin", lotPriceMin, Local("Цена от, $", "Min price, $"), x, 52, fieldWidth, 36, v => lotPriceMin = v, numeric: true, refresh: false);
        x += fieldWidth + spacing;
        MarketInput(parent, "LotPriceMax", lotPriceMax, Local("Цена до, $", "Max price, $"), x, 52, fieldWidth, 36, v => lotPriceMax = v, numeric: true, refresh: false);
        x += fieldWidth + spacing;
        MarketInput(parent, "LotFloatMin", lotFloatMin, Local("Float от", "Min float"), x, 52, fieldWidth, 36, v => lotFloatMin = v, refresh: false);
        x += fieldWidth + spacing;
        MarketInput(parent, "LotFloatMax", lotFloatMax, Local("Float до", "Max float"), x, 52, fieldWidth, 36, v => lotFloatMax = v, refresh: false);
        x += fieldWidth + spacing;
        Button(parent, "ApplyLotFilters", Local("Найти", "Apply"), x, 52, 96, 36, false, () =>
        {
            lotPage = 0;
            activeLot = null;
            RememberMarketScroll();
            Render();
        });
        if (showReset)
            Button(parent, "ResetLotFilters", Local("Сбросить", "Reset"), x + 104, 52, 88, 36, false, () =>
            {
                RememberMarketScroll();
                float position = marketScrollPosition;
                ResetLotView();
                marketScrollPosition = position;
                Render();
            });
    }

    private static void RenderMarketCart(Wallet wallet, string path, float width)
    {
        var lots = cart.Values.ToArray();
        long total = lots.Sum(lot => (long)lot.Price);
        Text(panel, Local("Корзина", "Cart"), 24, 78, width * .44f, 44, 28, true);
        Text(panel, status, 24 + width * .44f, 78, width * .56f, 44, 16, false, TextAlignmentOptions.MidlineRight);
        if (lots.Length == 0)
        {
            Text(panel, Local("Добавьте лоты со страницы предмета", "Add listings from an item's page"), 24, 142, width, 40, 17, false);
            return;
        }
        bool wide = width >= 820;
        float summaryWidth = wide ? Mathf.Clamp(width * .29f, 260, 380) : width;
        float listWidth = wide ? width - summaryWidth - 14 : width;
        var footer = Surface(panel, "CartTotal", wide ? 24 + listWidth + 14 : 24, wide ? 132 : drawnSize.y - 76,
            summaryWidth, wide ? 140 : 56, ui.Colour("Well"), 0, 10);
        Text(footer, Local("Итого", "Total"), 16, wide ? 10 : 6, wide ? summaryWidth - 32 : 70, 38, 17, false);
        Text(footer, "$" + total.ToString("N0"), wide ? 16 : 94, wide ? 42 : 6,
            wide ? summaryWidth - 32 : width - 290, 40, 23, true);
        float actionX = wide ? 16 : width - 182;
        float actionY = wide ? 88 : 8;
        float actionWidth = wide ? summaryWidth - 32 : 168;
        if (total <= wallet.Credits)
            Button(footer, "CheckoutMarketCart", Local("Купить всё", "Buy all"),
                actionX, actionY, actionWidth, 40, true, () => PurchaseLots(lots, path));
        else
            Text(footer, Local("Мало средств", "Insufficient funds"), actionX, actionY, actionWidth, 40, 16, false);
        const float rowHeight = 76;
        var list = MarketScroll(132, listWidth, lots.Length * rowHeight - 6, 1, bottom: wide ? 20 : 88);
        float rowWidth = listWidth - 12;
        for (int i = 0; i < lots.Length; i++)
        {
            var lot = lots[i];
            var row = Surface(list, "CartLot-" + lot.Id, 0, i * rowHeight, rowWidth, rowHeight - 6, ui.Colour("Well"), 0, 8);
            DrawArt(row, ArtOf(lot.Item), 8, 6, 88, 58);
            Text(row, lot.Item.Name, 106, 8, rowWidth - 318, 26, 17, true);
            int grade = WearGrade(lot.Wear);
            Text(row, WearCodes[grade] + "  " + lot.Wear.ToString("0.000000", CultureInfo.InvariantCulture),
                106, 35, rowWidth - 318, 25, 15, false, color: WearColours[grade]);
            Text(row, Credits(lot.Price), rowWidth - 208, 12, 88, 46, 18, true, TextAlignmentOptions.MidlineRight);
            Button(row, "RemoveCartLot-" + lot.Id, Local("Убрать", "Remove"), rowWidth - 108, 16, 96, 38, false, () => ToggleCartLot(lot));
        }
    }
}

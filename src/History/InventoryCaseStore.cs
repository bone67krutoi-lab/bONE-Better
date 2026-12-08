using System;
using System.Linq;
using TMPro;
using UnityEngine;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private static void DrawCaseStore(Wallet wallet, string path, float width)
    {
        var cases = ContainerProducts.Where(product => product.Group == "case").ToArray();
        var selected = Array.Find(cases, product => product.Id == selectedId) ?? cases[0];
        selectedId = selected.Id;
        var pool = Array.Find(LoadPools(), candidate => candidate.Id == selected.Id);
        var key = Array.Find(ContainerProducts, product => product.Id == pool?.Key);
        float pickW = Mathf.Clamp(width * .24f, 148, 296);
        float contentW = width - pickW - 14;
        const float top = 84;
        float shelfH = Mathf.Max(140, drawnSize.y - top - 20);
        var shelves = Surface(panel, "CaseShelf", 24, top, pickW, shelfH, ui.Colour("Well"), QuietLine, 12);
        Text(shelves, Local("Кейсы", "Cases"), 12, 6, pickW - 24, 31, 20, true);
        var shelfList = ItemScroll(shelves, "CaseShelfScroll", 8, 41, pickW - 16, shelfH - 49, cases.Length * 118, out _,
            caseShelfPosition);
        for (int i = 0; i < cases.Length; i++)
        {
            var item = cases[i];
            bool current = item == selected;
            var entry = ActionSurface(shelfList, "Select-" + item.Id, 0, 118 * i, pickW - 28, 110,
                current ? SelectionFill : ui.Colour("PanelBg"), current ? SelectionLine : 0u, 8, () =>
                {
                    selectedId = item.Id;
                    caseShelfPosition = shelfList.transform.parent.parent.GetComponent<UnityEngine.UI.ScrollRect>().verticalNormalizedPosition;
                    pendingId = null;
                    status = "";
                    Render();
                });
            DrawArt(entry, item.Id, 8, 4, pickW - 32, 75);
            Text(entry, ProductName(item), 5, 78, pickW - 26, 24, 15, true, TextAlignmentOptions.Center);
        }

        var drops = pool?.Pool.OrderByDescending(item => item.Tier).ToArray() ?? Array.Empty<PoolItem>();
        float inner = contentW - 12;
        int cols = Mathf.Clamp(Mathf.FloorToInt((inner + 10) / 160), 2, 6);
        float dropW = (inner - (cols - 1) * 10) / cols;
        const float cardH = 154;
        const float contentsY = 298;
        float totalH = contentsY + 45 + Mathf.CeilToInt(drops.Length / (float)cols) * (cardH + 10);
        var page = ItemScroll(panel, "CaseStoreScroll", 38 + pickW, top, contentW,
            Mathf.Max(80, drawnSize.y - top - 20), totalH, out _);
        var detail = Surface(page, "CaseStoreDetail", 0, 0, inner, 284, ui.Colour("Well"), 0, 12);
        float artW = inner * .43f;
        DrawArt(detail, selected.Id + "-large", 12, 12, artW - 24, 258, 1.4f);
        float x = artW + 8;
        float infoW = inner - x - 16;
        Text(detail, ProductName(selected), x, 12, infoW, 42, 24, true);
        Text(detail, Local("Кейсов в клубе: ", "Cases in inventory: ") + Quantity(wallet, selected.Id), x, 54, infoW, 25, 16, false);
        if (key != null)
        {
            DrawArt(detail, key.Id, x, 88, 42, 34);
            Text(detail, ProductName(key), x + 47, 86, infoW - 47, 20, 15, true);
            Text(detail, Local("Ключей в клубе: ", "Keys in inventory: ") + Quantity(wallet, key.Id),
                x + 47, 105, infoW - 47, 20, 14, false);
        }
        Text(detail, status, x, 130, infoW, 23, 14, false);
        var pending = pendingId == selected.Id ? selected : key != null && pendingId == key.Id ? key : null;
        float buyW = Mathf.Min(205, infoW);
        if (pending != null)
        {
            pending = pending with { Price = MarketQuote(pending, stockDay) };
            Text(detail, ProductName(pending) + "  " + Credits(pending.Price), x, 155, infoW, 25, 15, true);
            Button(detail, "ConfirmItem", Local("Подтвердить", "Confirm"), x, 183, buyW, 39, true,
                () => Buy(pending, wallet.Credits, path), translucent: true);
            Button(detail, "CancelItem", Local("Отмена", "Cancel"), x, 230, buyW, 36, false,
                () => { pendingId = null; Render(); }, translucent: true);
        }
        else
        {
            DrawCasePurchase(detail, selected, Local("Купить кейс", "Buy case"), wallet, x, 161, buyW);
            if (key != null) DrawCasePurchase(detail, key, Local("Купить ключ", "Buy key"), wallet, x, 207, buyW);
        }
        Text(page, Local("Содержимое кейса", "Case contents"), 0, contentsY, inner * .72f, 32, 22, true);
        Text(page, drops.Length.ToString(), inner * .72f, contentsY, inner * .28f - 3, 32, 17, false, TextAlignmentOptions.MidlineRight);
        for (int i = 0; i < drops.Length; i++)
        {
            var drop = drops[i];
            var tile = ActionSurface(page, "CaseDrop-" + i, i % cols * (dropW + 10), contentsY + 40 + i / cols * (cardH + 10), dropW, cardH,
                ui.Colour("Well"), QuietLine, 8, () => OpenDropOnMarket(drop.Id));
            DrawRarityGlow(tile, TierColours[drop.Tier], dropW, 102, opacity: 85);
            DrawArt(tile, drop.Id, 10, 7, dropW - 20, 88);
            Surface(tile, "DropRarity", 8, 99, dropW - 16, 3, TierColours[drop.Tier], 0, 1);
            string[] name = drop.Name.Split(" | ", 2, StringSplitOptions.None);
            Text(tile, name[0], 9, 104, dropW - 18, 20, 14, false);
            if (name.Length > 1) Text(tile, name[1], 9, 124, dropW - 18, 23, 15, true);
        }
    }

    private static void DrawCasePurchase(GameObject host, Product item, string verb, Wallet wallet, float x, float y, float w)
    {
        item = item with { Price = MarketQuote(item, stockDay) };
        if (wallet.Credits < item.Price)
        {
            Text(host, Credits(item.Price) + Local("  Мало средств", "  Insufficient funds"), x, y, w, 38, 14, false);
            return;
        }
        Button(host, "Buy-" + item.Id, verb + "  " + Credits(item.Price), x, y, w, 38, item.Group == "case",
            () => { pendingId = item.Id; status = ""; Render(); }, translucent: true, icon: item.Group == "case" ? "case" : null);
    }

    private static float caseShelfPosition = 1;

    private static void OpenDropOnMarket(string id)
    {
        var product = Array.Find(CatalogProducts, item => item.Id == id && item.Wear.HasValue);
        if (product == null)
        {
            status = Local("Скин недоступен на площадке", "This skin is unavailable on the market");
            Render();
            return;
        }
        tab = 1;
        cartOpen = false;
        InspectProduct(product);
    }
}

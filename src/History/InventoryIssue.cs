using System;
using System.Linq;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private static bool issuePicker;
    private static object issueLogos;

    private static DataPlayer[] ClubRecipients()
    {
        var club = GlobalValues.DataTeam;
        if (club == null) return Array.Empty<DataPlayer>();
        return new[] { club, club.GetAcademyTeam() }.Where(team => team != null)
            .SelectMany(team => team.GetAllPlayers()?.ToArray() ?? Array.Empty<DataPlayer>())
            .Where(player => player != null).DistinctBy(player => player.Id).ToArray();
    }

    private static void DrawIssuePicker(Product item, string path, float width, float height)
    {
        var recipients = ClubRecipients();
        var shade = ui.New("IssueShade", panel.transform);
        ui.Inset(shade, 0, 0, 0, 0);
        var blocker = shade.AddComponent<Image>();
        blocker.color = new Color(0, 0, 0, .66f);
        blocker.raycastTarget = true;
        float w = Mathf.Min(970, width - 18);
        int cols = Mathf.Clamp(Mathf.FloorToInt((w - 34) / 154), 2, 5);
        float cardW = (w - 44 - (cols - 1) * 10) / cols;
        float cardH = Mathf.Clamp(cardW * 1.10f, 136, 188);
        int rows = (recipients.Length + cols - 1) / cols;
        float contentH = Mathf.Max(66, rows * (cardH + 10) - 10);
        float viewH = Mathf.Min(contentH, Mathf.Max(108, height - 148));
        float h = 123 + viewH;
        var sheet = Surface(shade, "IssueItem", (drawnSize.x - w) / 2, (drawnSize.y - h) / 2, w, h,
            ui.Colour("PanelBg"), ui.Colour("Line"), 14);
        Text(sheet, Local("Кому выдать скин?", "Issue skin to"), 20, 12, w - 84, 36, 25, true);
        Button(sheet, "CloseIssuePicker", "×", w - 52, 14, 36, 34, false, () => { issuePicker = false; Render(); }, translucent: true);
        var itemBar = Surface(sheet, "IssueSkin", 20, 55, w - 40, 45, ui.Colour("Well"), 0, 8);
        DrawArt(itemBar, ArtOf(item), 8, 3, 74, 39);
        Text(itemBar, ProductName(item), 92, 0, w - 150, 45, 17, true);
        if (recipients.Length == 0)
        {
            Text(sheet, Local("В составе клуба пока нет игроков", "The club has no players yet"), 20, 109, w - 40, 36, 17, false);
            return;
        }
        var grid = ItemScroll(sheet, "RecipientScroll", 16, 110, w - 28, viewH, contentH, out _);
        issueLogos = Activator.CreateInstance(ui.Type("LogoKit"), nonPublic: true);
        for (int i = 0; i < recipients.Length; i++)
        {
            var player = recipients[i];
            var tile = ActionSurface(grid, "IssueTo-" + player.Id, i % cols * (cardW + 10), i / cols * (cardH + 10),
                cardW, cardH, ui.Colour("Well"), QuietLine, 10, () => SetItemRecipient(item, path, player.Id));
            var portrait = ui.Call("Look", "NewPhoto", tile.transform, "Portrait", issueLogos);
            float size = Mathf.Min(cardW - 20, cardH - 48);
            ui.Call("Look", "PlacePhoto", portrait, (cardW - size) / 2f, 8f, size);
            ui.Call("Look", "SetPhoto", portrait, issueLogos, player.Id, SelectionFill, player.TeamId);
            Text(tile, player.Nick, 6, cardH - 36, cardW - 12, 31, 18, true, TextAlignmentOptions.Center);
        }
    }

    private static void SetItemRecipient(Product item, string path, string recipient)
    {
        try
        {
            if (!CanChangeInventory(path)) return;
            var wallet = ReadWallet(path);
            int count = Quantity(wallet, item.Id);
            if (!item.Wear.HasValue || count == 0) return;
            if (recipient == null)
            {
                if (!wallet.Issued.Remove(item.Id)) return;
                status = Local("Скин возвращён в клуб", "Skin returned to the club");
            }
            else
            {
                var player = Array.Find(ClubRecipients(), p => p.Id == recipient);
                if (player == null || wallet.Issued.ContainsKey(item.Id)) return;
                string id = item.Id;
                if (count > 1)
                {
                    // Legacy stacks use one shared definition. Give out a single instance.
                    id = "issued-" + Guid.NewGuid().ToString("N");
                    wallet.Owned[item.Id] = count - 1;
                    wallet.Drops.Add(id, new UnboxedItem(ArtOf(item), item.Name, item.Wear.Value, 0, false, item.Price));
                }
                wallet.Issued[id] = recipient;
                if (wallet.Equipped == item.Id && count == 1) wallet = wallet with { Equipped = null };
                status = Local("Выдано игроку ", "Issued to ") + player.Nick;
                selectedId = id;
            }
            Commit(wallet);
            issuePicker = clubMenu = false;
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Issue item: " + ex.Message);
            status = Local("Не удалось изменить выдачу", "Couldn't update the assignment");
            issuePicker = false;
        }
        Render();
    }

    private static void DrawItemIcon(GameObject button, string kind, float height, uint ink)
    {
        float y = height / 2 - 7;
        void Stroke(float x, float dy, float w, float h) =>
            Surface(button, "IconStroke", 12 + x, y + dy, w, h, ink, 0, .6f);
        switch (kind)
        {
            case "sell":
                Stroke(1, 3, 13, 1.5f); Stroke(1, 11, 13, 1.5f);
                Stroke(1, 4, 1.5f, 7); Stroke(12.5f, 4, 1.5f, 7); Stroke(9, 7, 3, 1.5f);
                break;
            case "issue":
            case "return":
                bool back = kind == "return";
                Stroke(1, 6, 12, 1.5f); Stroke(back ? 1 : 12, 3, 1.5f, 7);
                Stroke(back ? 3 : 10, 4, 1.5f, 2); Stroke(back ? 3 : 10, 8, 1.5f, 2);
                break;
            case "case":
                Stroke(1, 3, 13, 1.5f); Stroke(1, 11, 13, 1.5f);
                Stroke(1, 4, 1.5f, 7); Stroke(12.5f, 4, 1.5f, 7); Stroke(4, 6, 7, 1.5f);
                break;
        }
    }
}

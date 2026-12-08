using System;
using System.Collections.Generic;
using System.Text.Json;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class TalentReportMail
{
    public sealed record PlayerIdentity(string Id, string Country, string Team);
    private sealed record Entry(string Nick, string Age, string Maps, string Ratio, string Potential, string Rating, PlayerIdentity Identity);
    private sealed record Report(string Period, List<Entry> Entries, string Footer);

    private static readonly uint[] Podium = { 0xECC779FF, 0xC5D3E5FF, 0xD49775FF };
    private static EmSkinUi ui;
    private static Func<Transform> inboxView;
    private static IntPtr emailId;
    private static Report report;
    private static GameObject card;
    private static object logos;
    private static readonly List<IntPtr> clicks = new();
    private const string DataTag = "<link=\"better-prospects:";

    internal static string Encode(PlayerIdentity[] entries) =>
        DataTag + Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(entries)) + "\"></link>";

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        var inbox = ui.Type("InboxPage");
        inboxView = AccessTools.PropertyGetter(inbox, "View").CreateDelegate<Func<Transform>>();
        HarmonyMethod Hook(string name) => new(typeof(TalentReportMail), name);
        patches.Patch(AccessTools.Method(inbox, "Pane"), prefix: Hook(nameof(SelectReport)));
        patches.Patch(AccessTools.Method(inbox, "Put"), prefix: Hook(nameof(ShowPeriod)));
        patches.Patch(AccessTools.Method(inbox, "ContentBlock"), prefix: Hook(nameof(Render)));
        patches.Patch(AccessTools.Method(inbox, "Teardown"), postfix: Hook(nameof(Clear)));
        patches.Patch(AccessTools.Method(inbox, "Tick"), postfix: Hook(nameof(UpdateImages)));
    }

    private static void Clear()
    {
        RemoveCard();
        emailId = IntPtr.Zero;
        report = null;
    }

    private static void RemoveCard()
    {
        if (clicks.Count != 0) ui.Forget(clicks);
        logos = null;
        if (card == null) return;
        card.SetActive(false);
        UnityEngine.Object.Destroy(card);
        card = null;
    }

    private static void SelectReport()
    {
        var view = inboxView();
        var email = view?.GetComponent<EmailView>()?._email;
        if (email == null || view.Find("InboxContent")?.gameObject.activeSelf != true)
        {
            if (report != null) Clear();
            return;
        }

        if (emailId == email.Pointer) return;
        Clear();
        emailId = email.Pointer;
        string title = email.Subject ?? "";
        if (title.StartsWith("Проспекты месяца · ", StringComparison.Ordinal) ||
            title.StartsWith("Monthly prospects · ", StringComparison.Ordinal))
            report = Parse(email.BodyBeforeContent, email.BodyAfterContent, 25);
        else if ((title.StartsWith("Проспекты года · ", StringComparison.Ordinal) ||
                  title.StartsWith("Annual prospects · ", StringComparison.Ordinal)) &&
                 email.BodyAfterContent?.StartsWith(DataTag, StringComparison.Ordinal) == true)
            report = Parse(email.BodyBeforeContent, email.BodyAfterContent, 3);
    }

    private static Report Parse(string body, string metadata, int limit)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        var lines = body.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2) return null;

        var entries = new List<Entry>();
        var footer = new List<string>();
        var players = ReadIdentities(metadata);
        Dictionary<string, PlayerIdentity> legacy = null;
        foreach (string line in lines.AsSpan(1))
        {
            int dot = line.IndexOf(". ", StringComparison.Ordinal);
            if (dot < 1 || !int.TryParse(line.AsSpan(0, dot), out int rank))
            {
                footer.Add(line);
                continue;
            }
            if (rank < 1 || rank > limit) continue;
            var columns = line[(dot + 2)..].Split(" · ");
            if (columns.Length < 3) continue;
            var identity = rank <= players.Length ? players[rank - 1] : null;
            if (identity == null)
            {
                legacy ??= LegacyIdentities();
                legacy.TryGetValue(columns[0], out identity);
            }
            string tail = columns[^1];
            string ratingText = tail.StartsWith("Рейтинг ", StringComparison.Ordinal)
                ? ModLocale.Pick(tail, "Rating " + tail.Substring("Рейтинг ".Length))
                : tail.StartsWith("Rating ", StringComparison.Ordinal)
                    ? ModLocale.Pick("Рейтинг " + tail.Substring("Rating ".Length), tail)
                    : "";
            entries.Add(new Entry(columns[0], columns[1],
                columns.Length > 3 ? columns[2] : "",
                columns.Length > 3 ? columns[3].Replace("K/D ", "") : "",
                tail.Replace("оценка потенциала ", "").Replace("potential rating ", ""),
                ratingText, identity));
        }
        return new Report(lines[0], entries, string.Join("\n", footer));
    }

    private static PlayerIdentity[] ReadIdentities(string metadata)
    {
        if (metadata?.StartsWith(DataTag, StringComparison.Ordinal) != true) return Array.Empty<PlayerIdentity>();
        var end = metadata.IndexOf('"', DataTag.Length);
        if (end < 0 || end - DataTag.Length > 32000) return Array.Empty<PlayerIdentity>();
        try { return JsonSerializer.Deserialize<PlayerIdentity[]>(Convert.FromBase64String(metadata[DataTag.Length..end])) ?? Array.Empty<PlayerIdentity>(); }
        catch (Exception ex) when (ex is FormatException or JsonException) { return Array.Empty<PlayerIdentity>(); }
    }

    private static Dictionary<string, PlayerIdentity> LegacyIdentities()
    {
        var result = new Dictionary<string, PlayerIdentity>(StringComparer.Ordinal);
        var players = DataBase<DataPlayers, DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
        if (players == null) return result;
        foreach (var p in players)
            if (p != null && !string.IsNullOrWhiteSpace(p.Nick))
            {
                var identity = new PlayerIdentity(p.Id, p.Country, p.TeamId);
                if (!result.TryAdd(p.Nick, identity)) result[p.Nick] = null;
            }
        return result;
    }

    private static void UpdateImages()
    {
        if (card != null && card.activeInHierarchy && logos != null) ui.CallOn(logos, "Tick", true);
    }

    private static void ShowPeriod(TMP_Text __0, ref string __1)
    {
        if (report == null || __0 == null) return;
        if (__0.name == "Before") __1 = report.Period;
        if (__0.name == "After" && __1?.Contains("better-prospects:", StringComparison.Ordinal) == true) __1 = "";
    }

    private static bool Render(float __1, float __2, bool __3, ref float __result)
    {
        if (report == null || __3 || ui.Static("InboxPage", "_bodyContent") is not GameObject parent || parent == null)
            return true;
        RemoveCard();
        try
        {
            __result = Draw(parent.transform, report, __1, __2);
            return false;
        }
        catch (Exception ex)
        {
            RemoveCard();
            BetterPlugin.Instance.Log.LogWarning("[Better/Prospects] " + ex.GetBaseException().Message);
            var before = ui.Static("InboxPage", "_before") as TMP_Text;
            if (before != null) before.text = inboxView()?.GetComponent<EmailView>()?._email?.BodyBeforeContent;
            return true;
        }
    }

    private static float Draw(Transform parent, Report data, float width, float y)
    {
        card = ui.New("BetterProspectReport", parent);
        logos = Activator.CreateInstance(ui.Type("LogoKit"), nonPublic: true);
        ui.Place(card, 24, y, width, 1);
        uint well = ui.Colour("Well");
        uint soft = ui.Colour("SoftText");
        uint line = ui.Colour("Line");
        var rows = data.Entries;
        int podiumCount = Math.Min(3, rows.Count);
        const float gap = 10;
        bool compact = width < 570;
        float tileWidth = compact ? width : (width - 2 * gap) / 3;
        float tileHeight = compact ? 102 : 152;
        for (int i = 0; i < podiumCount; i++)
        {
            var tile = Panel(card.transform, "Podium " + (i + 1), compact ? 0 : i * (tileWidth + gap),
                compact ? i * (tileHeight + gap) : 0, tileWidth, tileHeight, well, 10);
            Panel(tile.transform, "Rank accent", 11, 12, 3, tileHeight - 24, Podium[i], 1);
            Label(tile, $"0{i + 1}", 25, Podium[i], 24, 10, 55, 33, true);
            var entry = rows[i];
            float portraitWidth = compact ? 104 : Math.Min(121, tileWidth * .42f);
            float portraitX = tileWidth - portraitWidth - 8;
            float nameX = compact ? 76 : 24;
            float textWidth = portraitX - nameX - 4;
            Label(tile, entry.Nick, 21, uint.MaxValue, nameX, compact ? 10 : 48, textWidth, 30, true);
            string facts = string.Join("  ·  ", entry.Age, entry.Maps.Length == 0 ? entry.Potential : entry.Maps);
            Label(tile, facts, 13, soft, nameX, compact ? 41 : 82, textWidth, 22);
            Label(tile, entry.Rating.Length > 0 ? entry.Rating : (entry.Ratio.Length > 0 ? entry.Ratio : "—") + " K/D", 14, Podium[i],
                nameX, compact ? 64 : 105, textWidth, 23, true);
            Picture(tile, "Portrait", ImageLoaderType.PLAYER, entry.Identity?.Id, portraitX, 7, portraitWidth, tileHeight - 13);
            PlayerLink(tile, entry, 0, 0, tileWidth, tileHeight);
        }

        float cursor = podiumCount == 0 ? 0 : compact ? podiumCount * (tileHeight + gap) : tileHeight + 20;
        if (rows.Count > 3)
        {
            bool hasPeriodStats = rows.Exists(entry => entry.Maps.Length > 0);
            Label(card, ModLocale.Pick($"Места 4–{rows.Count}", $"Ranks 4–{rows.Count}"), 18, uint.MaxValue, 0, cursor, width, 28, true);
            cursor += 34;
            var head = Panel(card.transform, "Ranking header", 0, cursor, width, 30, well, 6);
            Columns(head, ModLocale.Pick("Место", "Rank"), ModLocale.Pick("Игрок", "Player"), ModLocale.Pick("Команда", "Team"), ModLocale.Pick("Возраст", "Age"),
                hasPeriodStats ? ModLocale.Pick("Карты", "Maps") : ModLocale.Pick("Потенциал", "Potential"),
                hasPeriodStats ? "K/D" : "", 0, true, null);
            cursor += 30;
            for (int i = 3; i < rows.Count; i++)
            {
                var entry = rows[i];
                var team = entry.Identity?.Team is { Length: > 0 } teamId ? DataBase<DataTeams, DataTeam>.Get(teamId) : null;
                Columns(card, (i + 1).ToString(), entry.Nick, team?.Name ?? "—",
                    entry.Age.Replace(" лет", "").Replace(" y.o.", ""),
                    hasPeriodStats ? entry.Maps.Replace(" карт", "").Replace(" maps", "") : entry.Potential,
                    entry.Ratio, cursor, false, entry);
                Panel(card.transform, "Row divider", 0, cursor + 37, width, 1, line, 0);
                cursor += 38;
            }
            cursor += 12;
        }

        if (!string.IsNullOrEmpty(data.Footer))
        {
            var footer = ui.Text(card, "Note", data.Footer, 13, false, soft, TextAlignmentOptions.TopLeft);
            footer.richText = false;
            footer.raycastTarget = false;
            float height = footer.GetPreferredValues(data.Footer, width, 0).y + 6;
            ui.Place(footer, 0, cursor, width, height);
            cursor += height;
        }
        ui.Place(card, 24, y, width, cursor);
        return y + cursor + 8;

        void Columns(GameObject target, string rank, string nick, string team, string age, string maps, string ratio,
            float top, bool header, Entry entry)
        {
            float size = header ? 11 : 14;
            float rowHeight = header ? 30 : 37;
            float teamX = width * .46f;
            float nickX = compact ? 85 : 103;
            Label(target, rank, size, soft, 12, top, 44, rowHeight, header);
            Label(target, nick, size, header ? soft : uint.MaxValue, nickX, top, teamX - nickX - 10, rowHeight, true);
            Label(target, team, size, header ? soft : uint.MaxValue, teamX + (header ? 0 : 31), top,
                width * .22f - (header ? 5 : 36), rowHeight, header);
            Label(target, age, size, soft, width * .69f, top, width * .11f, rowHeight, header);
            Label(target, maps, size, soft, width * .81f, top, width * .10f, rowHeight, header);
            Label(target, ratio, size, header ? soft : uint.MaxValue, width * .92f, top, width * .075f, rowHeight, header);
            if (entry == null) return;
            Picture(target, "Portrait", ImageLoaderType.PLAYER, entry.Identity?.Id, compact ? 32 : 46, top + 2, 31, 33);
            Picture(target, "Flag", ImageLoaderType.FLAG, entry.Identity?.Country, nickX - 21, top + 12, 17, 12);
            Picture(target, "Team", ImageLoaderType.TEAM, entry.Identity?.Team, teamX, top + 7, 24, 24);
            PlayerLink(target, entry, 0, top, width, rowHeight);
        }
    }

    private static void Picture(GameObject target, string name, ImageLoaderType type, string id, float x, float y, float w, float h)
    {
        if (string.IsNullOrEmpty(id)) return;
        var slot = ui.CallOn(logos, "New", target.transform, name, type);
        var image = EmSkinUi.Field<Image>(slot, "Img");
        image.preserveAspect = true;
        image.raycastTarget = false;
        ui.Place(image.gameObject, x, y, w, h);
        ui.CallOn(logos, "Set", slot, id);
    }

    private static void PlayerLink(GameObject target, Entry entry, float x, float y, float w, float h)
    {
        if (entry.Identity?.Id is not { Length: > 0 } id || DataBase<DataPlayers, DataPlayer>.Get(id) == null) return;
        var hit = ui.New(ModLocale.Pick("Профиль · ", "Profile · ") + entry.Nick, target.transform);
        ui.Place(hit, x, y, w, h);
        var image = ui.Dress(hit, 0xFFFFFF00, 0, 8);
        image.raycastTarget = true;
        Action open = () => ui.Call("Nav", "Player", id);
        ui.Call("GearKit", "Clickable", hit, image, open,
            (Action<bool>)(on => image.color = new Color(1, 1, 1, on ? .075f : 0)), clicks);
        CareerClicks.Bind(hit.GetComponent<Button>(), open);
    }

    private static GameObject Panel(Transform parent, string name, float x, float y, float w, float h, uint fill, float radius)
    {
        var panel = ui.New(name, parent);
        ui.Place(panel, x, y, w, h);
        ui.Dress(panel, fill, 0, radius).raycastTarget = false;
        return panel;
    }

    private static void Label(GameObject parent, string value, float size, uint color, float x, float y, float w, float h, bool bold = false)
    {
        var text = ui.Text(parent, "Label", "", size, bold, color, TextAlignmentOptions.MidlineLeft);
        text.richText = false;
        text.raycastTarget = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.text = value;
        ui.Place(text, x, y, w, h);
    }
}

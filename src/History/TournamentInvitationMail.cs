using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class TournamentInvitationMail
{
    private static EmSkinUi ui;
    private static GameObject card;
    private static Sprite singaporeMailCup;
    private static object logos;
    private static readonly List<(object Slot, Image Image)> portraits = new();
    private static bool embeddedActions;
    private static readonly List<IntPtr> clicks = new();
    private static bool showBench;
    private static string openTournament;
    private static IntPtr openEmail;

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        Hide();
        ui = bridge;
        var mail = ui.Type("MailRegInvite");
        patches.Patch(AccessTools.Method(mail, "Render"), prefix: Hook(nameof(Render)));
        patches.Patch(AccessTools.Method(mail, "Teardown"), postfix: Hook(nameof(Hide)));
        patches.Patch(AccessTools.Method(ui.Type("MailWelcome"), "Render"), prefix: Hook(nameof(Render)));
        patches.Patch(AccessTools.Method(ui.Type("MailFinal"), "Render"), postfix: Hook(nameof(Results)));
        patches.Patch(AccessTools.Method(ui.Type("InboxPage"), "Tick"), postfix: Hook(nameof(Images)));
        HarmonyMethod Hook(string name) => new(typeof(TournamentInvitationMail), name);
    }

    private static void Images()
    {
        if (card == null || !card.activeInHierarchy) return;
        if (ui.Static("InboxPage", "ShownEmail") is IntPtr selected && selected != openEmail) { Hide(); return; }
        if (logos != null) ui.CallOn(logos, "Tick", true);
        foreach (var portrait in portraits)
        {
            if (portrait.Image == null) continue;
            var source = EmSkinUi.Field<Sprite>(portrait.Slot, "Set");
            if (source != null) source = ui.Call("Smooth", "Src", source) as Sprite ?? source;
            bool ready = source != null && source.texture != null;
            // Use the full source, not a smoothed copy belonging to a destroyed
            // version of this mail card after the stand-in picker refresh.
            if (ready && portrait.Image.sprite != source) portrait.Image.sprite = source;
            portrait.Image.enabled = ready;
        }
        if (embeddedActions)
            foreach (string field in new[] { "_confirm", "_cancel" })
                if (ui.Static("InboxPage", field) is object action &&
                    EmSkinUi.Field<GameObject>(action, "Go") is GameObject go && go != null)
                    go.SetActive(false);
    }

    private static void Hide()
    {
        if (ui != null && clicks.Count != 0) ui.Forget(clicks);
        if (card != null)
        {
            card.SetActive(false);
            UnityEngine.Object.Destroy(card);
        }
        card = null;
        logos = null;
        portraits.Clear();
        embeddedActions = false;
        openTournament = null;
        openEmail = IntPtr.Zero;
        showBench = false;
    }

    private static bool Render(Transform __0, DataEmail __1, float __2, float __3, float __4, ref float __result)
    {
        try
        {
            var content = __1?.Content?.TryCast<TournamentRegistrationContent>();
            var tournament = TournamentRoster.ForMail(__1);
            if (!TournamentRoster.Applies(tournament))
            {
                Hide();
                return true;
            }
            var team = content?.ForAcademy == true ? GlobalValues.DataTeam?.GetAcademyTeam() : GlobalValues.DataTeam;
            if (team == null) return true;
            bool expanded = openEmail == __1.Pointer && openTournament == tournament.Id && showBench;
            ui.Call("MailRegInvite", "Hide");
            ui.Call("MailWelcome", "Hide");
            Hide();
            openTournament = tournament.Id;
            openEmail = __1.Pointer;
            showBench = expanded;
            __result = Draw(__0, __1, tournament, team, __2, __3, __4);
            return false;
        }
        catch (Exception e)
        {
            Hide();
            BetterPlugin.Instance.Log.LogWarning("[Better/Invitation] " + e.GetBaseException().Message);
            return true;
        }
    }

    private sealed record Result(TournamentRoster.Entry Lineup, string Mvp, int Prize);

    private static void Results(Transform __0, DataEmail __1, float __3, float __5, ref float __result)
    {
        try
        {
            var content = __1?.Content?.TryCast<TournamentFinalContent>();
            if (content == null) return;
            string id = content.Summary?.TournamentId ??
                (__1.Author?.Type == EmailAuthorType.Tournament ? __1.Author.AuthorId : null);
            if (string.IsNullOrEmpty(id)) return;
            var t = ChunkedStorage<DataTournaments, DataTournament>.Get(id);
            if (t?.Tier is not (TournamentType.T1 or TournamentType.Major)) return;
            var places = content.Places();
            var winner = places?.ToArray().FirstOrDefault(p => p != null && p.Place == 1);
            if (winner == null) return;
            var team = DataBase<DataTeams, DataTeam>.Get(winner.TeamId);
            if (team == null) return;
            DataMatch final = null;
            if (t.MatchIdList != null)
                foreach (string matchId in t.MatchIdList)
                {
                    var match = ResultRecovery.ReadMatch(matchId);
                    if (match != null && match.IsMatchOver &&
                        (match.Type & (TypeMatch.FINAL | TypeMatch.UB_GRAND_FINAL)) != 0 &&
                        match.WinnerId == team.Id && (final == null || match.Date.Ticks > final.Date.Ticks))
                        final = match;
                }
            var players = final == null ? Array.Empty<string>() : MajorStickerEligibility.Players(final, team.Id).Take(5).ToArray();
            string mvp = string.IsNullOrEmpty(t.MVPId) ? "" : DataBase<DataPlayers, DataPlayer>.Get(t.MVPId)?.Nick;
            Hide();
            openEmail = __1.Pointer;
            __result = Draw(__0, __1, t, team, __3, __result + 8, __5,
                new Result(new TournamentRoster.Entry(players, "", false), mvp, winner.Money));
        }
        catch (Exception ex)
        {
            Hide();
            BetterPlugin.Instance.Log.LogWarning("[Better/Results] " + ex.GetBaseException().Message);
        }
    }

    private static float Draw(Transform parent, DataEmail email, DataTournament tournament, DataTeam team, float x, float y,
        float width, Result result = null)
    {
        var entry = result?.Lineup ?? TournamentRoster.Get(tournament, team, email.Date.Ticks);
        bool editable = result == null && TournamentRoster.CanSelectStandIn(tournament);
        bool nativeAccept = result == null && CareerClicks.InboxAction("Confirm") != null;
        bool nativeDecline = result == null && CareerClicks.InboxAction("Cancel") != null;
        bool directDecision = result == null && !nativeAccept && team.Id == GlobalValues.TeamId && PendingDirectInvite(tournament);
        bool accept = nativeAccept || directDecision;
        embeddedActions = result == null && (accept || nativeDecline);
        bool decline = nativeDecline || directDecision;
        bool ru = (ui.Static("Tr", "Culture") as CultureInfo)?.TwoLetterISOLanguageName == "ru";
        string L(string russian, string english) => ru ? russian : english;
        uint accent = team.Id == GlobalValues.TeamId ? ui.Accent : (uint)ui.Call("Theme", "TeamColour", team.Id);
        uint ink = Mix(uint.MaxValue, accent, 0.37f);
        uint surface = ui.Colour("PanelBg");
        uint line = Mix(surface, accent, 0.45f);
        uint soft = ui.Colour("SoftText");
        bool expanded = editable && showBench;
        var players = expanded ? (team.GetAllPlayers()?.ToArray() ?? Array.Empty<DataPlayer>())
            .Where(p => p != null && !p.Retired && p.TeamId == team.Id)
            .OrderBy(p => TournamentRoster.OnBench(team, entry, p))
            .ThenBy(p => p.Nick, StringComparer.CurrentCultureIgnoreCase).ToArray() : Array.Empty<DataPlayer>();

        if (ui.Static("InboxPage", "BlockWidth") is float fullWidth && fullWidth > width)
            width = fullWidth;
        const float padding = 24f;
        const float gap = 10f;
        float inner = width - 2 * padding;
        int columns = inner >= 600 ? 5 : inner >= 390 ? 3 : 2;
        float tileWidth = (inner - gap * (columns - 1)) / columns;
        float portraitWidth = Math.Clamp(tileWidth - 16, 54f, 168f);
        float portraitHeight = portraitWidth * 1.08f;
        float tileHeight = portraitHeight + 45;
        int rosterRows = Math.Max(1, (entry.Players.Length + columns - 1) / columns);
        float actionHeight = accept || decline ? 62f : 0f;
        const float leadHeight = 182f;
        float factsHeight = inner >= 650 ? 262f : 208f;
        float baseHeight = leadHeight + rosterRows * (tileHeight + gap) + 14 + actionHeight + factsHeight + 16 + 84;
        float viewportHeight = parent.parent.TryCast<RectTransform>()?.rect.height ?? 0f;
        float extra = Math.Max(0f, viewportHeight - y - 44 - baseHeight);
        float bannerExtra = extra * .55f;
        float factsExtra = extra - bannerExtra;
        float playersY = leadHeight + bannerExtra;
        float actionY = playersY + rosterRows * (tileHeight + gap) + 14;
        float factsY = actionY + actionHeight;
        factsHeight += factsExtra;
        float selectorY = factsY + factsHeight + 16;
        int optionColumns = inner >= 660 ? 2 : 1;
        int optionRows = (players.Length + optionColumns - 1) / optionColumns;
        const float rowHeight = 52f;
        float height = selectorY + 84 + (expanded ? 64 + optionRows * (rowHeight + gap) : 0);

        card = Panel(parent, "BetterTournamentInvitation", x, y, width, height, Mix(surface, accent, .09f), line, 15);
        logos = Activator.CreateInstance(ui.Type("LogoKit"), nonPublic: true);
        Panel(card.transform, "TeamBanner", padding, padding, inner, 112 + bannerExtra, Mix(surface, accent, .39f), line, 11);
        float bannerY = padding + bannerExtra * .5f;
        float badgeSize = inner >= 650f ? 94f : 74f;
        float badgeY = bannerY + (112 - badgeSize) / 2;
        Panel(card.transform, "EventBadge", padding + 12, badgeY, badgeSize, badgeSize, Mix(surface, accent, .16f), line, 10);
        var eventLogo = ImageSlot("EventLogo", ImageLoaderType.TOURNAMENT, tournament.Id, padding + 20, badgeY + 8, badgeSize - 16, badgeSize - 16);
        if (!string.IsNullOrEmpty(tournament.LogoKey) && EmSkinUi.Field(eventLogo, "Loader") is ImageLoader loader
            && EmSkinUi.Field<Image>(eventLogo, "Img").sprite == null)
            loader.InitTournamentByLogoKey(tournament.LogoKey);
        ImageSlot("ClubLogo", ImageLoaderType.TEAM, team.Id, width - padding - badgeSize - 12,
            badgeY, badgeSize, badgeSize);
        float titleX = padding + badgeSize + 20;
        float titleWidth = inner - 2 * (badgeSize + 20);
        Text("Tournament", tournament.Name, inner >= 650 ? 36f : 25f, true, uint.MaxValue,
            titleX, bannerY + 18, titleWidth, 48, TextAlignmentOptions.Center);
        Text("Club", team.Name, 16, true, ink, titleX, bannerY + 70, titleWidth, 26, TextAlignmentOptions.Center);
        bool locked = tournament.Tier == TournamentType.Major && entry.Players.Length == 5;
        Text("Roster", result != null ? L("ПОБЕДНЫЙ СОСТАВ", "WINNING ROSTER") : locked ? L("СОСТАВ МАЖОРА ЗАФИКСИРОВАН", "MAJOR ROSTER LOCKED")
            : L("ЗАЯВЛЕННЫЙ СОСТАВ", "REGISTERED ROSTER"), 14, true, ink, padding, playersY - 34, inner * .6f, 24);
        if (entry.FromMatches)
            Text("RosterSource", L("Последние 5 серий", "Last 5 series"), 13, false, soft,
                padding + inner * .56f, playersY - 34, inner * .44f, 24, TextAlignmentOptions.MidlineRight);

        for (int i = 0; i < entry.Players.Length; i++)
        {
            string id = entry.Players[i];
            float px = padding + (i % columns) * (tileWidth + gap);
            float py = playersY + (i / columns) * (tileHeight + gap);
            var tile = Panel(card.transform, "RosterPlayer" + i, px, py, tileWidth, tileHeight,
                Mix(surface, accent, .19f), line, 10);
            var portrait = ui.Call("Look", "NewPhoto", tile.transform, "Portrait", logos);
            ui.Place(EmSkinUi.Field<GameObject>(portrait, "Go"), (tileWidth - portraitWidth) / 2f, 7, portraitWidth, portraitHeight);
            EmSkinUi.Set(portrait, "Size", portraitHeight);
            // Cached portraits are rasterized immediately by LogoKit/Smooth.
            // Give them their final dimensions before assigning the source.
            ui.Call("Look", "SetPhoto", portrait, logos, id, accent, team.Id);
            var image = EmSkinUi.Field<Image>(EmSkinUi.Field(portrait, "Pic"), "Img");
            portraits.Add((EmSkinUi.Field(portrait, "Pic"), image));
            ui.Call("Look", "FramePhoto", image, portraitWidth, EmSkinUi.Field<bool>(portrait, "Face"), portraitHeight);
            Label(tile, "Nick", DataBase<DataPlayers, DataPlayer>.Get(id)?.Nick ?? id, 19, true,
                uint.MaxValue, 4, portraitHeight + 10, tileWidth - 8, 29, TextAlignmentOptions.Center);
        }

        string location = tournament.IsLan
            ? string.Join(", ", new[] { tournament.City, tournament.Country }
                .Where(part => !string.IsNullOrWhiteSpace(part) && part != "-").Distinct(StringComparer.OrdinalIgnoreCase))
            : L("Онлайн", "Online");
        if (string.IsNullOrEmpty(location)) location = "LAN";
        var culture = ru ? CultureInfo.GetCultureInfo("ru-RU") : CultureInfo.InvariantCulture;
        string dates = new DateTime(tournament.DateStart.Ticks).ToString("d MMM", culture) + " – " +
            new DateTime(tournament.DateEnd.Ticks).ToString("d MMM yyyy", culture);
        if (accept || decline)
        {
            float declineWidth = accept && decline ? Math.Clamp(inner * .25f, 136f, 220f) : inner;
            if (accept)
                Button("AcceptInvitation", L("Принять приглашение", "Accept invitation"), padding, actionY,
                    decline ? inner - declineWidth - gap : inner, 46, true, () => Decide(true));
            if (decline)
            {
                var reject = Button("DeclineInvitation", L("Отклонить", "Decline"), width - padding - declineWidth,
                    actionY, declineWidth, 46, false, () => Decide(false));
                ui.Call("GearKit", "Outline", reject, 9f);
            }
        }

        Panel(card.transform, "TournamentFacts", padding, factsY, inner, factsHeight, Mix(surface, accent, .13f), line, 10);
        float venueWidth = inner * .34f;
        var trophySprite = MailCup(tournament);
        bool hasTrophy = trophySprite != null && trophySprite.texture != null;
        float cupWidth = hasTrophy ? inner * .22f : 0;
        float cupX = padding + inner - cupWidth;
        float prizeX = padding + venueWidth;
        float prizeWidth = cupX - prizeX;
        const float inset = 12f;
        Panel(card.transform, "VenuePanel", padding + inset, factsY + inset, venueWidth - 2 * inset,
            factsHeight - 2 * inset, Mix(surface, accent, .22f), line, 8);
        Text("VenueHeading", L("МЕСТО ПРОВЕДЕНИЯ", "VENUE"), inner >= 650 ? 17 : 12, true,
            ink, padding + 20, factsY + 27, venueWidth - 40, 30, TextAlignmentOptions.Center);
        bool flag = tournament.IsLan && !string.IsNullOrWhiteSpace(tournament.Country) && tournament.Country != "-";
        if (flag)
            ImageSlot("Country", ImageLoaderType.FLAG, tournament.Country,
                padding + (venueWidth - 48) / 2, factsY + factsHeight * .36f, 48, 32);
        float venueY = factsY + factsHeight * (flag ? .49f : .34f);
        var venue = Text("Venue", location, inner >= 650 ? 30 : 19, true, uint.MaxValue,
            padding + 20, venueY, venueWidth - 40, 57, TextAlignmentOptions.Center);
        FitSingleLine(venue, venueWidth - 40);
        var dateLabel = Text("Dates", dates, inner >= 650 ? 18 : 13, false, soft, padding + 20,
            factsY + factsHeight - 58, venueWidth - 40, 30, TextAlignmentOptions.Center);
        FitSingleLine(dateLabel, venueWidth - 40);

        const float prizeHeadingHeight = 32f;
        float amountHeight = factsHeight * .48f;
        float prizeY = factsY + (factsHeight - prizeHeadingHeight - amountHeight) / 2;
        Text("PrizeHeading", result == null ? L("ПРИЗОВОЙ ФОНД", "PRIZE POOL") : L("ПРИЗ ЗА 1-Е МЕСТО", "FIRST PLACE PRIZE"), inner >= 650 ? 20 : 13, true,
            ink, prizeX, prizeY, prizeWidth, prizeHeadingHeight, TextAlignmentOptions.Center);
        var amount = Text("Prize", "$" + (result?.Prize ?? tournament.PrizeFund).ToString("N0", culture), inner >= 900 ? 86 : inner >= 650 ? 70 : 43,
            true, uint.MaxValue, prizeX + 10, prizeY + prizeHeadingHeight, prizeWidth - 20, amountHeight, TextAlignmentOptions.Center);
        FitSingleLine(amount, prizeWidth - 20);
        if (hasTrophy)
        {
            var trophy = ui.New("Trophy", card.transform);
            ui.Place(trophy, cupX + inset, factsY + inset, cupWidth - 2 * inset, factsHeight - 2 * inset);
            var cup = (Image)ui.Call("UiKit", "AddImage", trophy, trophySprite, uint.MaxValue);
            cup.preserveAspect = true;
            cup.raycastTarget = false;
        }

        if (result != null)
        {
            if (!string.IsNullOrEmpty(result.Mvp))
            {
                Panel(card.transform, "MvpPanel", padding, selectorY, inner, 64, Mix(surface, accent, .22f), line, 10);
                Text("Mvp", "MVP   " + result.Mvp, 24, true, uint.MaxValue,
                    padding + 16, selectorY + 4, inner - 32, 56, TextAlignmentOptions.Center);
            }
            return y + height + 12;
        }

        var selected = string.IsNullOrEmpty(entry.StandIn) ? null : DataBase<DataPlayers, DataPlayer>.Get(entry.StandIn);
        if (editable && !TournamentRoster.OnBench(team, entry, selected) &&
            !(selected?.Id == entry.StandIn && !string.IsNullOrEmpty(entry.Replaces) && team.MainSquad?.Contains(selected.Id) == true)) selected = null;
        string noStandIn = L("Без стенд-ина", "No stand-in");
        string replaces = string.IsNullOrEmpty(entry.Replaces) ? null : DataBase<DataPlayers, DataPlayer>.Get(entry.Replaces)?.Nick;
        Panel(card.transform, "StandInPanel", padding, selectorY, inner, height - selectorY - 18,
            Mix(surface, accent, .14f), line, 10);
        Text("StandInHeading", L("СТЕНД-ИН", "STAND-IN"), 12, true, ink, padding + 16, selectorY + 8, inner - 185, 20);
        Text("SelectedStandIn", selected == null ? noStandIn : selected.Nick +
            (string.IsNullOrEmpty(replaces) ? "" : " → " + replaces), 18, true, uint.MaxValue,
            padding + 16, selectorY + 29, inner - 185, 28);
        if (editable)
        {
            Button("StandIn", expanded ? L("Свернуть", "Collapse") : L("Выбрать", "Choose"),
                width - padding - 149, selectorY + 16, 133, 34, true,
                () => { showBench = !showBench; ui.Call("InboxPage", "Pane", true); });
        }

        if (expanded)
        {
            DrawOption("NoStandIn", noStandIn, selected == null ? L("Выбрано", "Selected") : "",
                padding + 16, selectorY + 70, inner - 32, true, selected == null, "");
            float optionWidth = (inner - 32f - gap * (optionColumns - 1)) / optionColumns;
            for (int i = 0; i < players.Length; i++)
            {
                var player = players[i];
                bool available = TournamentRoster.OnBench(team, entry, player);
                bool chosen = selected?.Id == player.Id;
                DrawOption("StandInPlayer" + i, player.Nick, !available ? L("В основном ростере", "In the starting roster")
                    : chosen ? L("Выбран", "Selected") : L("Резерв", "Bench"),
                    padding + 16 + i % optionColumns * (optionWidth + gap),
                    selectorY + 70 + (1 + i / optionColumns) * (rowHeight + gap), optionWidth,
                    available, chosen, player.Id);
            }
        }

        return y + height + 12;

        void Decide(bool yes)
        {
            if (ui.Static("InboxPage", "ShownEmail") is not IntPtr shown || shown != email.Pointer) return;
            if (yes ? nativeAccept : nativeDecline)
                CareerClicks.PressInboxAction(yes ? "Confirm" : "Cancel");
            else if (directDecision && PendingDirectInvite(tournament))
                ui.Call("Invites", "Answer", tournament, yes);
            ui.Call("InboxPage", "Pane", true);
        }

        void DrawOption(string name, string label, string status, float left, float top, float w,
            bool available, bool chosen, string id)
        {
            var row = Panel(card.transform, name, left, top, w, rowHeight,
                Mix(surface, accent, chosen ? .35f : available ? .19f : .07f), chosen ? ink : line, 8);
            Label(row, "Player", label, 15, true, available ? uint.MaxValue : soft,
                12, 4, w - (available ? 113 : 24), 24);
            Label(row, "Status", status, 12, false, chosen ? ink : soft,
                12, 26, w - (available ? 113 : 24), 19);
            if (!available && selected != null && entry.Players.Contains(id))
                Button(name + "Replace", id == entry.Replaces ? L("Отменить", "Clear") : L("Заменить", "Replace"),
                    left + w - 103, top + 9, 91, 34, false, () => Replace(id));
            else if (available)
                Button(name + "Select", chosen ? L("Готово", "Done") : L("Выбрать", "Choose"),
                    left + w - 100, top + 9, 88, 34, false, () => Choose(id));
        }

        void Choose(string id)
        {
            if (!TournamentRoster.CanSelectStandIn(tournament)) return;
            var latest = TournamentRoster.Get(tournament, team, email.Date.Ticks);
            if (!string.IsNullOrEmpty(latest.Replaces) && team.MainSquad?.Contains(latest.StandIn) == true) return;
            if (id.Length != 0 && !TournamentRoster.OnBench(team, latest, DataBase<DataPlayers, DataPlayer>.Get(id))) return;
            TournamentRoster.Save(tournament, team, latest with { StandIn = id, Replaces = "" });
            showBench = id.Length > 0;
            ui.Call("InboxPage", "Pane", true);
        }

        void Replace(string id)
        {
            if (!TournamentRoster.CanSelectStandIn(tournament)) return;
            var latest = TournamentRoster.Get(tournament, team, email.Date.Ticks);
            if (string.IsNullOrEmpty(latest.StandIn) || !latest.Players.Contains(id)) return;
            TournamentRoster.Save(tournament, team, latest with { Replaces = latest.Replaces == id ? "" : id });
            showBench = false;
            ui.Call("InboxPage", "Pane", true);
        }
    }

    private static Sprite MailCup(DataTournament tournament)
    {
        var sprite = ui.Call("Trophies", "For", tournament) as Sprite;
        if (!MvpCups.Singapore(tournament.Name) || sprite == null || sprite.texture == null ||
            sprite.texture.width != 1280 || sprite.texture.height != 1280)
            return sprite;
        if (singaporeMailCup == null || singaporeMailCup.texture != sprite.texture)
        {
            // Tight bounds of the supplied trophy artwork in Unity's bottom-up coordinates.
            singaporeMailCup = Sprite.Create(sprite.texture, new Rect(378, 63, 514, 1176), new Vector2(.5f, .5f));
        }
        return singaporeMailCup;
    }

    private static void FitSingleLine(TMP_Text text, float width)
    {
        text.enableAutoSizing = false;
        float preferred = text.GetPreferredValues(text.text).x;
        float size = preferred > width - 5 ? text.fontSize * (width - 5) / preferred : text.fontSize;
        ui.Call("Fonts", "SetSize", text, size);
    }

    private static bool PendingDirectInvite(DataTournament tournament)
    {
        object[] args = { tournament, "", "" };
        return AccessTools.Method(ui.Type("Invites"), "Panel").Invoke(null, args) is true && args[2] is "answer";
    }

    private static uint Mix(uint first, uint second, float amount) =>
        (uint)ui.Call("ButtonSkin", "Mix", first, second, amount);

    private static GameObject Panel(Transform parent, string name, float x, float y, float w, float h,
        uint fill, uint border, float radius)
    {
        var panel = ui.New(name, parent);
        ui.Place(panel, x, y, w, h);
        ui.Dress(panel, fill, border, radius).raycastTarget = false;
        return panel;
    }

    private static object ImageSlot(string name, ImageLoaderType type, string id, float x, float y, float w, float h)
    {
        var slot = ui.CallOn(logos, "New", card.transform, name, type);
        ui.Place(EmSkinUi.Field<Image>(slot, "Img").gameObject, x, y, w, h);
        ui.CallOn(logos, "Set", slot, id);
        return slot;
    }

    private static TMP_Text Text(string name, string value, float size, bool bold, uint colour, float x, float y, float w, float h,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft) =>
        Label(card, name, value, size, bold, colour, x, y, w, h, align);

    private static TMP_Text Label(GameObject parent, string name, string value, float size, bool bold, uint colour,
        float x, float y, float w, float h, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        var text = ui.Text(parent, name, "", size, bold, colour, align);
        text.raycastTarget = false;
        text.richText = false;
        text.text = value;
        text.overflowMode = TextOverflowModes.Ellipsis;
        ui.Place(text, x, y, w, h);
        return text;
    }

    private static object Button(string name, string label, float x, float y, float width, float height, bool primary, Action action)
    {
        var entry = ui.Call("GearKit", "Button", card.transform, name, label, 13f, primary, action, clicks);
        ui.Call("GearKit", "PlaceButton", entry, x, y, width, height);
        CareerClicks.Bind(EmSkinUi.Field<GameObject>(entry, "Go").GetComponent<Button>(), action);
        return entry;
    }
}

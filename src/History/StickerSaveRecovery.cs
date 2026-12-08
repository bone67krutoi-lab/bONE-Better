using System;
using System.Globalization;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;

namespace IamgriBetter.History;

internal static class StickerSaveRecovery
{
    private const string LegacyMarker = "[Sticker payout / Выплата за наклейки]";
    private const string ReferenceTag = "<link=\"better-sticker:";
    private static Func<EmailView> currentView;
    private static string preparedSlot;
    private static IntPtr preparedListPtr;
    private static int preparedCount;

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        var inbox = ui.Type("InboxPage");
        var view = AccessTools.PropertyGetter(inbox, "View").CreateDelegate<Func<Transform>>();
        currentView = () => view()?.GetComponent<EmailView>();
        patches.Patch(AccessTools.Method(inbox, "Pane"),
            prefix: new HarmonyMethod(typeof(StickerSaveRecovery), nameof(BeginDraw)),
            finalizer: new HarmonyMethod(typeof(StickerSaveRecovery), nameof(EndDraw)));
        patches.Patch(AccessTools.Method(typeof(DataEmails), "Add"),
            prefix: new HarmonyMethod(typeof(StickerSaveRecovery), nameof(StoreReference)));
    }

    internal static void PrepareExisting()
    {
        var emails = DataEmails.Emails;
        if (emails == null) return;
        string slot = SlotController.CurrentSlot ?? "";
        if (preparedSlot != slot || preparedListPtr != emails.Pointer || emails.Count < preparedCount)
        {
            preparedSlot = slot;
            preparedListPtr = emails.Pointer;
            preparedCount = 0;
        }
        int total = emails.Count;
        for (int i = preparedCount; i < total; i++) StoreReference(emails[i]);
        preparedCount = total;
    }

    // The full payout lives on the team. Persist only its identity and the reason
    // for the letter so the native serializer never traverses a duplicate payout.
    private static void StoreReference(DataEmail __0)
    {
        if (__0?.Content?.TryCast<StickerMoneyContent>() is not { } content) return;
        var payout = content.Payout;
        if (payout == null || string.IsNullOrEmpty(payout.TeamId) || string.IsNullOrEmpty(payout.TournamentId)) return;
        var after = __0.BodyAfterContent ?? "";
        if (!after.Contains(ReferenceTag, StringComparison.Ordinal))
            __0.WithBodyAfterContent(after + ReferenceTag + (int)content.Reason + "|" +
                Uri.EscapeDataString(payout.TeamId) + "|" + Uri.EscapeDataString(payout.TournamentId) + "\"></link>");
        __0.Content = null;
    }

    private static bool IsStored(DataEmail email) => email != null && email.Content == null &&
        (email.BodyAfterContent?.Contains(ReferenceTag, StringComparison.Ordinal) == true ||
         email.BodyBeforeContent?.Contains(LegacyMarker, StringComparison.Ordinal) == true);

    private static StickerPayout FindPayout(DataEmail email, out StickerLetterReason reason)
    {
        reason = StickerLetterReason.Launch;
        string after = email.BodyAfterContent ?? "";
        int start = after.IndexOf(ReferenceTag, StringComparison.Ordinal);
        if (start >= 0)
        {
            start += ReferenceTag.Length;
            int end = after.IndexOf('"', start);
            if (end < 0) return null;
            var parts = after[start..end].Split('|');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int kind) || kind < 0 || kind > 2) return null;
            reason = (StickerLetterReason)kind;
            var team = DataBase<DataTeams, DataTeam>.Get(Uri.UnescapeDataString(parts[1]));
            string tournament = Uri.UnescapeDataString(parts[2]);
            var payouts = team?.StickerPayouts;
            for (int i = 0; payouts != null && i < payouts.Count; i++)
            {
                var payout = payouts[i];
                if (payout != null && payout.TournamentId == tournament) return payout;
            }
            return null;
        }

        string before = email.BodyBeforeContent ?? "";
        int marker = before.IndexOf(LegacyMarker, StringComparison.Ordinal);
        if (marker < 0) return null;
        var lines = before[(marker + LegacyMarker.Length)..].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 3) return null;
        var oldPayouts = GlobalValues.DataTeam?.StickerPayouts;
        StickerPayout match = null;
        for (int i = 0; oldPayouts != null && i < oldPayouts.Count; i++)
        {
            var payout = oldPayouts[i];
            if (payout == null || !string.Equals(payout.TournamentName, lines[0], StringComparison.Ordinal)) continue;
            if (DateTime.TryParse(lines[1], CultureInfo.CurrentCulture, DateTimeStyles.None, out var paid) &&
                new DateTime(payout.PaidDate.Ticks).Date != paid.Date) continue;
            if (match != null) return null;
            match = payout;
        }
        return match;
    }

    private static void BeginDraw(out DataEmail __state)
    {
        __state = null;
        var email = currentView()?._email;
        if (!IsStored(email)) return;
        var payout = FindPayout(email, out var reason);
        if (payout == null) return;
        email.Content = new StickerMoneyContent(payout, reason);
        __state = email;
    }

    private static void EndDraw(DataEmail __state)
    {
        if (__state != null) __state.Content = null;
    }
}

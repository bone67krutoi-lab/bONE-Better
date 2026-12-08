using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class CoreInvitationTransfer
{
    private static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        patches.Patch(AccessTools.Method(ui.Type("CoreBuyout"), "Move"),
            postfix: new HarmonyMethod(typeof(CoreInvitationTransfer), nameof(AfterMove)));
    }

    private static void AfterMove() => Reconcile();
    internal static void Reconcile()
    {
        var buyer = GlobalValues.DataTeam;
        if (buyer == null || GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot)
            || ui.Static("Invites", "_recs") is not IDictionary records) return;
        var emails = DataEmails.Emails;
        if (emails == null) return;
        var today = new DateTime(GlobalValues.CurrentDate.Date.Ticks);
        bool changed = false;
        for (int i = emails.Count - 1; i >= 0; i--)
        {
            var note = ui.Call("CoreBuyout", "Read", emails[i]);
            if (note == null || EmSkinUi.Field<string>(note, "Kind") != "d") continue;
            string seller = EmSkinUi.Field<string>(note, "Seller");
            if (string.IsNullOrEmpty(seller) || seller == buyer.Id
                || EmSkinUi.Field(note, "Ids") is not IEnumerable ids) continue;
            int core = ids.Cast<string>().Count(id => DataBase<DataPlayers, DataPlayer>.Get(id) is { } player
                && !player.Retired && player.TeamId == buyer.Id && buyer.MainSquad?.Contains(id) == true);
            if (core < 3 || ui.Call("Invites", "Events") is not IEnumerable events) continue;
            foreach (var ev in events)
            {
                string id = EmSkinUi.Field<string>(ev, "Id");
                var tournament = EmSkinUi.Field<DataTournament>(ev, "T");
                if (id == null || tournament == null || tournament.State != TournamentState.Upcoming
                    || today >= (DateTime)ui.Call("Invites", "EntryDay", ev)
                    || records[id] is not object record || EmSkinUi.Field<bool>(record, "Closed")
                    || EmSkinUi.Field(record, "St") is not IDictionary states
                    || states[seller] is not char state || state is not ('A' or 'P')
                    || states.Contains(buyer.Id)) continue;
                // Exchange one existing invitation. Keep capacity and the buyer's
                // previous answers intact; never rewrite a running tournament.
                ui.Call("Invites", "Add", today, id, seller, 'X');
                ui.Call("Invites", "Add", today, id, buyer.Id, 'P');
                if (EmSkinUi.Field(record, "Stage") is IDictionary stages && stages[seller] is int stage
                    && stage is >= 1 and <= 3)
                    ui.Call("Invites", "Add", today, id, buyer.Id, (char)('0' + stage));
                changed = true;
                BetterPlugin.Instance.Log.LogInfo("[Better/Core invites] Pending invitation transferred with purchased core: "
                    + seller + " -> " + buyer.Id + " / " + tournament.Name);
            }
        }
        if (changed) TournamentBulletins.RecoverInvitations(today);
    }
}


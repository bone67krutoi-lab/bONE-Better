using System;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class CoreBuyoutRecovery
{
    private static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        patches.Patch(AccessTools.Method(ui.Type("CoreBuyout"),"Confirm"),postfix:new HarmonyMethod(typeof(CoreBuyoutRecovery),nameof(Confirmed)));
        patches.Patch(AccessTools.Method(ui.Type("MailCoreBuy"),"Render"),postfix:new HarmonyMethod(typeof(CoreBuyoutRecovery),nameof(Confirmed)));
    }
    private static void Confirmed() => Tick();
    internal static void Tick()
    {
        if(ui==null || GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot) ||
            ui.Static("CoreBuyout","_slot") as string!=SlotController.CurrentSlot) return;
        var bid=ui.Static("CoreBuyout","_bid");
        if(bid==null || EmSkinUi.Field(bid,"State") as string!="moving") return;
        string key=EmSkinUi.Field(bid,"Key") as string;
        if(string.IsNullOrEmpty(key) || DataEmails.Emails==null) return;
        // Confirmed deferred moves remain queued. Only their own answered mail
        // stops being mandatory; unrelated offers and decisions stay active.
        var emails=DataEmails.Emails;
        for(int i=emails.Count-1;i>=0;i--)
        {
            var email=emails[i];
            if(email==null || !email.IsActive) continue;
            var note=ui.Call("CoreBuyout","Read",email);
            if(note==null || EmSkinUi.Field(note,"Key") as string!=key || EmSkinUi.Field(note,"Kind") as string!="y") continue;
            DataEmails.Deactivate(email);
            BetterPlugin.Instance.Log.LogInfo("[Better/CoreBuyout] Confirmed deferred deal: mandatory mail cleared; transfer still waits for seller's event.");
        }
    }
}

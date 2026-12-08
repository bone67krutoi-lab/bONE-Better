using System;
using System.Collections;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

// Clears stuck phantom Email tasks on Continue and surfaces active emails hidden
// on later pages, filtered search queries, or Outbox/All tabs in EMSkin InboxPage.
internal static class InboxTaskRecovery
{
    private static EmSkinUi ui;
    private static DataEmail pendingFocusEmail;
    private static bool enteredInbox;
    private static bool surfacedThisVisit;

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        pendingFocusEmail = null;
        enteredInbox = false;
        surfacedThisVisit = false;
        patches.Patch(AccessTools.Method(bridge.Type("DayTasks"), "GoToFirst"),
            prefix: new HarmonyMethod(typeof(InboxTaskRecovery), nameof(BeforeGoToFirstTask)));
        patches.Patch(AccessTools.Method(bridge.Type("InboxPage"), "Tick"),
            postfix: new HarmonyMethod(typeof(InboxTaskRecovery), nameof(AfterInboxTick)));
        patches.Patch(AccessTools.Method(bridge.Type("DayTasks"), "Tick"),
            postfix: new HarmonyMethod(typeof(InboxTaskRecovery), nameof(AfterDayTasksTick)));
    }

    private static bool BeforeGoToFirstTask(ref bool __result)
    {
        try
        {
            if (!IsEmailTaskFirst(out var vc)) return true;
            var active = FindBlockingEmail();
            if (active == null)
            {
                ResyncEmailTask(vc);
                if (!IsEmailTaskFirst(out _))
                {
                    __result = false;
                    return false;
                }
            }
            else
            {
                pendingFocusEmail = active;
                surfacedThisVisit = false;
            }
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inbox] Pre-task check: " + ex.Message);
        }
        return true;
    }

    private static void AfterDayTasksTick()
    {
        if (Time.frameCount % 20 != 0) return;
        try
        {
            if (CalendarController.IsDayBeingComputed || CalendarController.Instance?.IsDayInProgress == true) return;
            if (!IsEmailTaskFirst(out var vc)) return;
            if (FindBlockingEmail() == null)
                ResyncEmailTask(vc);
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inbox] Task sync: " + ex.Message);
        }
    }

    private static void AfterInboxTick()
    {
        if (ui == null) return;
        bool active = ui.Static("InboxPage", "Active") is true;
        if (!active)
        {
            enteredInbox = false;
            surfacedThisVisit = false;
            return;
        }

        if (enteredInbox && surfacedThisVisit) return;
        enteredInbox = true;

        try
        {
            int needCount = ui.Static("InboxPage", "_needCount") is int count ? count : 0;
            if (pendingFocusEmail == null && (needCount > 0 || !IsEmailTaskActive()))
            {
                surfacedThisVisit = true;
                return;
            }

            var target = pendingFocusEmail ?? FindBlockingEmail();
            pendingFocusEmail = null;
            if (target == null)
            {
                if (IsEmailTaskActive() && ui.Static("DayTasks", "_vc") is DayTaskVC vc)
                    ResyncEmailTask(vc);
                surfacedThisVisit = true;
                return;
            }

            var win = ui.Static("InboxPage", "_win") as InboxWindow;
            if (win == null) return;

            if (RowVisibleInInboxPage(target))
            {
                if (ui.Static("InboxPage", "ShownEmail") is not IntPtr shown || shown == IntPtr.Zero)
                    OpenEmail(win, target);
                surfacedThisVisit = true;
                return;
            }

            ClearSearch(win);

            if (!target.IsIncoming || !ContainsEmail(win._visible, target))
            {
                var allTab = win.transform.Find("Top Menu/All");
                if (allTab != null) ui.Call("InboxPage", "Press", allTab);
            }

            if (ContainsEmail(win._visible, target))
            {
                OpenEmail(win, target);
                surfacedThisVisit = true;
            }
            else if (win.ShowPageOf(target) != null)
            {
                OpenEmail(win, target);
                surfacedThisVisit = true;
            }
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inbox] Surface blocking email: " + ex.Message);
            surfacedThisVisit = true;
        }
    }

    private static void OpenEmail(InboxWindow win, DataEmail target)
    {
        win.ShowPageOf(target);
        win.ClickEmail(target);
        AccessTools.Field(ui.Type("InboxPage"), "_listSig")?.SetValue(null, "");
        ui.Call("InboxPage", "List", true);
        ui.Call("InboxPage", "Pane", true);
        ui.Call("InboxPage", "FitFooter");
    }

    private static void ClearSearch(InboxWindow win)
    {
        if (ui.Static("InboxPage", "_search") is TMP_InputField search && !string.IsNullOrEmpty(search.text))
            search.text = "";
        AccessTools.Field(ui.Type("InboxPage"), "_pushed")?.SetValue(null, "");
        var nativeInput = win.transform.Find("Top Menu/QuickSearch/GameObject/QS Input")?.GetComponent<TMP_InputField>();
        if (nativeInput != null && !string.IsNullOrEmpty(nativeInput.text))
        {
            nativeInput.text = "";
            win.OnSearchChanged();
        }
    }

    private static bool RowVisibleInInboxPage(DataEmail target)
    {
        if (ui.Static("InboxPage", "_rows") is not IList rows) return false;
        IntPtr targetPtr = target.Pointer;
        foreach (var row in rows)
        {
            if (row == null) continue;
            var emailRow = EmSkinUi.Field(row, "Game") as EmailRow;
            if (emailRow == null || !emailRow.gameObject.activeSelf || emailRow._email == null) continue;
            if (emailRow._email.Pointer == targetPtr) return true;
        }
        return false;
    }

    private static bool ContainsEmail(Il2CppSystem.Collections.Generic.List<DataEmail> list, DataEmail target)
    {
        if (list == null || target == null) return false;
        IntPtr ptr = target.Pointer;
        for (int i = 0; i < list.Count; i++)
        {
            var item = list[i];
            if (item != null && item.Pointer == ptr) return true;
        }
        return false;
    }

    private static bool IsEmailTaskFirst(out DayTaskVC vc)
    {
        vc = ui?.Static("DayTasks", "_vc") as DayTaskVC;
        if (vc == null) return false;
        var emailView = vc._emailTaskView;
        return emailView != null && emailView.gameObject.activeInHierarchy;
    }

    private static bool IsEmailTaskActive() => IsEmailTaskFirst(out _);

    private static DataEmail FindBlockingEmail()
    {
        var active = DataEmails.GetActive();
        if (active != null) return active;
        var emails = DataEmails.Emails;
        if (emails == null) return null;
        for (int i = emails.Count - 1; i >= 0; i--)
        {
            var e = emails[i];
            if (e != null && e.IsActive) return e;
        }
        return null;
    }

    private static void ResyncEmailTask(DayTaskVC vc)
    {
        if (vc == null) return;
        vc.OnEmailMessage();
        vc.CheckContinueButtonState();
        CalendarController.Instance?.CheckForEvents();
    }
}

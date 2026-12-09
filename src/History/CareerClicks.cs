using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IamgriGrandSlam;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class CareerClicks
{
    private static EmSkinUi ui;
    private static readonly Dictionary<IntPtr, Button> bound = new();
    private static Button inboxConfirm, inboxCancel;
    private static int nextPrune=512;
    private static readonly Queue<(Button Button, Action Action)> pending = new();

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        bound.Clear();
        inboxConfirm = inboxCancel = null;
        pending.Clear();
        nextPrune = 512;
        var hook = new HarmonyMethod(typeof(CareerClicks), nameof(SkinClick));
        patches.Patch(AccessTools.Method(ui.Type("UiClicks"), "ClickPost"), prefix: hook);
        patches.Patch(AccessTools.Method(ui.Type("Look"), "NewTabs"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(NewTabs)));
        patches.Patch(AccessTools.Method(ui.Type("InboxPage"), "Tabs"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(InboxTabs)));
        patches.Patch(AccessTools.Method(ui.Type("InboxPage"), "BuildPane"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(InboxButtons)));
        patches.Patch(AccessTools.Method(ui.Type("TalkPage"), "NewAnswer"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(TalkAnswerButton)));
        patches.Patch(AccessTools.Method(ui.Type("TalkPage"), "Press"),
            prefix: new HarmonyMethod(typeof(CareerClicks), nameof(PressTalkAnswer)));
        patches.Patch(AccessTools.Method(ui.Type("TournamentOverviewPage"), "Build"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(InvitationButtons)));
        patches.Patch(AccessTools.Method(ui.Type("PreMatch"), "Build"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(PreMatchButtons)));
        foreach (var method in new[] { "Build", "Fill" })
            patches.Patch(AccessTools.Method(ui.Type("TrainingPage"), method),
                postfix: new HarmonyMethod(typeof(CareerClicks), nameof(TrainingButtons)));
        patches.Patch(AccessTools.Method(ui.Type("ClubPage"), "Build"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(ClubPlayers)));
        patches.Patch(AccessTools.Method(ui.Type("ClubPage"), "FillRoster"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(ClubRoster)));
        patches.Patch(AccessTools.Method(ui.Type("Sidebar"), "NewItem"),
            postfix: new HarmonyMethod(typeof(CareerClicks), nameof(SidebarItem)));
    }

    private static void SidebarItem(object __result)
    {
        if (__result == null || EmSkinUi.Field<GameObject>(__result, "Go") is not { } entry || entry == null) return;
        Bind(entry.GetComponent<Button>(), () => ui.Call("Sidebar", "Pick", __result));
    }

    private static void TrainingButtons()
    {
        if (ui.Static("TrainingPage", "_root") is not GameObject root || root == null) return;
        foreach (var button in root.GetComponentsInChildren<Button>(true)) Bind(button);
    }

    private static void ClubPlayers()
    {
        if (ui.Static("ClubPage", "_pls") is not IEnumerable players) return;
        foreach (var player in players)
        {
            if (player == null || EmSkinUi.Field<GameObject>(player,"Go") is not { } go || go == null) continue;
            var entry = player;
            Bind(go.GetComponent<Button>(), () => {
                string id = EmSkinUi.Field<string>(entry,"Id");
                if (!string.IsNullOrEmpty(id)) ui.Call("Nav","Player",id);
            });
        }
    }

    private static void ClubRoster()
    {
        if (ui.Static("ClubPage", "_tabRoots") is not GameObject[] roots || roots.Length < 2 || roots[1] == null) return;
        foreach (var button in roots[1].GetComponentsInChildren<Button>(true)) Bind(button);
    }

    private static bool Unbound(Button __0) => __0 == null || !bound.TryGetValue(__0.Pointer, out var button)
        || button == null || button.GetInstanceID() != __0.GetInstanceID();

    private static bool SkinClick(Button __0)
    {
        if (Unbound(__0)) return true;
        // An embedded offer opens a native modal. Unity suppresses onClick on the
        // inbox behind it, but EMSkin still routes its own two visible editor buttons.
        if ((__0 != inboxConfirm && __0 != inboxCancel) || !__0.interactable || __0.IsInteractable())
            return false;
        return ui.Static("InboxPage", "_editing") is true && ui.Static("OfferPopups", "Embedding") is true
            && InboxAction(__0 == inboxConfirm ? "Confirm" : "Cancel") != null;
    }

    private static void NewTabs(object __result) => Tabs(__result);

    private static void InboxTabs()
    {
        var tabs = ui.Static("InboxPage", "_tabs");
        Tabs(tabs);
        if (tabs != null) Raise(EmSkinUi.Field(tabs, "Go") as GameObject);
    }

    private static void Tabs(object tabs)
    {
        if (tabs == null || EmSkinUi.Field(tabs, "Go") is not GameObject root || root == null) return;
        for (int i = 0; i < root.transform.childCount; i++) Bind(root.transform.GetChild(i).GetComponent<Button>());
    }

    private static void InvitationButtons()
    {
        foreach (string name in new[] { "_accBtn", "_decBtn" })
        {
            var entry = ui.Static("TournamentOverviewPage", name);
            BindEntry(entry);
        }
        Raise(ui.Static("TournamentOverviewPage", "_regPanel") as GameObject);
    }

    private static void PreMatchButtons()
    {
        foreach (string field in new[] { "_play", "_quick", "_conc", "_close" })
            BindEntry(ui.Static("PreMatch", field));
        if (ui.Static("PreMatch", "_tourTxt") is TMPro.TMP_Text title && title != null)
            Bind(title.GetComponent<Button>());
    }

    private static void InboxButtons()
    {
        BindInboxButton("_confirm", "Confirm");
        BindInboxButton("_cancel", "Cancel");
        BindEntry(ui.Static("InboxPage", "_third"));
    }

    private static void BindInboxButton(string field, string actionName)
    {
        var entry = ui.Static("InboxPage", field);
        if (entry == null || EmSkinUi.Field(entry, "Go") is not GameObject go || go == null) return;
        var button = go.GetComponent<Button>();
        if (button == null || !TryCallback(button, out var original)) return;
        if (actionName == "Confirm") inboxConfirm = button; else inboxCancel = button;
        Bind(button, () =>
        {
            if ((bool)ui.Call("InboxPage", "PreviewOpen") || ui.Static("InboxPage", "_editing") is true
                || ui.Static("InboxPage", "_contract") != null || ui.Static("InboxPage", "_corebuy") != null)
            {
                original();
                return;
            }

            PressInboxAction(actionName);
        });
    }

    internal static Button InboxAction(string name)
    {
        var view = ui?.Static("InboxPage", "View") as Transform;
        if (view == null) return null;
        var button = view.Find("InboxContent/ActionBar/ButtonContainer/" + name)?.GetComponent<Button>();
        return button != null && button.gameObject.activeInHierarchy && button.interactable ? button : null;
    }

    internal static void PressInboxAction(string name) => InboxAction(name)?.onClick.Invoke();

    private static void TalkAnswerButton(object __result) => BindEntry(__result);

    private static bool PressTalkAnswer(Transform __0)
    {
        if (__0 == null || __0.GetComponent<TalkAnswer>() is not TalkAnswer answer || answer == null)
            return true;
        if (answer.gameObject.activeInHierarchy)
            answer.OnClick();
        return false;
    }

    private static void BindEntry(object entry)
    {
        if (entry != null && EmSkinUi.Field(entry, "Go") is GameObject go && go != null)
            Bind(go.GetComponent<Button>());
    }

    private static void Raise(GameObject go)
    {
        if (go == null || go.transform.parent == null) return;
        if (go.transform.GetSiblingIndex() != go.transform.parent.childCount - 1) go.transform.SetAsLastSibling();
    }

    internal static void Forget(IntPtr pointer) => bound.Remove(pointer);

    internal static void Forget(IEnumerable<IntPtr> pointers)
    {
        if (pointers == null) return;
        foreach (var pointer in pointers) bound.Remove(pointer);
    }

    internal static bool Bind(Button button, Action action = null)
    {
        if (button == null || !Unbound(button)) return false;
        if (action == null && !TryCallback(button, out action)) return false;
        var graphic = button.GetComponent<Graphic>();
        if (graphic != null)
        {
            graphic.raycastTarget = true;
            graphic.canvasRenderer.cullTransparentMesh = false;
        }
        // Keep the original EMSkin callback available to programmatic clicks.
        // Real clicks use Unity's button event and run after input dispatch.
        button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(
            (Action)(() => pending.Enqueue((button, action)))));
        bound[button.Pointer] = button;
        if (bound.Count >= nextPrune)
        {
            var stale = new List<IntPtr>();
            foreach (var item in bound)
                if (item.Value == null) stale.Add(item.Key);
            foreach (var key in stale) bound.Remove(key);
            nextPrune=Math.Max(512,bound.Count+128);
        }
        return true;
    }

    private static bool TryCallback(Button button, out Action action)
    {
        action = null;
        if (ui.Static("UiClicks", "_click") is not IDictionary clicks ||
            clicks[button.Pointer] is not ITuple entry || entry[0] is not Action callback) return false;
        action = callback;
        return true;
    }

    internal static void Pump()
    {
        int count = pending.Count;
        for (int i = 0; i < count; i++)
        {
            var (button, action) = pending.Dequeue();
            try
            {
                if (button != null && button.IsActive() && button.IsInteractable()) action();
            }
            catch (Exception ex)
            {
                BetterPlugin.Instance.Log.LogWarning("[Better/UI] Button action: " + ex.GetBaseException().Message);
            }
        }
    }
}


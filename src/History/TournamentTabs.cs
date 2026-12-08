using System;
using System.Collections;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class TournamentTabs
{
    private static EmSkinUi ui;
    private static GameObject boundStrip;
    private static Func<string, string> clean;

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        boundStrip = null;
        var page = bridge.Type("TournamentOverviewPage");
        clean = AccessTools.Method(page, "Clean").CreateDelegate<Func<string, string>>();
        patches.Patch(AccessTools.Method(page, "Tabs"),
            postfix: new HarmonyMethod(typeof(TournamentTabs), nameof(Bind)));
        patches.Patch(AccessTools.Method(page, "Build"),
            postfix: new HarmonyMethod(typeof(TournamentTabs), nameof(KeepAboveContent)));
        patches.Patch(AccessTools.Method(ui.Type("TournamentStagePage"), "Title"),
            postfix: new HarmonyMethod(typeof(TournamentTabs), nameof(StageTitle)));
    }

    private static void Bind(GameObject ____tabs)
    {
        var tabs = ____tabs;
        if (tabs == null || !tabs.activeInHierarchy)
            return;

        var strip=tabs.transform;
        Raise(strip);
        if (boundStrip == tabs) return;
        boundStrip = tabs;
        var window = strip.parent;
        var tournament = window.GetComponent<TournamentWindow>()?._tournament;
        var entries = ui.Static("TournamentOverviewPage", "_tabItems") as IList;
        bool renameStage = HasPlayIn(tournament);
        if (renameStage)
            foreach (var label in tabs.GetComponentsInChildren<TMP_Text>())
                if (label != null && clean(label.text) is "Play-in" or "Плей-ин")
                {
                    renameStage = false;
                    break;
                }
        int count=strip.childCount;
        for (int i = 0; i < count; i++)
        {
            var tab = strip.GetChild(i).GetComponent<Button>();
            if (tab == null) continue;
            if (tab.GetComponent<Image>() is Image hit && hit != null)
                hit.alphaHitTestMinimumThreshold = 0f;

            var title = tab.GetComponentInChildren<TMP_Text>();
            var source = entries != null && i < entries.Count && entries[i] is ITuple entry
                ? entry[3] as Button : null;
            string sourceName = source != null ? source.name : null;
            string caption = title != null ? clean(title.text) : "";
            if (renameStage && title != null && caption is "Group stage" or "Групповой этап" or "Stage 1" or "Этап 1")
            {
                title.text = PlayIn();
                renameStage = false;
            }
            Action click = () => Click(window, caption, sourceName);
            ui.Call("UiClicks", "OnClick", tab, click);
            CareerClicks.Bind(tab, click);
        }
    }

    private static void Click(Transform window, string caption, string sourceName)
    {
        if (window == null || !window.gameObject.activeInHierarchy || string.IsNullOrEmpty(caption))
            return;
        var nativeTabs = window.Find("Top Menu");
        if (nativeTabs == null)
            return;

        Button match = null;
        bool ambiguous = false;
        for (int i = 0; i < nativeTabs.childCount; i++)
        {
            var child = nativeTabs.GetChild(i);
            if (!child.gameObject.activeSelf || child.GetComponent<TMP_Text>() is not TMP_Text label ||
                label == null || !string.Equals(caption, clean(label.text), StringComparison.OrdinalIgnoreCase))
                continue;
            var button = child.GetComponent<Button>();
            if (button == null) continue;
            if (child.name == sourceName)
            {
                button.onClick?.Invoke();
                return;
            }
            ambiguous |= match != null;
            match = button;
        }
        if (!ambiguous && match != null) match.onClick?.Invoke();
    }

    private static bool HasPlayIn(DataTournament t) =>
        t != null && ui.Call("Formats", "FmtOf", t) is "iem24";

    private static string PlayIn() => (ui.Static("Tr", "Culture") as System.Globalization.CultureInfo)
        ?.TwoLetterISOLanguageName == "ru" ? "Плей-ин" : "Play-in";

    private static void StageTitle(Stage __0, ref string __result)
    {
        if (__0?.StageType == StageType.Stage1 && ui.Static("TournamentStagePage", "_win") is TournamentWindow window &&
            window != null && HasPlayIn(window._tournament))
            __result = PlayIn();
    }

    private static void KeepAboveContent(GameObject ____tabs)
    {
        if (____tabs != null) Raise(____tabs.transform);
    }
    private static void Raise(Transform strip)
    {
        if (strip.parent != null && strip.GetSiblingIndex() != strip.parent.childCount - 1)
            strip.SetAsLastSibling();
    }
}

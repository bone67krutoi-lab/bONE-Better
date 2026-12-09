using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class SkinLayout
{
    internal static void AttachPortrait(EmSkinUi ui, Harmony patches)
    {
        patches.Patch(AccessTools.Method(ui.Type("ManagerPage"), "FormTick"),
            postfix: new HarmonyMethod(typeof(SkinLayout), nameof(SyncPortrait)));
    }

    private static void SyncPortrait(CreateManagerVC __0, RawImage ____photo, GameObject ____figureGo)
    {
        if (__0 == null || ____photo == null) return;
        var avatar = __0._avatarController;
        var texture = avatar == null ? null : avatar.GetTexture();
        if (____photo.texture != texture) ____photo.texture = texture;
        if (texture != null && ____photo.color != Color.white) ____photo.color = Color.white;
        if (____figureGo != null && ____figureGo.activeSelf != (texture == null))
            ____figureGo.SetActive(texture == null);
    }

    private sealed class HiddenStrip
    {
        internal CanvasGroup Group;
        internal bool Added;
        internal float Alpha;
        internal bool Interactable, BlocksRaycasts;
    }

    private static readonly ConditionalWeakTable<object, HiddenStrip> strips = new();

    internal static void AttachScouting(EmSkinUi ui, Harmony patches)
    {
        var table = ui.Type("ScoutPage+Table");
        patches.Patch(AccessTools.Method(table, "HideGame"),
            postfix: new HarmonyMethod(typeof(SkinLayout), nameof(HideQuickFilters)));
        patches.Patch(AccessTools.Method(table, "Teardown"),
            prefix: new HarmonyMethod(typeof(SkinLayout), nameof(RestoreQuickFilters)));
    }

    private static void HideQuickFilters(object __instance, Transform ____t)
    {
        // QuickFilterBar is an empty controller. Its visible chips share a sibling row.
        var bar = ____t.Find("Row1/Btn_FreeAgents")?.parent;
        if (bar == null) return;
        if (strips.TryGetValue(__instance, out var saved))
        {
            if (saved.Group != null && saved.Group.transform == bar) return;
            RestoreQuickFilters(__instance);
        }
        var group = bar.GetComponent<CanvasGroup>();
        bool added = group == null;
        if (added) group = bar.gameObject.AddComponent<CanvasGroup>();
        strips.Add(__instance, new HiddenStrip { Group = group, Added = added, Alpha = group.alpha,
            Interactable = group.interactable, BlocksRaycasts = group.blocksRaycasts });
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    private static void RestoreQuickFilters(object __instance)
    {
        if (!strips.TryGetValue(__instance, out var saved)) return;
        strips.Remove(__instance);
        if (saved.Group == null) return;
        saved.Group.alpha = saved.Alpha;
        saved.Group.interactable = saved.Interactable;
        saved.Group.blocksRaycasts = saved.BlocksRaycasts;
        if (saved.Added) UnityEngine.Object.DestroyImmediate(saved.Group);
    }
}

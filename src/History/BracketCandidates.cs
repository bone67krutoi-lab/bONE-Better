using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class BracketCandidates
{
    private static EmSkinUi ui;
    private static object drawing;
    private static readonly Dictionary<IntPtr, (BucketPair Left, BucketPair Right)> sources = new();
    private sealed record Preview(GameObject Root, object Left, object Right, TextAlignmentOptions Alignment);
    private static readonly ConditionalWeakTable<object, Preview> previews = new();

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        var view = ui.Type("BracketView");
        var track = AccessTools.GetDeclaredMethods(view).Single(m => m.Name == "Track" &&
            m.GetParameters()[0].ParameterType == typeof(List<StageBucket>));
        patches.Patch(track, prefix: new HarmonyMethod(typeof(BracketCandidates), nameof(Start)),
            finalizer: new HarmonyMethod(typeof(BracketCandidates), nameof(Finish)));
        patches.Patch(AccessTools.Method(view, "FillBox"), postfix: new HarmonyMethod(typeof(BracketCandidates), nameof(Filled)));
    }

    private static void Start(object __instance, List<StageBucket> __0, TypeMatch[] __1)
    {
        Finish();
        if (!ReferenceEquals(__1, ui.Static("BracketView", "SingleTrack")) ||
            EmSkinUi.Field(__instance, "_name") as string != "Bracket") return;
        drawing = __instance;
        BucketPair[] previous = null;
        foreach (var type in __1)
        {
            var stage = __0.FirstOrDefault(b => b != null && b.TypeMatch == type);
            if (stage?.Pairs == null) { previous = null; continue; }
            var pairs = stage.Pairs.ToArray().Where(p => p != null).ToArray();
            if (previous != null && previous.Length == pairs.Length * 2)
                for (int i = 0; i < pairs.Length; i++)
                    sources[pairs[i].Pointer] = (previous[i * 2], previous[i * 2 + 1]);
            previous = pairs;
        }
    }

    private static void Finish() { drawing = null; sources.Clear(); }

    private static void Filled(object __instance, object __0, BucketPair __1, float __7)
    {
        sources.TryGetValue(__1.Pointer, out var from);
        bool show = ReferenceEquals(drawing, __instance);
        Slot(__instance, EmSkinUi.Field(__0, "A"), show && string.IsNullOrEmpty(__1.Team1Id) ? from.Left : null, __7);
        Slot(__instance, EmSkinUi.Field(__0, "B"), show && string.IsNullOrEmpty(__1.Team2Id) ? from.Right : null, __7);
    }

    private static void Slot(object view, object slot, BucketPair source, float width)
    {
        previews.TryGetValue(slot, out var preview);
        if (source == null || string.IsNullOrEmpty(source.Team1Id) || string.IsNullOrEmpty(source.Team2Id))
        {
            if (preview != null && preview.Root.activeSelf)
            {
                preview.Root.SetActive(false);
                EmSkinUi.Field<TMP_Text>(slot, "Name").alignment = preview.Alignment;
            }
            return;
        }
        var host = EmSkinUi.Field<GameObject>(slot, "Go");
        var logos = EmSkinUi.Field(view, "_logos");
        if (preview == null)
        {
            var root = ui.New("PossibleTeams", host.transform);
            preview = new Preview(root, ui.CallOn(logos, "New", root.transform, "Left", ImageLoaderType.TEAM),
                ui.CallOn(logos, "New", root.transform, "Right", ImageLoaderType.TEAM), EmSkinUi.Field<TMP_Text>(slot, "Name").alignment);
            previews.Add(slot, preview);
        }
        preview.Root.SetActive(true);
        var height = host.GetComponent<RectTransform>().rect.height;
        ui.Place(preview.Root, 0, 0, width, height);
        var size = Mathf.Clamp(height - 6, 12, 24);
        PlaceLogo(preview.Left, source.Team1Id, 8);
        PlaceLogo(preview.Right, source.Team2Id, width - size - 8);
        var name = EmSkinUi.Field<TMP_Text>(slot, "Name");
        ui.Place(name.gameObject, size + 12, 0, width - 2 * (size + 12), height);
        name.alignment = TextAlignmentOptions.Center;
        EmSkinUi.Field<GameObject>(slot, "Tbd")?.SetActive(false);

        void PlaceLogo(object logo, string team, float x)
        {
            ui.CallOn(logos, "Set", logo, team);
            var image = EmSkinUi.Field<Image>(logo, "Img");
            image.raycastTarget = false;
            ui.Place(image.gameObject, x, (height - size) / 2f, size, size);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class CareerControlCompatibility
{
    private static CanvasGroup editor;
    private static Button nativeClose;

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        if (ui.Core.ManifestModule.ModuleVersionId != new Guid("36a1cd36-e1ba-4ce7-8e6e-050ecabf522b")) return;
        var movedControl = new HarmonyMethod(typeof(CareerControlCompatibility), nameof(FindMovedControls));
        patches.Patch(AccessTools.Method(ui.Type("SettingsScreen"), "ExitToMenu"), transpiler: movedControl);
        patches.Patch(AccessTools.Method(ui.Type("Watchlist"), "Build"), transpiler: movedControl);
        var popups = ui.Type("OfferPopups");
        patches.Patch(AccessTools.Method(popups, "Build"),
            postfix: new HarmonyMethod(typeof(CareerControlCompatibility), nameof(EditorBuilt)));
        patches.Patch(AccessTools.Method(popups, "Keep"),
            prefix: new HarmonyMethod(typeof(CareerControlCompatibility), nameof(SyncEditorInput)));
    }

    private static IEnumerable<CodeInstruction> FindMovedControls(IEnumerable<CodeInstruction> instructions)
    {
        // Only these two lookups changed. Preserve the skin's original path on older game builds.
        var find = AccessTools.Method(typeof(Transform), nameof(Transform.Find), new[] { typeof(string) });
        var fallback = AccessTools.Method(typeof(CareerControlCompatibility), nameof(FindControl));
        string path = null;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(find) && (path == "Settings (1)/exitholder/ExitBtn" || path == "Top Info/Row1/Btn_Saved"))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = fallback;
            }
            path = instruction.opcode == OpCodes.Ldstr ? (string)instruction.operand : null;
            yield return instruction;
        }
    }

    private static Transform FindControl(Transform root, string path)
    {
        var control = root.Find(path);
        return control != null ? control : root.Find(path.Substring(path.IndexOf('/') + 1));
    }

    private static void EditorBuilt(object __0)
    {
        if (EmSkinUi.Field(__0, "Embedded") is not true) return;
        editor = EmSkinUi.Field<CanvasGroup>(__0, "Cg");
        nativeClose = EmSkinUi.Field<Transform>(__0, "CloseT")?.GetComponent<Button>();
        SyncEditorInput();
    }

    private static void SyncEditorInput()
    {
        if (editor == null || nativeClose == null) return;
        // The form is drawn in the inbox, but belongs to the native offer modal.
        // A second modal (e.g. salary validation) still takes precedence.
        bool active = nativeClose.IsActive() && nativeClose.IsInteractable();
        if (editor.interactable != active) editor.interactable = active;
        if (editor.blocksRaycasts != active) editor.blocksRaycasts = active;
        if (!editor.ignoreParentGroups) editor.ignoreParentGroups = true;
    }
}

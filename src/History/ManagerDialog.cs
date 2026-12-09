using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

// EMSkin 4.1.1's manager page calls two removed WarningSlotPopup getters.
// The JIT rejects its entire modal method, including frames with no dialog.
internal static class ManagerDialog
{
    private static EmSkinUi ui;
    private static Action<WarningSlotPopup> confirm, cancel;
    private static object previousPage;
    private static string previousKind;
    private static GameObject modal;
    private static readonly List<IntPtr> clicks = new();

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        if (bridge.Core.ManifestModule.ModuleVersionId != new Guid("36a1cd36-e1ba-4ce7-8e6e-050ecabf522b")
            || typeof(WarningSlotPopup).GetProperty("_confirmBtn") != null) return;
        confirm = AccessTools.Method(typeof(WarningSlotPopup), "Confirm", Type.EmptyTypes).CreateDelegate<Action<WarningSlotPopup>>();
        cancel = AccessTools.Method(typeof(WarningSlotPopup), "Cancel", Type.EmptyTypes).CreateDelegate<Action<WarningSlotPopup>>();
        ui = bridge;
        var page = ui.Type("ManagerPage");
        patches.Patch(AccessTools.Method(page, "Sync"),
            transpiler: new HarmonyMethod(typeof(ManagerDialog), nameof(ReplaceModal)));
        patches.Patch(AccessTools.Method(page, "Destroy"),
            prefix: new HarmonyMethod(typeof(ManagerDialog), nameof(PageClosed)));
        patches.Patch(AccessTools.Method(ui.Type("MainMenuPage"), "DeleteModal"),
            prefix: new HarmonyMethod(typeof(ManagerDialog), nameof(BeforeSlotDialog)),
            postfix: new HarmonyMethod(typeof(ManagerDialog), nameof(AfterSlotDialog)));
    }

    private static void BeforeSlotDialog(GameObject ____modal, out bool __state) => __state = ____modal == null;

    private static void AfterSlotDialog(bool __state, GameObject ____modal)
    {
        if (!__state || ____modal == null) return;
        var path = ui.Static("MainMenuPage", "SlotPanel") + "/WarningContainer";
        var host = ui.Call("MainMenuPage", "H", path) as Transform;
        var popup = host?.GetComponent<WarningSlotPopup>();
        if (popup == null) return;
        // EMSkin's save-slot buttons still close over the removed native button getters.
        SetAction("Box/Cancel", cancel);
        SetAction("Box/Delete", confirm);

        void SetAction(string control, Action<WarningSlotPopup> action)
        {
            var button = ____modal.transform.Find(control)?.GetComponent<UnityEngine.UI.Button>();
            if (button != null)
                ui.Call("UiClicks", "OnClick", button, (Action)(() => { if (popup != null && popup.isActiveAndEnabled) action(popup); }));
        }
    }

    private static IEnumerable<CodeInstruction> ReplaceModal(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(ui.Type("ManagerPage"), "Modal");
        var replacement = AccessTools.Method(typeof(ManagerDialog), nameof(Sync));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(original))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            yield return instruction;
        }
    }

    private static void PageClosed(object __instance)
    {
        if (ReferenceEquals(previousPage, __instance)) Clear();
    }

    private static void Clear()
    {
        ui.Forget(clicks);
        if (modal != null) UnityEngine.Object.Destroy(modal);
        modal = null;
        previousPage = null;
        previousKind = null;
    }

    private static void Sync(object page, CreateManagerVC vc)
    {
        var warning = vc._chooseManagerVC?._warningSlotPopup;
        var overwrite = vc._avatarController?._overwriteView;
        string kind = warning != null && warning.gameObject.activeInHierarchy ? "delete"
            : overwrite != null && overwrite.activeInHierarchy ? "overwrite" : null;
        if (kind == previousKind && (kind == null || ReferenceEquals(page, previousPage))) return;
        Clear();
        if (kind == null) return;

        var parent = EmSkinUi.Field<GameObject>(page, "_root");
        modal = ui.New("Modal", parent.transform);
        ui.Inset(modal, -40f, -40f, -124f, -32f);
        ui.Dress(modal, 0x000000A6, 0, 0).raycastTarget = true;
        var box = ui.New("Box", modal.transform);
        var rt = box.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(500f, 210f);
        ui.Dress(box, ui.Colour("PanelBg"));
        bool deleting = kind == "delete";
        string title = deleting ? ModLocale.Pick("Удалить менеджера?", "Delete this manager?")
            : ModLocale.Pick("Фото с таким именем уже есть", "This photo's name is taken");
        ui.Place(ui.Text(box, "Title", title, 20, true, uint.MaxValue), 28, 22, 444, 30);
        string body = deleting ? warning._warningText?.text
            : overwrite.transform.Find("Container/Text (TMP)")?.GetComponent<TMP_Text>()?.text;
        ui.Place(ui.Text(box, "Text", body ?? "", 14, false, ui.Colour("SoftText"), TextAlignmentOptions.TopLeft),
            28, 62, 444, 70);
        if (deleting)
        {
            Button("No", ModLocale.Pick("Отмена", "Cancel"), 200, () => cancel(warning));
            Button("Yes", ModLocale.Pick("Удалить", "Delete"), 342, () => confirm(warning));
        }
        else
        {
            Button("No", ModLocale.Pick("Оставить оба", "Keep both"), 200, () => PressOverwrite("Auto-rename"));
            Button("Yes", ModLocale.Pick("Заменить", "Overwrite"), 342, () => PressOverwrite("Overwrite"));
        }
        previousPage = page;
        previousKind = kind;

        void Button(string name, string label, int x, Action action)
        {
            object control = ui.Call("GearKit", "Button", box.transform, name, label, 14f, name == "Yes", action, clicks);
            ui.Call("GearKit", "PlaceButton", control, (float)x, 152f, 130f, 38f);
        }
        void PressOverwrite(string name) =>
            overwrite.transform.Find("Container/" + name)?.GetComponent<UnityEngine.UI.Button>()?.onClick.Invoke();
    }
}

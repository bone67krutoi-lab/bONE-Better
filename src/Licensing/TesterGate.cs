#if TESTER_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.Licensing;

internal static class TesterGate
{
    private static HashSet<string> allowed;
    private static bool checkedFile, active;
    private static EmSkinUi ui;
    private static GameObject overlay;
    private static TMP_InputField input;
    private static TMP_Text message;
    private static string ActivationPath => Path.Combine(Paths.ConfigPath, "bone-tester-20261201.activation");

    internal static bool Allow()
    {
        if (active) return true;
        try
        {
            if (!checkedFile)
            {
                allowed = new HashSet<string>(StringComparer.Ordinal);
                using var source = typeof(TesterGate).Assembly.GetManifestResourceStream("better.tester.keys");
                using var reader = new StreamReader(source ?? throw new InvalidDataException("Missing tester keys"));
                while (reader.ReadLine() is { } line) if (line.Trim().Length == 64) allowed.Add(line.Trim());
                checkedFile = true;
                if (File.Exists(ActivationPath) && allowed.Contains(File.ReadAllText(ActivationPath).Trim())) return active = true;
            }
            var core = BetterPlugin.ActiveCore();
            if (core == null) return false;
            if (ui?.Core != core) { ui = new EmSkinUi(core); if (overlay != null) UnityEngine.Object.Destroy(overlay); overlay = null; }
            if (overlay == null && ui.Static("MainMenuPage", "_ui") is GameObject menu && menu != null) Build(menu);
            if (overlay != null) overlay.transform.SetAsLastSibling();
        }
        catch (Exception ex) { if (message != null) message.text = "Не удалось открыть активацию: " + ex.GetBaseException().Message; }
        return false;
    }

    private static void Build(GameObject menu)
    {
        overlay = ui.New("BetterTesterActivation", menu.transform);
        ui.Inset(overlay, 0, 0, 0, 0);
        var canvas = overlay.AddComponent<Canvas>();
        canvas.overrideSorting = true; canvas.sortingOrder = 32760;
        overlay.AddComponent<GraphicRaycaster>();
        ui.Dress(overlay, 0x101218FF).raycastTarget = true;
        var card = ui.New("ActivationCard", overlay.transform);
        var rect = card.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(560, 330); rect.anchoredPosition = Vector2.zero;
        ui.Dress(card, 0x22262FFF, 0x555B69FF, 14);
        Text(card, "Title", "bONE Better 2.0.0", 26, true, 28, 22, 504, 42);
        Text(card, "Description", "Тестовая сборка · введите выданный вам ключ", 15, false, 28, 72, 504, 35);
        var box = ui.New("Key", card.transform); ui.Place(box, 28, 122, 504, 48);
        var background = ui.Dress(box, 0x11151DFF, 0x6E7789FF, 8);
        var viewport = ui.New("Viewport", box.transform); ui.Inset(viewport, 14, 14, 4, 4);
        var value = ui.Text(viewport, "Text", "", 22, false, uint.MaxValue); ui.Inset(value.gameObject, 0, 0, 0, 0);
        var placeholder = ui.Text(viewport, "Placeholder", "XXXX-XXXX-XXXX-XXXX", 22, false, 0xA7AFBDFF); ui.Inset(placeholder.gameObject, 0, 0, 0, 0);
        value.enableWordWrapping = placeholder.enableWordWrapping = false;
        input = box.AddComponent<TMP_InputField>();
        input.targetGraphic = background; input.textViewport = viewport.GetComponent<RectTransform>();
        input.textComponent = value; input.placeholder = placeholder; input.characterLimit = 19;
        message = Text(card, "Message", "Активация сохраняется на этом компьютере", 13, false, 28, 182, 504, 48);
        var go = ui.New("Activate", card.transform); ui.Place(go, 28, 250, 504, 48);
        var graphic = ui.Dress(go, 0xD36834FF, 0u, 8);
        var label = ui.Text(go, "Text", "Активировать", 18, true, uint.MaxValue, TextAlignmentOptions.Center);
        ui.Inset(label.gameObject, 0, 0, 0, 0); label.raycastTarget = false;
        var button = go.AddComponent<Button>(); button.targetGraphic = graphic;
        ui.Call("UiClicks", "OnClick", button, (Action)Activate);
    }

    private static TMP_Text Text(GameObject parent, string name, string text, float size, bool bold, float x, float y, float w, float h)
    {
        var label = ui.Text(parent, name, text, size, bold, uint.MaxValue); ui.Place(label, x, y, w, h); label.raycastTarget = false; return label;
    }

    private static void Activate()
    {
        string normalized = TesterKeyRules.Normalize(input.text);
        if (normalized == null || !allowed.Contains(TesterKeyRules.Hash(normalized))) { message.text = "Ключ не найден. Проверьте код и попробуйте снова."; return; }
        try
        {
            Directory.CreateDirectory(Paths.ConfigPath);
            string temporary = ActivationPath + ".tmp";
            File.WriteAllText(temporary, TesterKeyRules.Hash(normalized));
            File.Move(temporary, ActivationPath, true);
            active = true; overlay.SetActive(false); UnityEngine.Object.Destroy(overlay); overlay = null;
        }
        catch (Exception ex) { message.text = "Не удалось сохранить активацию: " + ex.GetBaseException().Message; }
    }
}
#endif

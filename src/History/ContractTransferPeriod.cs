using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class ContractTransferPeriod
{
    private static EmSkinUi ui;
    private static ContractView view;
    private static TMP_Text displayedDate;
    private static TMP_Text warnText;
    private static TMP_Text[] paragraphs;
    private static string printedDate;
    private static GameObject compatriotsMark;
    private static TMP_Text compatriotsLabel;
    private static bool compatriotsHover;

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        patches.Patch(AccessTools.Method(ui.Type("ContractPage"), "Build"),
            postfix: new HarmonyMethod(typeof(ContractTransferPeriod), nameof(Built)),
            transpiler: new HarmonyMethod(typeof(ContractTransferPeriod), nameof(MeasurePaper)));
        patches.Patch(AccessTools.Method(ui.Type("ContractPage"), "Sync"),
            postfix: new HarmonyMethod(typeof(ContractTransferPeriod), nameof(UpdateDate)));
    }

    private delegate bool RectIn(Transform source, Transform frame, out float x, out float y, out float w, out float h);
    private static RectIn rectIn;

    private static IEnumerable<CodeInstruction> MeasurePaper(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(ui.Type("UiKit"), "RectIn");
        rectIn = original.CreateDelegate<RectIn>();
        var replacement = AccessTools.Method(typeof(ContractTransferPeriod), nameof(PaperRect));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(original)) instruction.operand = replacement;
            yield return instruction;
        }
    }

    private static bool PaperRect(Transform source, Transform frame, out float x, out float y, out float w, out float h)
    {
        if (!rectIn(source, frame, out x, out y, out w, out h)) return false;
        if (source.name != "Container-A4" || w <= h) return true;
        // Before the update the 800 x 1132 sheet was rendered at 77% scale.
        // Leave the native signing surface to FitPad, which maps it to the card.
        var bounds = frame.GetComponent<RectTransform>().rect;
        float scale = Math.Min(1f, Math.Min((bounds.width - 80f) / 616f, (bounds.height - 150f) / 872f));
        if (scale <= 0f) return true;
        float width = 616f * scale, height = 872f * scale;
        x += (w - width) / 2f;
        y += (h - height) / 2f;
        w = width;
        h = height;
        return true;
    }

    private static void Built()
    {
        try
        {
            var card = ui.Static("ContractPage", "_card") as GameObject;
            if (card == null) return;
            view = ui.Call("ContractPage", "View") as ContractView;
            displayedDate = card.transform.Find("Date")?.GetComponent<TMP_Text>();
            warnText = ui.Static("ContractPage", "_warn") as TMP_Text ?? card.transform.Find("Warn")?.GetComponent<TMP_Text>();
            printedDate = displayedDate?.text;
            paragraphs = card.transform.Find("BodyView/Content")?.GetComponentsInChildren<TMP_Text>(true).ToArray();
            compatriotsMark = null;
            compatriotsLabel = null;
            compatriotsHover = false;
            if (ModLocale.Russian) LocalizeContract(card);
            UpdateDate();
            AddControls();
        }
        catch (Exception ex) { BetterPlugin.Instance.Log.LogWarning("[Better/Career] Contract controls: " + ex.Message); }
    }

    private static void UpdateDate()
    {
        if (view != null && displayedDate != null && !string.IsNullOrWhiteSpace(printedDate))
        {
            int year = view._startYearValue;
            string date = CareerOptionRules.ContractDate(year, view._date?.text?.Trim(),
                RealisticCareer.StartSetting.Value, RealisticCareer.Start);
            if (!string.IsNullOrEmpty(date) && date != printedDate)
            {
                if (paragraphs != null)
                    foreach (var paragraph in paragraphs)
                        if (paragraph != null && paragraph.text.Contains(printedDate))
                            paragraph.text = paragraph.text.Replace(printedDate, date);
                displayedDate.text = date;
                printedDate = date;
            }
        }
        if (ModLocale.Russian && warnText != null && warnText.text == "Sign to continue")
            warnText.text = "Подпишите для продолжения";
        SyncCompatriots();
    }

    private static void LocalizeContract(GameObject card)
    {
        var root = ui.Static("ContractPage", "_root") as GameObject ?? card.transform.parent?.gameObject;
        SetChildText(root?.transform, "Step", "НОВАЯ КАРЬЕРА · ПОДПИШИТЕ СОГЛАШЕНИЕ");
        SetButtonText(root?.transform, "Back", "Назад");
        SetButtonText(root?.transform, "Next", "Подписать и начать");
        SetChildText(card.transform, "SignLabel", "ПОДПИШИТЕ ЗДЕСЬ");
        SetButtonText(card.transform, "Clear", "Очистить");
        SetChildText(card.transform, "DateLbl", "ДАТА");
        SetChildText(card.transform, "OptH", "НАСТРОЙКИ КАРЬЕРЫ");

        var title = card.transform.Find("Title")?.GetComponent<TMP_Text>();
        if (title != null && title.text == "Management Agreement")
            title.text = "Договор управления";

        var sub = card.transform.Find("Sub")?.GetComponent<TMP_Text>();
        const string subPrefix = "Terms of appointment of the Manager of ";
        if (sub != null && sub.text != null && sub.text.StartsWith(subPrefix, StringComparison.Ordinal))
            sub.text = "Условия назначения менеджера клуба " + sub.text.Substring(subPrefix.Length);

        TranslateBody(card);
    }

    private static void TranslateBody(GameObject card)
    {
        if (paragraphs == null || paragraphs.Length < 8 || paragraphs[0] == null) return;
        string first = paragraphs[0].text ?? "";
        if (!first.Contains("hereinafter referred to as the", StringComparison.Ordinal)) return;

        var boldMatches = Regex.Matches(first, @"<b>([^<]+)</b>");
        string club = boldMatches.Count > 0 ? boldMatches[0].Groups[1].Value.Trim() : "Клуб";
        string manager = boldMatches.Count > 2 ? boldMatches[2].Groups[1].Value.Trim() : "Менеджер";
        var colorMatch = Regex.Match(first, @"<color=#([0-9A-Fa-f]{6})>");
        string accentHex = colorMatch.Success ? colorMatch.Groups[1].Value : "F4F5FB";
        string hi = "<color=#" + accentHex + "><b>";
        const string endHi = "</b></color>";
        string date = string.IsNullOrWhiteSpace(printedDate) ? "сегодня" : printedDate;

        string[] translated =
        {
            $"Между клубом {hi}{club}{endHi}, далее именуемым {hi}«Клуб»{endHi}, и {hi}{manager}{endHi}, далее именуемым {hi}«Менеджер»{endHi}, заключён настоящий договор управления на следующих условиях:",
            $"{hi}Назначение:{endHi}\nКлуб назначает Менеджера руководить киберспортивным направлением с {date}, с полной ответственностью за основной состав и академию.",
            $"{hi}Обязанности Менеджера:{endHi}\nМенеджер обязуется:\n- Управлять составом: отбор игроков, тренировки, тактика и ежедневная работа команды.\n- Вести трансферы, контракты и работу с персоналом в рамках выделенного Клубом бюджета.\n- Представлять Клуб на турнирах, перед спонсорами и в медиа.\n- Соблюдать регламент и правила соревнований.",
            $"{hi}Полномочия:{endHi}\nМенеджер принимает окончательные решения по спортивным вопросам. Финансовые обязательства не должны превышать бюджет Клуба.",
            $"{hi}Результаты и оценка работы:{endHi}\nСовет директоров Клуба оценивает работу Менеджера по итогам каждого сезона и может расторгнуть договор при неудовлетворительных результатах, если это предусмотрено настройками карьеры ниже.",
            $"{hi}Конфиденциальность:{endHi}\nМенеджер обязуется сохранять конфиденциальность финансов, контрактов и планов Клуба.",
            $"{hi}Расторжение:{endHi}\nЛюбая из сторон вправе прекратить действие настоящего договора. Обязательства, уже принятые от имени Клуба, сохраняют силу.",
            "Стороны подтверждают, что ознакомились с настоящим договором и согласны соблюдать его условия."
        };

        for (int i = 0; i < translated.Length && i < paragraphs.Length; i++)
            paragraphs[i].text = translated[i];

        var bodyView = card.transform.Find("BodyView")?.GetComponent<RectTransform>();
        var content = card.transform.Find("BodyView/Content")?.GetComponent<RectTransform>();
        if (bodyView == null || content == null) return;
        float w = content.sizeDelta.x > 1f ? content.sizeDelta.x : Math.Max(100f, bodyView.rect.width - 16f);
        float room = bodyView.rect.height > 1f ? bodyView.rect.height : 300f;

        float Measure()
        {
            float y = 0f;
            for (int i = 0; i < paragraphs.Length; i++)
            {
                var p = paragraphs[i];
                float h = 20f;
                try { h = p.GetPreferredValues(p.text, w, 0f).y; } catch { }
                y += h + (i < paragraphs.Length - 1 ? 10f : 0f);
            }
            return y;
        }

        float total = Measure();
        if (total > room)
        {
            foreach (var p in paragraphs) p.lineSpacing = 10f;
            total = Measure();
        }
        for (int step = 0; step < 4 && total > room; step++)
        {
            foreach (var p in paragraphs) p.fontSize *= 0.95f;
            total = Measure();
        }

        float cursor = 0f;
        for (int i = 0; i < paragraphs.Length; i++)
        {
            var p = paragraphs[i];
            float h = 20f;
            try { h = p.GetPreferredValues(p.text, w, 0f).y; } catch { }
            ui.Place(p.gameObject, 0f, cursor, w, h + 2f);
            cursor += h + (i < paragraphs.Length - 1 ? 10f : 0f);
        }
        content.sizeDelta = new Vector2(w, cursor + 4f);
    }

    private static void SetChildText(Transform parent, string path, string text)
    {
        var label = parent?.Find(path)?.GetComponent<TMP_Text>();
        if (label != null) label.text = text;
    }

    private static void SetButtonText(Transform parent, string path, string text)
    {
        var label = parent?.Find(path)?.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;
    }

    private static void AddControls()
    {
        var card = ui.Static("ContractPage", "_card") as GameObject;
        var clicks = ui.Static("ContractPage", "_clicks") as List<IntPtr>;
        if (card == null || clicks == null || card.transform.Find("BetterTransferPeriod") != null) return;
        var header = card.transform.Find("LockH")?.GetComponent<RectTransform>();
        var fireOption = OptionRow("_fire");
        var shortOption = OptionRow("_m3");
        var longOption = OptionRow("_m12");
        if (header == null || shortOption == null || longOption == null) return;
        float width = header.sizeDelta.x;
        float x = header.anchoredPosition.x;

        if (fireOption != null)
        {
            float compatriotsY = (-fireOption.anchoredPosition.y) + 34f;
            AddCompatriotsCheckbox(card, clicks, x, compatriotsY, fireOption.sizeDelta.x);
            bool initial = CareerOptions.ContractCompatriots;
            if (view != null && view._compatriotsOnly != initial) SetNativeCompatriots(initial);
            SyncCompatriots();
        }

        float y = -shortOption.anchoredPosition.y;
        var row = ui.New("BetterTransferPeriod", card.transform);
        ui.Place(row, x, y, width, 40);
        var title = ui.Text(row, "Label", ModLocale.Pick("Запрет трансферов ИИ, мес.", "AI transfer ban, mos."), 14, true, uint.MaxValue);
        ui.Place(title, 0, 0, width - 136, 36);

        var keypad = ui.New("MonthsKeypad", row.transform);
        ui.Place(keypad, 0, -50, width, 48);
        ui.Dress(keypad, 0x252B37FF, 0xFFFFFF30, 8).raycastTarget = true;
        bool replace = true;
        TMP_Text number = null;
        void Set(int value)
        {
            CareerOptions.ContractMonths = value;
            number.text = CareerOptions.ContractMonths.ToString();
        }
        object Button(GameObject parent, string id, string label, float left, float top, float w, Action click)
        {
            var b = ui.Call("GearKit", "Button", parent.transform, id, label, 14f, false, click, clicks);
            ui.Call("GearKit", "PlaceButton", b, left, top, w, 34f);
            return b;
        }
        Button(row, "Minus", "−", width - 126, 0, 34, () => Set(CareerOptions.ContractMonths - 1));
        var valueButton = Button(row, "Months", CareerOptions.ContractMonths.ToString(), width - 88, 0, 50, () =>
        {
            replace = true;
            keypad.SetActive(!keypad.activeSelf);
        });
        number = EmSkinUi.Field<TMP_Text>(valueButton, "Label");
        Button(row, "Plus", "+", width - 34, 0, 34, () => Set(CareerOptions.ContractMonths + 1));
        float cell = (width - 12) / 12;
        for (int i = 0; i < 10; i++)
        {
            int digit = i;
            Button(keypad, "Digit" + i, i.ToString(), 6 + i * cell, 7, cell - 2, () =>
            {
                if (replace) Set(digit);
                else if (CareerOptions.ContractMonths < 100) Set(10 * CareerOptions.ContractMonths + digit);
                replace = false;
            });
        }
        Button(keypad, "Delete", "⌫", 6 + 10 * cell, 7, cell - 2, () =>
        {
            Set(CareerOptions.ContractMonths / 10);
            replace = false;
        });
        Button(keypad, "Done", "OK", 6 + 11 * cell, 7, cell - 2, () => keypad.SetActive(false));
        keypad.SetActive(false);
        header.gameObject.SetActive(false);
        shortOption.gameObject.SetActive(false);
        longOption.gameObject.SetActive(false);
        Set(CareerOptions.ContractMonths);
    }

    private static void AddCompatriotsCheckbox(GameObject card, List<IntPtr> clicks, float x, float y, float w)
    {
        if (card.transform.Find("BetterCompatriotsOnly") != null) return;
        var row = ui.New("BetterCompatriotsOnly", card.transform);
        ui.Place(row, x, y, w, 30f);
        var hit = (Image)ui.Call("UiKit", "AddImage", row, null, 0u);
        var box = ui.New("Box", row.transform);
        ui.Place(box, 0f, 4f, 22f, 22f);
        ui.Call("UiKit", "AddRawImage", box, (Texture)ui.Call("UiKit", "RoundBox", 44, 12f, 0f), ui.Colour("Well"));
        var ring = ui.New("Ring", box.transform);
        ui.Inset(ring, 0f, 0f, 0f, 0f);
        ui.Call("UiKit", "AddRawImage", ring, (Texture)ui.Call("UiKit", "RoundBox", 44, 12f, 3f), (ui.Colour("Line") & 0xFFFFFF00u) | 0x59u);
        compatriotsMark = ui.New("Mark", box.transform);
        ui.Inset(compatriotsMark, 0f, 0f, 0f, 0f);
        ui.Call("UiKit", "AddRawImage", compatriotsMark, (Texture)ui.Call("UiKit", "RoundBox", 44, 12f, 0f), ui.Accent);
        var tick = ui.New("Tick", compatriotsMark.transform);
        ui.Inset(tick, 3f, 3f, 3f, 3f);
        ui.Call("UiKit", "AddRawImage", tick, (Texture)ui.Call("UiKit", "Tick", 32, 4.5f), (uint)ui.Static("ButtonSkin", "OnAccent"));
        compatriotsMark.SetActive(false);

        string label = ModLocale.Pick("Только игроки своей страны (трансферы)", "Compatriots only (club country transfers)");
        compatriotsLabel = (TMP_Text)ui.Call("UiKit", "AddText", ui.New("T", row.transform), label, 14f, false, (TextAlignmentOptions)4097, 4109761535u);
        ui.Place(compatriotsLabel.gameObject, 34f, 0f, w - 34f, 30f);
        ui.Call("GearKit", "Clickable", row, hit, (Action)ToggleCompatriots, (Action<bool>)(on =>
        {
            compatriotsHover = on;
            SyncCompatriots();
        }), clicks);
    }

    private static void ToggleCompatriots()
    {
        if (view == null) return;
        SetNativeCompatriots(!view._compatriotsOnly);
        SyncCompatriots();
    }

    private static void SetNativeCompatriots(bool on)
    {
        if (view == null) return;
        CareerOptions.ContractCompatriots = on;
        if (view._compatriotsOnly != on)
        {
            var nativeToggle = FindNativeCompatriotsButton();
            if (nativeToggle != null) ui.Call("ContractPage", "Press", nativeToggle);
        }
        if (view._compatriotsOnly != on)
        {
            view._compatriotsOnly = on;
            if (view.compatriotsChecked != null) view.compatriotsChecked.SetActive(on);
        }
    }

    private static Transform FindNativeCompatriotsButton()
    {
        var t = view?.compatriotsChecked?.transform;
        while (t != null && t.parent != null && t.parent.name != "params")
            t = t.parent;
        return t != null && t.parent != null && t.parent.name == "params" ? t : view?.compatriotsChecked?.transform?.parent;
    }

    private static void SyncCompatriots()
    {
        if (compatriotsMark == null || view == null) return;
        bool on = view._compatriotsOnly || view.compatriotsChecked?.activeSelf == true;
        if (compatriotsMark.activeSelf != on) compatriotsMark.SetActive(on);
        if (compatriotsLabel != null)
            ui.Call("UiKit", "TintText", compatriotsLabel, (on || compatriotsHover) ? 4109761535u : ui.Colour("SoftText"));
    }

    private static RectTransform OptionRow(string name)
    {
        var option = ui.Static("ContractPage", name);
        var label = option == null ? null : EmSkinUi.Field<TMP_Text>(option, "T");
        return label == null ? null : label.transform.parent.GetComponent<RectTransform>();
    }
}

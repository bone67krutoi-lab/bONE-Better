using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class VrsDatabaseRefresh
{
    private const string WithClub = "iamgri mod.emdb";
    private const string WithoutClub = "iamgri mod (no iamgri Team).emdb";
    private static EmSkinUi ui;
    private static ConfigEntry<string> withClub, withoutClub, citoKey, sharedFeed;
    private static ConfigEntry<bool> automatically;
    private static TMP_Text status;
    private static Button button;
    private static Button pasteButton;
    private static Task<VrsFeed.Snapshot> pending;
    private static string sourcePath;
    private static string message;
    private static volatile string liveProgress;
    private static DateTime requestedDate;
    private static float nextAutoProbe;
    private static DateTime retryAfter;
    private static string attemptedPath;

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        var config = BetterPlugin.Instance.Config;
        withClub ??= config.Bind("VRS database", "WithClubCopy", "", "Generated version of the database with iamgri Team.");
        withoutClub ??= config.Bind("VRS database", "WithoutClubCopy", "", "Generated version of the database without iamgri Team.");
        citoKey ??= config.Bind("VRS database", "CitoApiKey", "", "Optional key for same-date VRS from api.citoapi.com when HLTV is unavailable.");
        var buildFeed = typeof(VrsDatabaseRefresh).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "VrsDailyFeedUrl")?.Value ?? "";
        sharedFeed ??= config.Bind("VRS database", "DailyFeedUrl", buildFeed, "Public HTTPS URL of the mod's daily VRS JSON.");
        automatically ??= config.Bind("VRS database", "AutoRefresh", true, "Refresh the starting database in the main menu when today's VRS becomes available.");
        patches.Patch(AccessTools.Method(ui.Type("MainMenuPage"), "BuildDatabase"),
            postfix: new HarmonyMethod(typeof(VrsDatabaseRefresh), nameof(BuildButton)));
        patches.Patch(AccessTools.Method(ui.Type("DatabaseKeeper"), "DbPath"),
            postfix: new HarmonyMethod(typeof(VrsDatabaseRefresh), nameof(GeneratedPath)));
    }

    private static void GeneratedPath(string __0, ref string __result)
    {
        string copy = __0 == WithClub ? withClub.Value : __0 == WithoutClub ? withoutClub.Value : null;
        if (!string.IsNullOrEmpty(copy) && File.Exists(copy)) __result = copy;
    }

    private static void BuildButton(GameObject __0)
    {
        var card = ui.New("BetterVrsRefresh", __0.transform);
        ui.Place(card, 0, 511, 624, 138);
        ui.Dress(card, ui.Colour("Well"), ui.Colour("Line"), 10).raycastTarget = false;
        button = AddButton(card, "RefreshVrs", ModLocale.Pick("Обновить базу с актуальным VRS", "Update database with live VRS"), 16, 286, true, Begin);
        AddButton(card, "OpenHltvVrs", ModLocale.Pick("Открыть HLTV", "Open HLTV"), 310, 134, false,
            () => Application.OpenURL(VrsFeed.HltvUrl(DateTime.Today)));
        pasteButton = AddButton(card, "PasteVrs", ModLocale.Pick("Вставить рейтинг", "Paste ranking"), 452, 156, false, Paste);
        status = ui.Text(card, "Status", "", 13, false, ui.Colour("SoftText"), TextAlignmentOptions.TopLeft);
        status.textWrappingMode = TextWrappingModes.Normal;
        ui.Place(status, 16, 69, 590, 51);
        Present(message ?? ModLocale.Pick("В главном меню мод сам проверяет VRS за сегодня. Для новой карьеры создаётся отдельная база.",
            "The mod checks today's VRS automatically in the main menu. A separate database is created for a new career."));
    }

    private static Button AddButton(GameObject parent, string name, string label, float x, float width, bool primary, Action click)
    {
        var control = ui.Call("GearKit", "Button", parent.transform, name, label, 14f, primary, click,
            ui.Static("MainMenuPage", "_pageClicks"));
        ui.Call("GearKit", "PlaceButton", control, x, 15f, width, 40f);
        var result = EmSkinUi.Field<GameObject>(control, "Go").GetComponent<Button>();
        CareerClicks.Bind(result, click);
        return result;
    }

    private static bool CaptureRequest()
    {
        if (pending != null) return false;
        if (ui.Call("DatabaseKeeper", "MenuIdle") is not true)
        {
            Present(ModLocale.Pick("Дождитесь загрузки базы в главном меню.", "Wait for the database to finish loading in the main menu."));
            return false;
        }
        sourcePath = EmdbCsvOverride.CurrentPath;
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            Present(ModLocale.Pick("Сначала выберите локальную базу .emdb.", "Select a local .emdb database first."));
            return false;
        }
        requestedDate = DateTime.Today;
        return true;
    }

    private static void Begin()
    {
        if (!CaptureRequest()) return;
        StartDownload();
    }

    private static void StartDownload()
    {
        attemptedPath = sourcePath;
        retryAfter = DateTime.UtcNow.AddMinutes(15);
        liveProgress = null;
        DateTime day = requestedDate;
        pending = VrsFeed.Download(day, citoKey.Value, sharedFeed.Value, text => liveProgress = text);
        Present(ModLocale.Pick($"Загружаю мировой VRS за {day:dd.MM.yyyy}…", $"Downloading global VRS for {day:dd.MM.yyyy}…"));
    }

    private static void Paste()
    {
        if (!CaptureRequest()) return;
        liveProgress = null;
        string text = GUIUtility.systemCopyBuffer;
        DateTime day = requestedDate;
        pending = Task.Run(() => VrsFeed.ParseHltvRange(text, day.AddDays(-7), day) ??
            throw new InvalidDataException(ModLocale.Pick($"В буфере нет свежего рейтинга HLTV за {day:dd.MM.yyyy} (или последние 7 дней). Скопируйте всю страницу рейтинга.", $"Clipboard has no recent HLTV ranking for {day:dd.MM.yyyy} (or the last 7 days). Copy the whole ranking page.")));
        Present(ModLocale.Pick($"Проверяю рейтинг HLTV за {day:dd.MM.yyyy}…", $"Checking HLTV ranking for {day:dd.MM.yyyy}…"));
    }

    internal static void Tick()
    {
        if (pending == null)
        {
            CheckAutomaticRefresh();
            return;
        }
        if (!pending.IsCompleted)
        {
            string progress = liveProgress;
            if (!string.IsNullOrEmpty(progress) && !string.Equals(progress, message, StringComparison.Ordinal))
                Present(progress);
            return;
        }
        var job = pending;
        pending = null;
        liveProgress = null;
        try
        {
            var snapshot = job.GetAwaiter().GetResult();
            if (snapshot.Date.Date > requestedDate.Date || snapshot.Date.Date < requestedDate.AddDays(-7).Date)
                throw new InvalidDataException(ModLocale.Pick($"Источник вернул снимок за {snapshot.Date:dd.MM.yyyy}. Нужен {requestedDate:dd.MM.yyyy}.", $"Source returned snapshot for {snapshot.Date:dd.MM.yyyy}; needed {requestedDate:dd.MM.yyyy}."));
            if (ui.Call("DatabaseKeeper", "MenuIdle") is not true || !SamePath(sourcePath, EmdbCsvOverride.CurrentPath))
            {
                retryAfter = DateTime.MinValue;
                Present(ModLocale.Pick("Текущая база сменилась. Проверю рейтинг при следующем входе в главное меню.", "Active database changed. Will check ranking next time in main menu."));
                return;
            }
            bool isFallback = snapshot.Date.Date < requestedDate.Date;
            if (isFallback && HasDailyCopy(sourcePath, snapshot.Date))
            {
                Present(ModLocale.Pick($"На {requestedDate:dd.MM.yyyy} база пока недоступна — уже используется актуальная база за {snapshot.Date:dd.MM.yyyy} ({snapshot.Source}).", $"Database for {requestedDate:dd.MM.yyyy} is unavailable yet — already using current database for {snapshot.Date:dd.MM.yyyy} ({snapshot.Source})."));
                BetterPlugin.Instance.Log.LogInfo($"[Better/VRS] {requestedDate:yyyy-MM-dd} unavailable; already using {snapshot.Date:yyyy-MM-dd} ({snapshot.Source})");
                return;
            }
            var result = CreateCopy(sourcePath, snapshot);
            SelectCopy(sourcePath, result.Path);
            string summary = isFallback
                ? ModLocale.Pick($"На {requestedDate:dd.MM.yyyy} база пока недоступна — собрана база за {snapshot.Date:dd.MM.yyyy} ({snapshot.Source} · {result.Count} команд).", $"Database for {requestedDate:dd.MM.yyyy} unavailable yet — built database for {snapshot.Date:dd.MM.yyyy} ({snapshot.Source} · {result.Count} teams).")
                : ModLocale.Pick($"{snapshot.Source} · {snapshot.Date:dd.MM.yyyy} · Очки VRS обновлены у {result.Count} совпавших команд из опубликованного рейтинга. Остальные команды базы сохранены.", $"{snapshot.Source} · {snapshot.Date:dd.MM.yyyy} · VRS points updated for {result.Count} matching teams. Remaining teams preserved.");
            Present(ModLocale.Pick($"{summary}\n{Path.GetFileName(result.Path)} выбрана для новой карьеры.", $"{summary}\n{Path.GetFileName(result.Path)} selected for new career."));
            BetterPlugin.Instance.Log.LogInfo($"[Better/VRS] {snapshot.Source} {snapshot.Date:yyyy-MM-dd} (req {requestedDate:yyyy-MM-dd}): {result.Count} teams in {result.Path}");
        }
        catch (Exception ex)
        {
            Present(ex.GetBaseException().Message);
            BetterPlugin.Instance.Log.LogWarning("[Better/VRS] " + ex);
        }
    }

    private static void CheckAutomaticRefresh()
    {
        if (automatically?.Value != true || Time.unscaledTime < nextAutoProbe) return;
        nextAutoProbe = Time.unscaledTime + 5;
        if (ui.Call("DatabaseKeeper", "MenuIdle") is not true) return;
        string current = EmdbCsvOverride.CurrentPath;
        if (!string.IsNullOrEmpty(current) && File.Exists(current) &&
            Path.GetFileName(current).Contains(" — VRS ", StringComparison.Ordinal) &&
            !Path.GetFileName(current).Contains(" HLTV ", StringComparison.Ordinal))
        {
            string stem = Path.GetFileNameWithoutExtension(current);
            string original = Path.Combine(Paths.BepInExRootPath, "emskin", "database",
                stem[..stem.IndexOf(" — VRS ", StringComparison.Ordinal)] + ".emdb");
            if (File.Exists(original))
            {
                SelectCopy(current, original);
                Present(ModLocale.Pick("Проверяю глобальный VRS HLTV для исходной базы…", "Checking global HLTV VRS for the source database…"));
                return;
            }
        }
        if (string.IsNullOrEmpty(current) || !File.Exists(current) || HasDailyCopy(current, DateTime.Today) ||
            (DateTime.UtcNow < retryAfter && SamePath(attemptedPath, current))) return;
        if (CaptureRequest()) StartDownload();
    }

    internal static bool HasDailyCopy(string path, DateTime date)
    {
        string dir = Path.Combine(Paths.BepInExRootPath, "emskin", "database", "vrs");
        return SamePath(Path.GetDirectoryName(path), dir) &&
            Path.GetFileNameWithoutExtension(path).Contains($" — VRS {date:yyyy-MM-dd} HLTV ", StringComparison.Ordinal);
    }

    private static void Present(string text)
    {
        message = text;
        if (status != null) status.text = text;
        if (button != null) button.interactable = pending == null;
        if (pasteButton != null) pasteButton.interactable = pending == null;
    }

    private static bool SamePath(string a, string b) => !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static void SelectCopy(string original, string copy)
    {
        if (SamePath(original, withClub.Value) || Path.GetFileName(original) == WithClub) withClub.Value = copy;
        if (SamePath(original, withoutClub.Value) || Path.GetFileName(original) == WithoutClub) withoutClub.Value = copy;
        if (ui.Static("DatabaseKeeper", "Kept") is not ConfigEntry<string> kept)
            throw new InvalidOperationException(ModLocale.Pick("Копия сохранена, но игру не удалось переключить на неё.", "Copy saved, but failed to switch the game to it."));
        kept.Value = copy;
        AccessTools.Field(ui.Type("DatabaseKeeper"), "_tries").SetValue(null, 0);
        AccessTools.Field(ui.Type("DatabaseKeeper"), "_appliedAt").SetValue(null, -1f);
    }

    internal static (string Path, int Count) CreateCopy(string input, VrsFeed.Snapshot snapshot)
    {
        var entries = EmdbExtractor.ExtractEmdbToMemory(input);
        if (entries == null || !entries.TryGetValue("Teams.csv", out string teams))
            throw new InvalidDataException(ModLocale.Pick("В выбранной базе нет Teams.csv.", "Selected database is missing Teams.csv."));
        var updated = UpdateTeams(teams, snapshot.Teams);
        if (updated.Count < 10)
            throw new InvalidDataException(ModLocale.Pick($"Совпало только {updated.Count} команд. Копия базы не создана.", $"Only {updated.Count} teams matched. Database copy was not created."));
        entries["Teams.csv"] = updated.Csv;
        var sourceBytes = File.ReadAllBytes(input);
        var contents = EmdbExtractor.BuildEmdb(sourceBytes[4], EmdbExtractor.BuildMinimalZip(entries)).ToArray();
        string parent = Path.Combine(Paths.BepInExRootPath, "emskin", "database", "vrs");
        Directory.CreateDirectory(parent);
        string stem = Path.GetFileNameWithoutExtension(input);
        int suffix = stem.LastIndexOf(" — VRS ", StringComparison.Ordinal);
        if (suffix >= 0) stem = stem[..suffix];
        string token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(updated.Csv)))[..8];
        string output = Path.Combine(parent, $"{stem} — VRS {snapshot.Date:yyyy-MM-dd} HLTV {token}.emdb");
        string temporary = output + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, contents);
            var validation = EmdbExtractor.ExtractEmdbToMemory(temporary);
            if (validation == null || validation.Count != entries.Count || !validation.TryGetValue("Teams.csv", out var check) ||
                check != updated.Csv)
                throw new InvalidDataException(ModLocale.Pick("Проверка новой базы не прошла.", "New database validation failed."));
            foreach (var entry in entries)
                if (!validation.TryGetValue(entry.Key, out string value) || value != entry.Value)
                    throw new InvalidDataException(ModLocale.Pick("При упаковке изменилась таблица " + entry.Key + ".", "Table changed during packing: " + entry.Key + "."));
            File.Move(temporary, output, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        return (output, updated.Count);
    }

    internal static (string Csv, int Count) UpdateTeams(string csv, VrsFeed.Standing[] table)
    {
        var lines = ReadRecords(csv);
        if (lines.Count == 0) throw new InvalidDataException(ModLocale.Pick("Teams.csv пуст.", "Teams.csv is empty."));
        var header = lines[0];
        int ers = header.FindIndex(s => s.Trim('\uFEFF').Equals("ERS", StringComparison.OrdinalIgnoreCase));
        int nick = header.FindIndex(s => s.Trim('\uFEFF').Equals("Nick", StringComparison.OrdinalIgnoreCase));
        int name = header.FindIndex(s => s.Equals("Name", StringComparison.OrdinalIgnoreCase));
        if (ers < 0 || nick < 0 || name < 0) throw new InvalidDataException(ModLocale.Pick("В Teams.csv отсутствует столбец ERS, Nick или Name.", "Teams.csv is missing ERS, Nick, or Name column."));

        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 1; i < lines.Count; i++)
        {
            var row = lines[i];
            if (row.Count <= Math.Max(ers, Math.Max(nick, name))) continue;
            Index(row[nick], i);
            Index(row[name], i);
        }
        var assigned = new HashSet<int>();
        foreach (var standing in table)
        {
            if (!names.TryGetValue(Canonical(standing.Team), out int row) || row < 0 || !assigned.Add(row)) continue;
            lines[row][ers] = standing.Points.ToString(CultureInfo.InvariantCulture);
        }
        return (string.Join("\r\n", lines.Select(row => string.Join(";", row.Select(Quote)))) + "\r\n", assigned.Count);

        void Index(string text, int row)
        {
            string key = Canonical(text);
            if (key.Length == 0) return;
            if (!names.TryAdd(key, row) && names[key] != row) names[key] = -1;
        }
    }

    private static string Canonical(string name)
    {
        string key = new(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return key switch
        {
            "natusvincere" => "navi",
            "teamspirit" => "spirit",
            "teamfalcons" or "falconsesports" => "falcons",
            "fazeclan" => "faze",
            "vitalityesports" or "teamvitality" => "vitality",
            "liquidesports" or "teamliquid" => "liquid",
            "furiagg" or "furiaesports" => "furia",
            "mongolz" => "themongolz",
            _ => key
        };
    }

    private static string Quote(string value) =>
        value.IndexOfAny(new[] { ';', '"', '\r', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";

    private static List<List<string>> ReadRecords(string text)
    {
        var records = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char current = text[i];
            if (current == '"' && (quoted || field.Length == 0))
            {
                if (quoted && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else quoted = !quoted;
                continue;
            }
            if (quoted || current is not (';' or '\r' or '\n'))
            {
                field.Append(current);
                continue;
            }
            row.Add(field.ToString());
            field.Clear();
            if (current == ';') continue;
            records.Add(row);
            row = new List<string>();
            if (current == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
        }
        if (quoted) throw new InvalidDataException(ModLocale.Pick("Teams.csv содержит незакрытое поле в кавычках.", "Teams.csv contains an unclosed quoted field."));
        if (row.Count > 0 || field.Length > 0)
        {
            row.Add(field.ToString());
            records.Add(row);
        }
        return records;
    }
}



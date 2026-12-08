using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static uint Background => Ladder.Page;
    private static uint Surface => Ladder.Card;
    private static uint Alternate => Ladder.RowAlt;
    private static uint Border => Ladder.ControlLine;
    private static uint Muted => Ladder.Secondary;
    private static uint Orange => Ladder.Accent;
    private static uint Ember => Ladder.Well;
    private const int SeasonDays = 150;
    private static readonly long SeasonOrigin = new DateTime(2026, 8, 5).Ticks / TimeSpan.TicksPerDay;
    private static int mode, sortMode, roleFilter;
    private static string query = "";
    private static TMP_InputField search;
    private static float searchAt;
    private static string pendingQuery = "";
    private static string[] roles = { "" };
    private static GameObject ranking;
    private static TMP_Text countText, pageText, emptyText;
    private static GameObject backButton, nextButton;
    private static readonly List<RankingRow> rowPool = new();
    private sealed class RankingRow
    {
        public GameObject Root, Images, Challenger, LevelPlate;
        public TMP_Text Rank, Nick, Club, Level, Elo;
        public UnityEngine.UI.RawImage[] ChallengerRank;
        public UnityEngine.UI.Image RootImage, Divider, Hover, ChallengerFill, LevelIcon;
        public Player Player;
    }
    private static readonly string[] Regions = { "", "EU", "NA", "SA", "SEA", "OCE", "OTHER" };
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
        { ["donk"] = "donk666", ["dem0n"] = "dem0nnnnnnnn", ["kyousuke"] = "CEMEN_BAKIN", ["npl"] = "nipl", ["Magnojez"] = "Magnojezzz", ["KAD1M"] = "kad1mcs", ["tired73"] = "tired7373" };

    private static string[] countries;
    private static int countryIndex, regionIndex, seasonOffset;
    private static Player selected;
    private static readonly List<(UnityEngine.UI.Image Image, GameObject Initial)> pendingImages = new();
    private static readonly Dictionary<string, Sprite> imageCache = new(StringComparer.Ordinal);
    private static Func<string, string> imageLook;
    private static int imageHits, imageLoads;
    private static Func<ImageLoaderType, string, Sprite> cachedImage;
    private static Func<string, string> countryCode, countryRegion;
    private static Player[] filtered;
    private static (int Country, int Region, int Season, int Age, int Elo, int Mode, int Sort, int Role, string Query) filterKey;

    private sealed record Player(string Id, string Nick, string Club, int Age, int Elo, int Level, string Country, string Region, float Rating, float Potential, float Onset, float Peak, string Role, int GlobalRank = 0, bool DatabasePlayer = false, long TournamentFrom = 0, long TournamentUntil = 0);
    private static readonly int[] LevelThresholds = { 501, 751, 901, 1051, 1201, 1351, 1531, 1751, 2001 };
    private static int LevelFor(int elo) => 1 + LevelThresholds.Count(threshold => elo >= threshold);
    private const string WindowKey = "bonefaceit";
    private static List<IntPtr> panelClicks = new();
    private static List<IntPtr> retainedClicks;
    private static readonly List<(object Picker, string[] Options)> pickers = new();
    private static readonly List<GameObject> modeButtons = new();
    private static Action<string> openPlayer;
    private static EmSkinUi ui;
    private static GameObject panel;
    private static HomeWindow window;
    private static MainWindows owner;
    private static Texture2D icon;
    private static Transform host;
    private static GameObject sidebarRoot;
    private static IntPtr sidebarRootPtr;
    private static IList sidebarItems;
    private static TMP_Text sidebarHeading;
    private static RectTransform sidebarFaceitRt, sidebarItemsRt;
    private static float sidebarFittedH = -1f;
    private static readonly List<(RectTransform rt, float top, float h, bool isHeader)> sidebarUpperBase = new();
    private static Player[] leaderboard = Array.Empty<Player>();
    private static (IntPtr Database, string Slot, long Day) snapshot;
    private static int page;
    private static readonly int[] AgeLimits = { 0, 18, 20, 23, 25, 30 };
    private static readonly int[] EloLimits = { 0, 1000, 1500, 2000, 2500, 3000, 3500, 4000 };
    private static int ageFilter, eloFilter;

    internal static void Attach(EmSkinUi skin, Harmony harmony)
    {
        Close();
        if (window != null) UnityEngine.Object.Destroy(window.gameObject);
        owner = null;
        window = null;
        host = null;
        snapshot = default;
        leaderboard = Array.Empty<Player>();
        ui = skin;
        PrepareBadgeIcons();
        PrepareMapIcons();
        FaceitCareerData.Bind(ui);
        openPlayer = AccessTools.Method(ui.Type("Nav"), "Player", new[] { typeof(string) }).CreateDelegate<Action<string>>();
        cachedImage = AccessTools.Method(ui.Type("LogoKit"), "Cached").CreateDelegate<Func<ImageLoaderType, string, Sprite>>();
        imageLook = AccessTools.Method(ui.Type("PhotoSwap"), "LookOf").CreateDelegate<Func<string, string>>();
        var geography = ui.Type("Countries");
        countryCode = AccessTools.Method(geography, "Code").CreateDelegate<Func<string, string>>();
        countryRegion = AccessTools.Method(geography, "Region").CreateDelegate<Func<string, string>>();
        var sidebar = ui.Type("Sidebar");
        HarmonyMethod Hook(string name) => new(typeof(FaceitScouting), name);
        harmony.Patch(AccessTools.Method(sidebar, "Build"), postfix: Hook(nameof(AddSidebarEntry)));
        harmony.Patch(AccessTools.Method(sidebar, "Tick"), postfix: Hook(nameof(SyncSidebarLayout)));
        harmony.Patch(AccessTools.Method(ui.Type("Header"), "Title"), prefix: Hook(nameof(ResetFaceitHeader)), postfix: Hook(nameof(RefreshFaceitHeader)));
        harmony.Patch(AccessTools.Method(typeof(MainWindows), "SwitchWindows", new[] { typeof(string) }), prefix: Hook(nameof(Navigate)));
        harmony.Patch(AccessTools.Method(typeof(MainWindows), "Show", new[] { typeof(Windows) }), postfix: Hook(nameof(Shown)));
        harmony.Patch(AccessTools.Method(typeof(HomeWindow), "Renew"), prefix: Hook(nameof(Renew)));
        harmony.Patch(AccessTools.Method(typeof(HomeWindow), "GetFirstTitle"), prefix: Hook(nameof(Title)));
        harmony.Patch(AccessTools.Method(typeof(HomeWindow), "GetSecondTitle"), prefix: Hook(nameof(Subtitle)));
    }

    private static void AddSidebarEntry(GameObject ____root, IList ____items)
    {
        if (____root == null || ____items == null) return;
        try
        {
            ((IDictionary)ui.Static("Sidebar", "Fallback"))[WindowKey] = "FACEIT";
            var icons = (IDictionary)ui.Static("Sidebar", "_icons");
            if (icon == null) icon = MakeLogo();
            icons["nav-" + WindowKey] = icon;
            // EMSkin enlarges its glow layer. Reusing the sharp mark there draws
            // a second offset silhouette on selection, so leave that layer empty.
            icons["nav-" + WindowKey + "-glow"] = null;
            sidebarUpperBase.Clear();
            for (int c = 0; c < ____root.transform.childCount; c++)
            {
                var child = ____root.transform.GetChild(c);
                if (child == null || child.name == "Edge" || child.name == "Crest") continue;
                var rt = child.GetComponent<RectTransform>();
                if (rt == null || rt.anchorMin.y < 0.5f) continue;
                float top = -rt.anchoredPosition.y;
                if (top < 80f) continue;
                float h = rt.sizeDelta.y > 0f ? rt.sizeDelta.y : (rt.rect.height > 0f ? rt.rect.height : (child.name.StartsWith("G", StringComparison.Ordinal) ? 16f : 40f));
                sidebarUpperBase.Add((rt, top, h, child.name.StartsWith("G", StringComparison.Ordinal)));
            }
            sidebarUpperBase.Sort((a, b) => a.top.CompareTo(b.top));
            sidebarHeading = ui.Text(____root, "GFaceit", TournamentBulletins.Russian ? "ДРУГОЕ" : "OTHER", 10.5f,
                true, ui.Colour("DimText"));
            sidebarHeading.characterSpacing = 13f;
            ui.Place(sidebarHeading, 24, 900f, 184, 16);
            var entry = ui.Call("Sidebar", "NewItem", WindowKey, 920f);
            var glow = EmSkinUi.Field<UnityEngine.UI.RawImage>(entry, "Glow");
            if (glow != null) glow.enabled = false;
            sidebarFaceitRt = EmSkinUi.Field<GameObject>(entry, "Go")?.GetComponent<RectTransform>();
            ____items.Insert(____items.Count - 1, entry);
            InventoryShop.AddSidebar(ui, ____items, 960f);
            var itemsEntry = ____items.Count >= 2 ? ____items[____items.Count - 2] : null;
            sidebarItemsRt = itemsEntry != null && EmSkinUi.Field<string>(itemsEntry, "Key") != WindowKey
                ? EmSkinUi.Field<GameObject>(itemsEntry, "Go")?.GetComponent<RectTransform>()
                : ____root.transform.Find("Nav-boneitems")?.GetComponent<RectTransform>();
            sidebarRoot = ____root;
            sidebarRootPtr = ____root.Pointer;
            sidebarItems = ____items;
            sidebarFittedH = -1f;
            ApplySidebarFit();
        }
        catch (Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/FACEIT] Sidebar: " + e.Message); }
    }

    private static void SyncSidebarLayout()
    {
        if (sidebarRoot == null || sidebarRoot.Pointer != sidebarRootPtr || sidebarItems == null) return;
        float h = sidebarRoot.GetComponent<RectTransform>()?.rect.height ?? 0f;
        if (h < 200f || Math.Abs(h - sidebarFittedH) <= 0.5f) return;
        try { ApplySidebarFit(); }
        catch (Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/FACEIT] Sidebar sync: " + e.Message); }
    }

    private static void ApplySidebarFit()
    {
        if (sidebarRoot == null || sidebarItems == null) return;
        float rootH = sidebarRoot.GetComponent<RectTransform>()?.rect.height ?? 0f;
        if (rootH < 200f) rootH = sidebarRoot.transform.parent?.GetComponent<RectTransform>()?.rect.height ?? 0f;
        if (rootH < 200f) rootH = sidebarRoot.GetComponentInParent<Canvas>()?.GetComponent<RectTransform>()?.rect.height ?? 0f;
        if (rootH < 200f) rootH = Screen.height;
        sidebarFittedH = rootH;

        float y = 84f;
        foreach (var u in sidebarUpperBase)
            y = Math.Max(y, u.top + u.h);

        float settingsTop = rootH - 56f;
        foreach (var item in sidebarItems)
        {
            if (EmSkinUi.Field<string>(item, "Key") != "settings") continue;
            var sRect = EmSkinUi.Field<GameObject>(item, "Go")?.GetComponent<RectTransform>();
            if (sRect != null)
            {
                float sH = sRect.sizeDelta.y > 0f ? sRect.sizeDelta.y : (sRect.rect.height > 0f ? sRect.rect.height : 40f);
                settingsTop = rootH - (sRect.anchoredPosition.y + (1f - sRect.pivot.y) * sH);
            }
            break;
        }

        float maxBottom = settingsTop - 10f;
        const float blockHeight = 114f;
        float gapBeforeOther = 42f;
        if (y + gapBeforeOther + blockHeight > maxBottom)
        {
            float spare = maxBottom - blockHeight - y;
            if (spare >= 12f)
            {
                gapBeforeOther = spare;
                RestoreSidebarUpper();
            }
            else
            {
                gapBeforeOther = 12f;
                float targetUpperBottom = maxBottom - blockHeight - gapBeforeOther;
                int headers = sidebarUpperBase.Count(u => u.isHeader);
                float neededShrink = Math.Max(0f, y - targetUpperBottom);
                float perHeaderTrim = headers > 0 ? Math.Min(12f, neededShrink / headers) : 0f;
                float remainingShrink = Math.Max(0f, neededShrink - perHeaderTrim * headers);
                float span = Math.Max(1f, y - 84f - perHeaderTrim * headers);
                float scale = remainingShrink > 0f ? Math.Clamp((span - remainingShrink) / span, 0.72f, 1f) : 1f;
                float shift = 0f;
                foreach (var u in sidebarUpperBase)
                {
                    if (u.isHeader) shift += perHeaderTrim;
                    if (u.rt == null) continue;
                    float newTop = 84f + (u.top - shift - 84f) * scale;
                    u.rt.anchoredPosition = new Vector2(u.rt.anchoredPosition.x, -newTop);
                    if (!u.isHeader)
                    {
                        float targetH = scale < 0.999f && u.h > 28f ? Math.Max(28f, (float)Math.Floor(u.h * scale)) : u.h;
                        u.rt.sizeDelta = new Vector2(u.rt.sizeDelta.x, targetH);
                    }
                }
                y = targetUpperBottom;
            }
        }
        else
        {
            RestoreSidebarUpper();
        }

        y += gapBeforeOther;
        BetterPlugin.Instance.Log.LogInfo($"[Better/FACEIT] Sidebar fit: rootH={rootH:0}, settingsTop={settingsTop:0}, startY={y:0}, itemsBottom={y + blockHeight:0}");
        if (sidebarHeading != null) ui.Place(sidebarHeading, 24, y + 14, 184, 16);
        if (sidebarFaceitRt != null) sidebarFaceitRt.anchoredPosition = new Vector2(sidebarFaceitRt.anchoredPosition.x, -(y + 34));
        if (sidebarItemsRt != null) sidebarItemsRt.anchoredPosition = new Vector2(sidebarItemsRt.anchoredPosition.x, -(y + 74));
    }

    private static void RestoreSidebarUpper()
    {
        foreach (var u in sidebarUpperBase)
        {
            if (u.rt == null) continue;
            u.rt.anchoredPosition = new Vector2(u.rt.anchoredPosition.x, -u.top);
            if (!u.isHeader && Math.Abs(u.rt.sizeDelta.y - u.h) > 0.1f)
                u.rt.sizeDelta = new Vector2(u.rt.sizeDelta.x, u.h);
        }
    }

    // White alpha mask of the supplied mark, tinted by EMSkin on hover and selection.
    private static Texture2D MakeLogo()
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size, v = (y + .5f) / size;
                float lower = .5f - .38f * u;
                float upper = u < .73f ? .5f : .5f + (u - .73f) * 1.4f;
                texture.SetPixel(x, y, new Color(1, 1, 1, v >= lower && v <= upper ? 1 : 0));
            }
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.Apply(false, true);
        return texture;
    }

    private static bool Navigate(MainWindows __instance, string __0)
    {
        if (__0 != WindowKey) return true;
        if (__instance == null || __instance._windows == null || string.IsNullOrEmpty(SlotController.CurrentSlot)) return false;
        try
        {
            if (owner == null || owner.Pointer != __instance.Pointer || window == null)
            {
                Close();
                var parent = __instance.transform.Find("Windows");
                if (parent == null) return false;
                var root = ui.New("BoneFaceitWindow", parent, false);
                ui.Inset(root, 0, 0, 0, 0);
                window = root.AddComponent<HomeWindow>();
                if (window == null) { UnityEngine.Object.Destroy(root); return false; }
                owner = __instance;
                host = root.transform;
            }
            __instance._windows[WindowKey] = window;
            return true;
        }
        catch (Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/FACEIT] Navigation: " + e.Message); return false; }
    }

    private static bool IsFaceit(Windows value) => window != null && value != null && window.Pointer == value.Pointer;
    private static bool Renew(HomeWindow __instance)
    {
        if (!IsFaceit(__instance)) return true;
        if (snapshot.Day != GlobalValues.CurrentDate.Ticks / TimeSpan.TicksPerDay) Open();
        return false;
    }
    private static bool Title(HomeWindow __instance, ref string __result)
    {
        if (!IsFaceit(__instance)) return true;
        __result = "FACEIT";
        return false;
    }
    private static bool Subtitle(HomeWindow __instance, ref string __result)
    {
        if (!IsFaceit(__instance)) return true;
        __result = "";
        return false;
    }
    private static void Shown(Windows __0)
    {
        if (IsFaceit(__0)) Open();
        else if (panel != null) Close();
    }

    internal static void OpenPlayerProfile(string playerId)
    {
        var windows = MainWindows.Instance;
        if (windows == null || string.IsNullOrEmpty(playerId)) return;
        windows.SwitchWindows(WindowKey);
        if (panel == null || !panel.activeInHierarchy || !IsFaceit(windows._currentWindow)) return;
        var row = Array.Find(leaderboard, player => player.Id == playerId);
        if (row != null) OpenProfile(row);
    }

    private static void Open()
    {
        if (host == null || CalendarController.IsDayBeingComputed ||
            CalendarController.Instance?.IsDayInProgress == true) return;
        try
        {
            var players = DataBase<DataPlayers, DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
            if (players == null) return;
            long day = GlobalValues.CurrentDate.Ticks / TimeSpan.TicksPerDay;
            var key = (players.Pointer, SlotController.CurrentSlot, day);
            if (snapshot != key)
            {
                var view = liveLadder;
                bool reuseLive = view != null && ladderSlot == SlotController.CurrentSlot &&
                    view.Players != null && view.Players.Length > 0 && view.Day >= day - 1;
                var rows = reuseLive ? view.Players : CaptureLadderPlayers(players, day);
                var sorted = new Player[rows.Length];
                var eloMap = view?.Elo;
                for (int r = 0; r < rows.Length; r++)
                {
                    var row = rows[r];
                    int elo = eloMap != null && eloMap.TryGetValue(row.Id, out int liveElo) ? liveElo : row.Elo;
                    sorted[r] = elo == row.Elo ? row : row with { Elo = elo, Level = LevelFor(elo) };
                }
                Array.Sort(sorted, static (a, b) =>
                {
                    int cmp = b.Elo.CompareTo(a.Elo);
                    return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(a.Id, b.Id);
                });
                for (int r = 0; r < sorted.Length; r++)
                    sorted[r] = sorted[r] with { GlobalRank = r + 1 };
                leaderboard = sorted;

                var countrySet = new HashSet<string>(StringComparer.Ordinal);
                var roleSet = new HashSet<string>(StringComparer.Ordinal);
                for (int r = 0; r < sorted.Length; r++)
                {
                    if (sorted[r].Country.Length > 0) countrySet.Add(sorted[r].Country);
                    if (!string.IsNullOrEmpty(sorted[r].Role)) roleSet.Add(sorted[r].Role);
                }
                var previousCountry = countries != null && countryIndex < countries.Length ? countries[countryIndex] : "";
                bool ru = TournamentBulletins.Russian;
                var countryList = new List<string>(countrySet);
                countryList.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(CountryName(a, ru), CountryName(b, ru)));
                countryList.Insert(0, "");
                countries = countryList.ToArray();
                countryIndex = Math.Max(0, Array.IndexOf(countries, previousCountry));
                var roleList = new List<string>(roleSet);
                roleList.Sort(StringComparer.Ordinal);
                roleList.Insert(0, "");
                roles = roleList.ToArray();
                roleFilter = Math.Min(roleFilter, roles.Length - 1);
                filtered = null;
                snapshot = key;
            }
            selected = null;
            page = 0;
            Render();
        }
        catch (Exception e) { Close(); BetterPlugin.Instance.Log.LogWarning("[Better/FACEIT] " + e); }
    }

    // Career estimate based on current ability and match form. Rebuilt only when the ladder opens on a new game day.
    private static int Estimate(float rating, float potential, long date, int form, float impact = 0)
    {
        long season = SeasonOf(date);
        double strength = Math.Clamp(rating / 20.0, 0, 1);
        double reserve = Math.Max(0, potential - rating);
        double progress = Math.Clamp((date - (SeasonOrigin + season * SeasonDays) + 1) / (double)SeasonDays, 0, 1);
        double formAdjustment = Math.Clamp(form - 100, -50, 50) * (2 + strength * 14);
        double resultsAdjustment = float.IsFinite(impact) && impact > 0
            ? Math.Clamp(impact - 1, -.5f, .5f) * 900 * strength : 0;
        return Math.Max(100, (int)Math.Round(300 + strength * strength * (4400 + strength * strength * 900)
            + reserve * (22 + 20 * progress) + formAdjustment + resultsAdjustment));
    }
    private static void Render()
    {
        paintedTheme = (ui.Accent, ProfileCanvas);
        PrepareBadgeIcons();
        PrepareLadderArt();
        if (selected == null) Close(); else DestroyProfile();
        if (host == null) return;
        panel = ui.New("BoneFaceitScouting", host);
        ui.Inset(panel, 12, 12, 10, 12);
        ui.Dress(panel, Ladder.Page, Ladder.Line, 12).raycastTarget = true;
        var size = panel.GetComponent<RectTransform>().rect;
        if (selected != null) { RenderProfile(size.width, size.height); TickImages(); return; }

        float width = size.width, height = size.height;
        const float pad = Ladder.Pad;
        float inner = width - 2 * pad;
        ranking = panel;
        pickers.Clear(); modeButtons.Clear();
        var rows = Filtered();
        bool ru = TournamentBulletins.Russian;
        const float tabsTop = Ladder.TabsTop, filtersTop = tabsTop + Ladder.Tabs + Ladder.FilterGap;
        const float filtersRow2 = filtersTop + Ladder.ControlHeight + Ladder.FilterGap;
        const float rowsTop = filtersRow2 + Ladder.ControlHeight + Ladder.ControlsBottom;
        int pageSize = Math.Clamp((int)((height - rowsTop - Ladder.Header - 58) / Ladder.Row), 1, 24);
        int pages = Math.Max(1, (rows.Length + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 0, pages - 1);

        string[] modes = ru ? new[] { "Рейтинг", "Таланты", "Свободные агенты" } :
            new[] { "Ranking", "Talents", "Free agents" };
        float countWidth = Math.Min(Ladder.CountWidth, inner / 6);
        float tabWidth = Math.Min(Ladder.TabMaxWidth, (inner - 2 * countWidth - 16) / modes.Length);
        float start = pad;
        for (int i = 0; i < modes.Length; i++)
        {
            int value = i;
            modeButtons.Add(LadderTab("Mode" + i, modes[i], start + i * tabWidth, tabsTop, tabWidth,
                () => { mode = value; page = 0; UpdateRows(); }));
        }
        countText = LadderText(panel, "Total", "", width - pad - countWidth, tabsTop, countWidth, Ladder.Tabs,
            Ladder.SecondarySize, false, Ladder.Secondary, TextAlignmentOptions.MidlineRight);
        LadderFill(panel, "TabsDivider", pad, tabsTop + Ladder.Tabs, inner, 1, Ladder.Line);
        float gap = Ladder.FilterGap;
        float filterWidth = (Math.Min(inner - 24, 1104) - 4 * gap - Ladder.ResetWidth) / 5;
        float stride = filterWidth + gap;
        float toolbarWidth = 5 * filterWidth + 4 * gap + Ladder.ResetWidth;
        float searchWidth = toolbarWidth - 3 * stride;
        float filterX = pad + 12;
        CreateSearch(filterX, filtersTop, searchWidth, ru);
        LadderButton(panel, "Reset", ru ? "Сброс" : "Reset", filterX + toolbarWidth - Ladder.ResetWidth, filtersRow2,
            Ladder.ResetWidth, Ladder.ControlHeight, false, ResetFilters);
        long currentSeason = SeasonOf(snapshot.Day);
        int available = (int)Math.Clamp(currentSeason, 0, 100) + 1;
        seasonOffset = Math.Clamp(seasonOffset, 0, available - 1);
        var seasons = Enumerable.Range(0, available).Select(offset => SeasonLabel(currentSeason - offset, ru, offset == 0)).ToArray();
        Picker("Season", seasons, seasonOffset, filterX + searchWidth + gap, filtersTop, filterWidth, index => seasonOffset = index);
        var labels = countries.Select(country => CountryName(country, ru)).ToArray();
        labels[0] = ru ? "Все страны" : "All countries";
        Picker("Country", labels, countryIndex, filterX + searchWidth + gap + stride, filtersTop, filterWidth, index => countryIndex = index);
        Picker("Region", ru
            ? new[] { "Все регионы", "Европа", "Северная Америка", "Южная Америка", "Юго-Восточная Азия", "Океания", "Другие регионы" }
            : new[] { "All regions", "Europe", "North America", "South America", "Southeast Asia", "Oceania", "Other regions" },
            regionIndex, filterX + searchWidth + gap + 2 * stride, filtersTop, filterWidth, index => regionIndex = index);

        Picker("Age", AgeLimits.Select(value => value == 0 ? (ru ? "Любой возраст" : "Any age") : (ru ? "Возраст до " : "Age up to ") + value).ToArray(),
            ageFilter, filterX, filtersRow2, filterWidth, index => ageFilter = index);
        Picker("Elo", EloLimits.Select(value => value == 0 ? (ru ? "Любой Elo" : "Any Elo") : (ru ? "Elo от " : "Elo from ") + value).ToArray(),
            eloFilter, filterX + stride, filtersRow2, filterWidth, index => eloFilter = index);
        var roleLabels = (string[])roles.Clone();
        roleLabels[0] = ru ? "Все роли" : "All roles";
        Picker("Role", roleLabels, roleFilter, filterX + 2 * stride, filtersRow2, filterWidth, index => roleFilter = index);
        Picker("Sort", ru ? new[] { "По Elo", "По потенциалу", "По возрасту", "По силе" } :
            new[] { "By Elo", "By potential", "By age", "By ability" },
            sortMode, filterX + 3 * stride, filtersRow2, 2 * filterWidth, index => sortMode = index);
        ladderTableWidth = inner;
        var columns = new LadderColumns(inner);
        var table = LadderFill(panel, "Table", pad, rowsTop, inner, Ladder.Header, Ladder.HeadBg).gameObject;
        LadderText(table, "RankHeading", ru ? "Место" : "Rank", Ladder.RankX, 0, 56, Ladder.Header, Ladder.NormalSize, false, Ladder.Heading);
        LadderText(table, "PlayerHeading", ru ? "Игрок" : "Player", Ladder.PlayerX, 0, 100, Ladder.Header, Ladder.NormalSize, true, Ladder.Heading);
        LadderText(table, "CountryHeading", ru ? "Страна" : "Country", columns.Country - columns.CountryWidth / 2, 0, columns.CountryWidth,
            Ladder.Header, Ladder.NormalSize, true, Ladder.Heading);
        LadderText(table, "LevelHeading", ru ? "Уровень" : "Level", columns.Skill - 72, 0, 144,
            Ladder.Header, Ladder.NormalSize, true, Ladder.Heading, TextAlignmentOptions.Midline);
        LadderText(table, "EloHeading", "Elo", columns.Elo - columns.EloWidth / 2, 0, columns.EloWidth,
            Ladder.Header, Ladder.NormalSize, true, Ladder.Heading, TextAlignmentOptions.MidlineRight);
        emptyText = LadderText(panel, "Empty", ru ? "По этим фильтрам игроков нет" : "No players match these filters",
            pad + Ladder.RankX, rowsTop + Ladder.Header, inner - 2 * Ladder.RankX, Ladder.Row, Ladder.NormalSize, false, Ladder.Secondary);

        for (int i = 0; i < pageSize; i++)
        {
            float rowTop = rowsTop + Ladder.Header + i * Ladder.Row;
            var row = new RankingRow { Root = LadderFill(panel, "Row" + i, pad, rowTop, inner, Ladder.Row, 0).gameObject };
            row.Hover = LadderFill(row.Root, "Hover", 0, 0, inner, Ladder.Row, Ladder.Hover);
            row.Hover.gameObject.SetActive(false);
            row.Divider = LadderFill(row.Root, "Divider", 0, Ladder.Row - 1, inner, 1, Ladder.Line);
            Bind(row.Root, () => { if (row.Player != null) OpenProfile(row.Player); });
            var rowButton = row.Root.GetComponent<UnityEngine.UI.Button>();
            ui.Call("UiClicks", "OnHover", rowButton, (Action<bool>)(on =>
            {
                row.Hover.gameObject.SetActive(on);
            }));
            row.Rank = LadderText(row.Root, "Rank", "", Ladder.RankX, 0, 56, Ladder.Row, Ladder.NormalSize, true, Ladder.Text);
            row.Nick = LadderText(row.Root, "Nick", "", Ladder.NickX, 8, columns.NickWidth, 20, Ladder.NormalSize, true, Ladder.Text);
            row.Club = LadderText(row.Root, "Club", "", Ladder.NickX, 28, columns.NickWidth, 16, Ladder.SecondarySize, false, Ladder.Secondary);
            row.LevelPlate = ui.New("LevelPlate", row.Root.transform);
            ui.Place(row.LevelPlate, 0, 0, Ladder.SkillSize, Ladder.SkillSize);
            ui.Dress(row.LevelPlate, Ladder.Well, Ladder.Line, 6).raycastTarget = false;
            row.LevelIcon = LadderFill(row.LevelPlate, "LevelIcon", 2, 2, Ladder.SkillSize - 4, Ladder.SkillSize - 4, uint.MaxValue);
            row.LevelIcon.preserveAspect = true;
            row.Level = LadderText(row.LevelPlate, "Level", "", 0, 0, Ladder.SkillSize, Ladder.SkillSize,
                Ladder.SecondarySize, true, Ladder.Text, TextAlignmentOptions.Midline);
            row.ChallengerFill = LadderFill(row.Root, "ChallengerBadge", 0, 0, 48, ChallengerHeight, uint.MaxValue);
            row.Challenger = row.ChallengerFill.gameObject;
            row.ChallengerRank = CreateChallengerNumber(row.Challenger);
            row.Elo = LadderText(row.Root, "Elo", "", columns.Elo - columns.EloWidth / 2, 0, columns.EloWidth, Ladder.Row,
                16, true, Ladder.Text, TextAlignmentOptions.MidlineRight);
            row.Elo.overflowMode = TextOverflowModes.Overflow;
            rowPool.Add(row);
        }
        float foot = height - Ladder.PageButton - pad;
        backButton = LadderButton(panel, "Back", "‹", pad + inner - 144, foot, Ladder.PageButton, Ladder.PageButton, true, () => { page--; UpdateRows(); });
        pageText = LadderText(panel, "Page", "", pad + inner - 112, foot, 80, Ladder.PageButton, Ladder.SecondarySize, false, Ladder.Secondary, TextAlignmentOptions.Midline);
        nextButton = LadderButton(panel, "Next", "›", pad + inner - Ladder.PageButton, foot, Ladder.PageButton, Ladder.PageButton, true, () => { page++; UpdateRows(); });
        UpdateRows();
    }

    private static void UpdateRows()
    {
        if (ranking == null || rowPool.Count == 0 || CalendarController.IsDayBeingComputed || CalendarController.Instance?.IsDayInProgress == true) return;
        PrepareLadderArt();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        imageHits = imageLoads = 0;
        var rows = Filtered();
        int size = rowPool.Count, pages = Math.Max(1, (rows.Length + size - 1) / size);
        page = Math.Clamp(page, 0, pages - 1);
        bool ru = TournamentBulletins.Russian;
        for (int i = 0; i < modeButtons.Count; i++)
        {
            var button = modeButtons[i];
            var label = button.transform.Find("Label").GetComponent<TMP_Text>();
            label.color = LadderColour(i == mode ? Ladder.Text : Ladder.Secondary);
            button.transform.Find("Underline").gameObject.SetActive(i == mode);
        }
        countText.text = rows.Length.ToString("N0", LadderNumber) + (ru ? " игроков" : " players");
        pageText.text = $"{page + 1} / {pages}";
        emptyText.gameObject.SetActive(rows.Length == 0);
        backButton.SetActive(page > 0);
        nextButton.SetActive(page + 1 < pages);
        float tableWidth = ladderTableWidth;
        var columns = new LadderColumns(tableWidth);
        for (int i = 0; i < size; i++)
        {
            int rank = page * size + i;
            var row = rowPool[i];
            row.Root.SetActive(rank < rows.Length);
            if (rank >= rows.Length) continue;
            var data = rows[rank];
            (row.RootImage ??= row.Root.GetComponent<UnityEngine.UI.Image>()).color = LadderColour(i % 2 == 1 ? Ladder.RowAlt : 0);
            if (row.Player?.Id != data.Id)
            {
                if (row.Images != null)
                {
                    row.Images.SetActive(false);
                    UnityEngine.Object.Destroy(row.Images);
                }
                row.Images = ui.New("Images", row.Root.transform);
                ui.Inset(row.Images, 0, 0, 0, 0);
                BuildLadderPortrait(row.Images, data, Ladder.Row);
                BuildLadderFlag(row.Images, data, columns, Ladder.Row, ru);
            }
            row.Player = data;
            row.Rank.text = (rank + 1).ToString();
            row.Nick.text = DisplayNick(data);
            string sub = $"{data.Club ?? (ru ? "Свободный агент" : "Free agent")} · {data.Age} · {data.Role}";
            if (mode == 1 || sortMode == 1)
            {
                var pObj = DataBase<DataPlayers, DataPlayer>.Get(data.Id);
                if (pObj != null && (FaceitCareerData.Known(pObj) || FaceitCareerData.Own(pObj)))
                {
                    var s = FaceitCareerData.View(pObj);
                    if (s.High > 0) sub += $" · {(ru ? "Потенциал" : "Potential")} {s.Low:0.#}–{s.High:0.#} / 5";
                }
                else
                {
                    string tier = data.Potential >= 18f ? (ru ? "Топ-талант" : "Generational")
                        : data.Potential >= 16.5f ? (ru ? "Высокий пот." : "High pot.") : (ru ? "Перспектива" : "Prospect");
                    sub += " · " + tier;
                }
            }
            row.Club.text = sub;
            int challengerRank = ChallengerRank(data);
            StyleLadderSkill(row, columns.Skill, Ladder.Row, challengerRank, data.Level, challengerRank > 0);
            row.Elo.text = data.Elo.ToString("N0", LadderNumber);
        }
        if (pendingImages.Count > 0) pendingImages.RemoveAll(item => item.Image == null);
        TickImages();
        BetterPlugin.Instance.Log.LogInfo($"[Better/FACEIT] Visible page ready in {clock.Elapsed.TotalMilliseconds:F1} ms; images loaded {imageLoads}, cached {imageHits}, pending {pendingImages.Count}.");
    }

    private static void CreateSearch(float x, float y, float width, bool ru)
    {
        var box = ui.New("Search", panel.transform);
        ui.Place(box, x, y, width, Ladder.ControlHeight);
        var image = ui.Dress(box, Ladder.Panel, Ladder.Line, Ladder.Radius);
        image.raycastTarget = true;
        var viewport = ui.New("TextArea", box.transform);
        ui.Inset(viewport, 12, Ladder.ControlHeight + 4, 0, 0);
        var text = LadderText(viewport, "Value", "", 0, 0, width, Ladder.ControlHeight, Ladder.NormalSize, false, Ladder.Text);
        var placeholder = LadderText(viewport, "Placeholder", ru ? "Ник, клуб или страна" : "Nick, club or country",
            0, 0, width, Ladder.ControlHeight, Ladder.NormalSize, false, Ladder.Placeholder);
        ui.Inset(text.gameObject, 0, 0, 0, 0);
        ui.Inset(placeholder.gameObject, 0, 0, 0, 0);
        search = box.AddComponent<TMP_InputField>();
        search.targetGraphic = image;
        search.textViewport = viewport.GetComponent<RectTransform>();
        search.textComponent = text;
        search.placeholder = placeholder;
        search.fontAsset = text.font;
        search.characterLimit = 64;
        search.text = query;
        search.onValueChanged.AddListener(Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction<string>>(
            (Action<string>)(value => { pendingQuery = value.Trim(); searchAt = Time.unscaledTime + .15f; })));
        LadderButton(box, "ClearSearch", "×", width - Ladder.ControlHeight, 0, Ladder.ControlHeight, Ladder.ControlHeight,
            false, () => search.text = "");
    }

    private static long SeasonOf(long day) => (long)Math.Floor((day - SeasonOrigin) / (double)SeasonDays);
    private static string SeasonLabel(long season, bool ru, bool current)
    {
        var start = new DateTime((SeasonOrigin + season * SeasonDays) * TimeSpan.TicksPerDay);
        return (ru ? "Сезон " : "Season ") + (season + 9) + " · " + start.ToString("MM.yyyy") +
            (current ? (ru ? " · текущий" : " · current") : "");
    }

    private static string RegionOf(string country)
    {
        string code = countryCode(country);
        if (code.Length == 0) return "OTHER";
        if (new[] { "IDN", "MYS", "THA", "VNM", "PHL", "SGP", "KHM", "LAO", "MMR", "BRN", "TLS" }.Contains(code)) return "SEA";
        return countryRegion(country) switch { "CIS" => "EU", "ASIA" or "MENA" => "OTHER", string region => region };
    }

    private static Player[] Filtered()
    {
        var key = (countryIndex, regionIndex, seasonOffset, ageFilter, eloFilter, mode, sortMode, roleFilter, query);
        if (filtered != null && filterKey == key) return filtered;
        string country = countries[countryIndex], region = Regions[regionIndex];
        int ageLimit = AgeLimits[ageFilter], eloLimit = EloLimits[eloFilter];
        var matches = leaderboard.Where(row => (country.Length == 0 || row.Country == country) &&
            (region.Length == 0 || row.Region == region) && (ageLimit == 0 || row.Age <= ageLimit) && (roleFilter == 0 || row.Role == roles[roleFilter]) &&
            (mode != 2 || row.Club == null) && (mode != 1 || (row.Age is >= 15 and <= 21 && row.Potential >= 15.5f && (row.Potential - row.Rating >= .8f || row.Age <= 19))) &&
            (query.Length == 0 || MatchesSearch(row)));
        if (seasonOffset > 0)
        {
            long past = SeasonOrigin + (SeasonOf(snapshot.Day) + 1 - seasonOffset) * SeasonDays - 1;
            matches = matches.Select(row =>
            {
                int elo = liveLadder != null && liveLadder.Seasons.TryGetValue(SeasonOf(past), out var archive) && archive.TryGetValue(row.Id, out int saved) ? saved : 0;
                return row with { Elo = elo, Level = 1 + LevelThresholds.Count(threshold => elo >= threshold) };
            }).Where(row => row.Elo > 0).OrderByDescending(row => row.Elo).ThenBy(row => row.Id, StringComparer.Ordinal);
        }
        matches = sortMode switch
        {
            1 => matches.OrderByDescending(TalentScore).ThenByDescending(row => row.Elo),
            2 => matches.OrderBy(row => row.Age).ThenByDescending(row => row.Elo),
            3 => matches.OrderByDescending(row => row.Rating).ThenByDescending(row => row.Elo),
            _ => matches.OrderByDescending(row => row.Elo).ThenBy(row => row.Id, StringComparer.Ordinal)
        };
        filterKey = key;
        return filtered = matches.Where(row => row.Elo >= eloLimit).ToArray();
    }

    private static float TalentScore(Player row) =>
        row.Potential + Math.Max(0, row.Potential - row.Rating) * .55f - row.Age * .32f - row.Onset * .04f;

    private static bool MatchesSearch(Player row) =>
        row.Nick.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        DisplayNick(row).Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        row.Club?.Contains(query, StringComparison.OrdinalIgnoreCase) == true ||
        row.Country.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        CountryName(row.Country, true).Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string DisplayNick(Player row) => Aliases.TryGetValue(row.Nick, out var alias) ? alias : row.Nick;

    private static void Picker(string id, string[] options, int index, float x, float y, float width, Action<int> changed)
    {
        Action<int> select = value => { changed(value); page = 0; UpdateRows(); };
        var picker = Activator.CreateInstance(ui.Type("UiPicker"), panel.transform, panel.transform, id,
            new List<string>(options), index, select, panelClicks);
        picker.GetType().GetProperty("FieldFill")?.SetValue(picker, Ladder.Panel);
        ui.CallOn(picker, "Place", x, y, width, Ladder.ControlHeight, x, y + Ladder.ControlHeight + 4);
        StyleLadderPicker(picker);
        pickers.Add((picker, options));
    }

    private static void ResetFilters()
    {
        ageFilter = eloFilter = countryIndex = regionIndex = seasonOffset = sortMode = roleFilter = page = 0;
        query = pendingQuery = "";
        searchAt = 0;
        search.SetTextWithoutNotify("");
        foreach (var item in pickers) ui.CallOn(item.Picker, "SetOptions", new List<string>(item.Options), 0);
        UpdateRows();
    }
    private static string CountryName(string country, bool russian) =>
        russian ? FaceitCountryNames.Russian(country, countryCode(country)) : country;

    private static void OpenProfile(Player row)
    {
        selected = row;
        retainedClicks = panelClicks;
        panelClicks = new();
        panel.SetActive(false);
        panel = null;
        scoutStatus = null;
        Render();
    }

    private static void Avatar(GameObject parent, Player row, float x, float y, float size)
    {
        var frame = ui.New("AvatarFrame", parent.transform);
        ui.Place(frame, x, y, size, size);
        ui.Dress(frame, Ladder.Well, Ladder.ControlLine, 10).raycastTarget = false;

        var clip = ui.New("PortraitClip", frame.transform);
        ui.Inset(clip, 1, 1, 1, 1);
        ui.Dress(clip, uint.MaxValue, 0, 10).raycastTarget = false;
        clip.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

        float inner = size - 2;
        var initial = Draw(clip, "Initial", row.Nick.Substring(0, 1).ToUpperInvariant(),
            0, 0, inner, inner, 32, true, Ladder.Secondary, TextAlignmentOptions.Center);
        var image = ImageSlot(clip, "Portrait", ImageLoaderType.PLAYER, row.Id,
            0, 0, inner, inner);
        bool ownFace = ui.Call("PhotoSwap", "OwnFace", row.Id) is true;
        ui.Call("Look", "FramePhoto", image, inner, ownFace, inner);
        // LogoKit may return a sprite resized for a small list row. Recover its source
        // and let EMSkin resample it for the profile's actual display size.
        if (image.sprite != null)
        {
            var source = ui.Call("Smooth", "Src", image.sprite) as Sprite ?? image.sprite;
            ui.Call("Smooth", "Set", image, source);
        }
        if (image.sprite != null) initial.gameObject.SetActive(false);
        else pendingImages.Add((image, initial.gameObject));
    }

    private static void Flag(GameObject parent, Player row, float x, float y)
    {
        if (row.Country.Length == 0) return;
        var clip = ui.New("FlagClip", parent.transform);
        ui.Place(clip, x, y, 23, 16);
        ui.Dress(clip, uint.MaxValue, 0, 3).raycastTarget = false;
        clip.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
        var image = ImageSlot(clip, "Flag", ImageLoaderType.FLAG, row.Country, 0, 0, 23, 16);
        if (image.sprite == null) pendingImages.Add((image, null));
    }

    private static UnityEngine.UI.Image ImageSlot(GameObject parent, string name, ImageLoaderType type, string id,
        float x, float y, float width, float height)
    {
        var node = ui.New(name, parent.transform);
        ui.Place(node, x, y, width, height);
        var image = node.AddComponent<UnityEngine.UI.Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        // Load the whole visible page before it is presented. No frame-by-frame queue,
        // no three-second deadline, and no global changes to the game's image pipeline.
        string key = ((int)type) + ":" + id + (type == ImageLoaderType.PLAYER ? "|" + SlotController.CurrentSlot + imageLook(id) : "");
        if (!imageCache.TryGetValue(key, out var sprite) || sprite == null || sprite.texture == null)
            sprite = cachedImage(type, id);
        if (sprite != null && sprite.texture != null)
        {
            image.sprite = sprite;
            imageCache[key] = sprite;
            imageHits++;
            return image;
        }
        image.enabled = false;
        var loader = node.AddComponent<ImageLoader>();
        loader._logo = image;
        loader._type = type;
        try
        {
            loader.Init(id, type, ignoreLoaded: false);
            imageLoads++;
            if (image.sprite != null && image.sprite.texture != null)
            {
                image.enabled = true;
                if (imageCache.Count >= 512) imageCache.Clear();
                imageCache[key] = image.sprite;
            }
        }
        catch (Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/FACEIT] Image " + id + ": " + e.Message); }
        return image;
    }
    private static uint RankColour(int rank) => rank switch
    {
        1 => 0xEDC878FF, 2 => 0xB8CBDDFF, 3 => 0xD99A7BFF, _ => Orange
    };

    private static void Badge(GameObject parent, Player row, int rank, float x, float y)
    {
        bool ranked = rank is > 0 and <= 1000 && (rank <= 3 || row.Level == 10);
        var badge = ui.New("SkillBadge", parent.transform);
        float width = ranked ? (rank >= 100 ? 74 : rank >= 10 ? 68 : 62) : 34;
        ui.Place(badge, x, y, width, 26);
        var picture = badge.AddComponent<UnityEngine.UI.Image>();
        int key = ranked ? Math.Min(rank, 4) : row.Level + 9;
        if (!badgeIcons.TryGetValue(key, out var badgeSprite) || !LadderArtAlive(badgeSprite))
        {
            PrepareBadgeIcons();
            badgeIcons.TryGetValue(key, out badgeSprite);
        }
        picture.sprite = badgeSprite;
        picture.preserveAspect = true;
        picture.raycastTarget = false;
        uint ink = ranked && rank <= 3 ? 0x101319FFu : 0xFFFFFFFFu;
        Draw(badge, "Value", ranked ? $"#{rank}" : row.Level.ToString(), 0, 0, ranked ? width - 22 : width, 26, 13, true,
            ink, TextAlignmentOptions.Center);
    }


    private static void RenderProfile(float width, float height)
    {
        ClearDetails();
        ui.Tint(panel.GetComponent<UnityEngine.UI.Image>(), ProfileCanvas);
        var row = selected;
        bool ru = TournamentBulletins.Russian;
        const float margin = 20, gap = 24, identityTop = 56, identityHeight = 244;
        float actionsWidth = Math.Clamp(width * .23f, 192, 256);
        Button("Leaderboard", ru ? "К списку игроков" : "Back to players", margin, 12, actionsWidth, 36, false, BackToRanking);
        var player = DataBase<DataPlayers, DataPlayer>.Get(row.Id);
        BuildProfileHero(row, player, actionsWidth, identityTop, identityHeight, ru);

        float y = identityTop + identityHeight + 12;
        bool profileAvailable = FaceitCareerData.CanOpenGameProfile(player);
        Button("GameProfile", profileAvailable ? (ru ? "Открыть профиль в игре" : "Open in-game profile")
                : (ru ? "Профиль закрыт: нет данных" : "Profile locked: no data"),
            margin, y, actionsWidth, 40, false, () =>
            {
                var target = DataBase<DataPlayers, DataPlayer>.Get(row.Id);
                if (FaceitCareerData.CanOpenGameProfile(target))
                {
                    openPlayer(row.Id);
                    return;
                }
                PopupCreator.Instance?.ShowInfoPopup(ru ? "Профиль недоступен" : "Profile unavailable",
                    ru ? "Для игрового профиля нужен пакет данных по региону игрока или полученный отчёт скаута. Публичная статистика FACEIT доступна без пакета."
                        : "An in-game profile requires a data package for the player's region or an existing scouting report. Public FACEIT statistics remain available without a package.");
            });
        y += 40;
        if (player != null)
        {
            bool watched = FaceitCareerData.InWatchlist(row.Id);
            Button("Watchlist", watched ? (ru ? "Убрать из списка" : "Remove from shortlist")
                    : (ru ? "Добавить в список" : "Add to shortlist"),
                margin, y, actionsWidth, 40, false, () => { FaceitCareerData.Toggle(row.Id); Render(); });
            y += 40;

            bool accessible = FaceitCareerData.Own(player) || FaceitCareerData.Known(player);
            string blocked = accessible ? FaceitCareerData.CantScout(player)
                : ru ? "Игрок недоступен: нужен пакет данных или полученный отчёт скаута." : "Player unavailable: a data package or scouting report is required.";
            if (string.IsNullOrEmpty(blocked))
            {
                Button("Scout", ru ? "Отправить скаута" : "Assign scout", margin, y, actionsWidth, 40, true, () =>
                {
                    string reason = FaceitCareerData.Own(player) || FaceitCareerData.Known(player)
                        ? FaceitCareerData.CantScout(player) : blocked;
                    scoutStatus = string.IsNullOrEmpty(reason) ? FaceitCareerData.Assign(player) switch
                    {
                        "" => ru ? "Задание скауту добавлено" : "Scout assignment added",
                        "already" => ru ? "Игрок уже в заданиях" : "Player already assigned",
                        string message => message
                    } : reason;
                    Render();
                });
                y += 40;
            }

            string note = scoutStatus ?? (FaceitCareerData.Known(player) || FaceitCareerData.Own(player)
                ? FaceitCareerData.Verdict(player) : blocked);
            if (!string.IsNullOrWhiteSpace(note))
            {
                var caption = Draw(panel, "ScoutStatus", note, margin + 12, y + 12, actionsWidth - 24, 64,
                    13, false, ProfileMuted, TextAlignmentOptions.TopLeft);
                caption.enableWordWrapping = true;
            }
        }

        const float contentTop = identityTop;
        float contentX = margin + actionsWidth + gap;
        float contentWidth = width - contentX - margin;
        float contentHeight = height - contentTop - 16;
        details = Card(panel, "FullPlayerResults", contentX, contentTop, contentWidth, contentHeight,
            ProfileSurface, ProfileEdge, 12);
        RenderResults(details, row, contentWidth, contentHeight);
    }

    private static void BuildProfileHero(Player row, DataPlayer player, float width, float top, float height, bool ru)
    {
        string team = player?.TeamId;
        const float inset = 16;
        const float portrait = 128;
        float inner = width - 2 * inset;
        var hero = Card(panel, "ProfileIdentity", 20, top, width, height, ProfileSurface, ProfileEdge, 12);
        var backdrop = Card(hero, "PortraitBackdrop", (width - portrait) / 2, inset, portrait, portrait, ProfilePortrait, 0, 8);
        backdrop.AddComponent<UnityEngine.UI.RectMask2D>();
        var logos = Activator.CreateInstance(ui.Type("LogoKit"), nonPublic: true);
        var photo = ui.Call("Look", "NewPhoto", backdrop.transform, "ProfilePortrait", logos);
        ui.Call("Look", "PlacePhoto", photo, 0f, 0f, portrait);
        ui.Call("Look", "SetPhoto", photo, logos, row.Id, ProfilePortrait, team);
        profileLogoTick = AccessTools.Method(ui.Type("LogoKit"), "Tick", new[] { typeof(bool) }).CreateDelegate<Action<bool>>(logos);
        profileLogoTick(true);

        Draw(hero, "Nick", DisplayNick(row), inset, 156, inner, 40, 26, true, uint.MaxValue, TextAlignmentOptions.Midline);
        float clubX = inset;
        if (!string.IsNullOrEmpty(team))
        {
            var logo = ImageSlot(hero, "TeamLogo", ImageLoaderType.TEAM, team, inset, 209, 20, 20);
            if (logo.sprite == null) pendingImages.Add((logo, null));
            clubX += 28;
        }
        Draw(hero, "Club", (row.Club ?? (ru ? "Свободный агент" : "Free agent")) + " · " + row.Role,
            clubX, 204, width - inset - clubX, 28, 14, false, ProfileMuted);
    }
    private static Action<bool> profileLogoTick;
    private static string scoutStatus;
    private static (uint Accent, uint Page) paintedTheme;

    private static void Stat(string id, float x, float width, string value, string label)
    {
        var tile = Block(id, x, 203, width, 74, ui.Colour("Card"));
        Draw(tile, "Value", value, 12, 7, width - 24, 36, 27, true, Orange);
        Draw(tile, "Label", label, 12, 44, width - 24, 22, 12, true, Muted);
    }

    internal static void TickFrame()
    {
        if (panel == null || !panel.activeInHierarchy) return;
        if (paintedTheme != (ui.Accent, ProfileCanvas))
        {
            var viewedMatch = matchWindow != null ? themedMatch : null;
            Render();
            if (viewedMatch != null) OpenMatch(viewedMatch, 0);
            return;
        }
        if (selected != null && pendingPublicProfile?.IsCompleted == true)
        {
            pendingPublicProfile = null;
            Render();
        }
        if (selected != null) profileLogoTick?.Invoke(true);
        TickImages();
    }

    internal static void TickImages()
    {
        TickLadder();
        FitMapBackgrounds();
        TickProfilePeriod();
        if (selected == null && searchAt > 0 && search != null && Time.unscaledTime >= searchAt && !CalendarController.IsDayBeingComputed && CalendarController.Instance?.IsDayInProgress != true)
        {
            searchAt = 0;
            query = pendingQuery;
            page = 0;
            UpdateRows();
        }
        if (pendingImages.Count == 0 || panel == null || !panel.activeInHierarchy) return;
        for (int i = pendingImages.Count - 1; i >= 0; i--)
        {
            var item = pendingImages[i];
            if (item.Image != null && item.Image.sprite == null)
            {
                continue;
            }
            if (item.Image != null) item.Image.enabled = true;
            if (item.Initial != null) item.Initial.SetActive(false);
            pendingImages.RemoveAt(i);
        }
    }
    private static GameObject Block(string id, float x, float y, float width, float height, uint fill, uint? border = null)
    {
        var go = ui.New(id, panel.transform);
        ui.Place(go, x, y, width, height);
        ui.Dress(go, fill, border ?? Border, id.StartsWith("Row", StringComparison.Ordinal) ? 8 : 12).raycastTarget = false;
        return go;
    }

    private static TMP_Text Draw(GameObject parent, string id, string value, float x, float y, float width, float height,
        int size, bool bold, uint colour = uint.MaxValue, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        uint ink = colour == uint.MaxValue ? Ladder.Text : colour;
        var text = ui.Text(parent, id, value, size, bold, ink, align);
        if (selected != null)
        {
            text.enableAutoSizing = false;
            ui.Call("Fonts", "SetSize", text, (float)size);
        }
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        ui.Place(text, x, y, width, height);
        return text;
    }

    private static void Button(string id, string label, float x, float y, float width, float height, bool accent, Action action)
    {
        var go = Card(panel, id, x, y, width, height, ProfileCanvas, 0, 8);
        var fill = go.GetComponent<UnityEngine.UI.Image>();
        LadderFill(go, "Divider", 12, height - 1, width - 24, 1, ProfileEdge);
        Draw(go, "Label", label, 12, 0, width - 24, height, 14, false, accent ? ProfileOrange : Ladder.Text);
        Bind(go, action);
        var button = go.GetComponent<UnityEngine.UI.Button>();
        ui.Call("UiClicks", "OnHover", button,
            (Action<bool>)(hovered => fill.color = LadderColour(hovered ? ProfileSurface : ProfileCanvas)));
    }
    private static void Bind(GameObject go, Action action)
    {
        go.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
        var button = go.AddComponent<UnityEngine.UI.Button>();
        button.transition = UnityEngine.UI.Selectable.Transition.None;
        ui.Call("UiClicks", "OnClick", button, action);
        CareerClicks.Bind(button, action);
        panelClicks.Add(button.Pointer);
    }
    private static void BackToRanking()
    {
        ClearDetails();
        DestroyProfile();
        selected = null;
        panelClicks = retainedClicks;
        retainedClicks = null;
        panel = ranking;
        panel.SetActive(true);
        UpdateRows();
    }

    private static void DestroyProfile()
    {
        profileLogoTick = null;
        pendingPublicProfile = null;
        ui?.Forget(panelClicks);
        if (panel == null) return;
        panel.SetActive(false);
        UnityEngine.Object.Destroy(panel);
        panel = null;
    }
    private static void Close()
    {
        ResetFaceitHeader();
        profileLogoTick = null;
        pendingPublicProfile = null;
        ClearDetails();
        if (retainedClicks != null)
        {
            ui?.Forget(retainedClicks);
            retainedClicks = null;
            if (ranking != null) UnityEngine.Object.Destroy(ranking);
        }
        ranking = null;
        search = null;
        searchAt = 0;
        rowPool.Clear();
        pendingImages.Clear();
        ui?.Forget(panelClicks);
        if (panel == null) return;
        panel.SetActive(false);
        UnityEngine.Object.Destroy(panel);
        panel = null;
    }


    private static Player[] CaptureLadderPlayers(Il2CppSystem.Collections.Generic.List<DataPlayer> players, long day, int offset = 0, int limit = int.MaxValue)
    {
                if (offset == 0) CaptureTournamentActivity(day);
                var clubs = new Dictionary<string, string>(StringComparer.Ordinal);
                var rows = new List<Player>(Math.Min(players.Count, limit));
                var nations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = offset, count = (int)Math.Min(players.Count, (long)offset + limit); i < count; i++)
                {
                    var player = players[i];
                    if (player == null || player.Retired) continue;
                    string id = player.Id, nick = player.Nick;
                    if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(nick)) continue;
                    string clubId = player.TeamId ?? "";
                    if (!clubs.TryGetValue(clubId, out string club))
                    {
                        club = clubId.Length == 0 ? null : DataBase<DataTeams, DataTeam>.Get(clubId)?.Nick;
                        clubs.Add(clubId, club);
                    }
                    float rating = FaceitCareerData.Strength(player);
                    var (potential, onset, peak) = FaceitCareerData.Growth(player);
                    var overall = DataBase<PlayerStatsDatabase, EntityStats>.Get(id)?.OverAll;
                    float impact = overall?.ImpactRatingHistory?.CurrentValue ?? 0;
                    int elo = InitialFaceitElo(nick, rating, potential, day);
                    int level = LevelFor(elo);
                    string country = player.Country ?? "";
                    if (!nations.TryGetValue(country, out string region))
                        nations[country] = region = RegionOf(country);
                    var row = new Player(id, nick, club, player.Age, elo, level, country, region, rating, potential, onset, peak, player.MainRole.ToString(), DatabasePlayer: FaceitCareerData.DatabasePlayer(player));
                    if (!importedFaceitElo.ContainsKey(DisplayNick(row))) elo = Math.Max(elo, TalentBaseline(row));
                    tournamentActivity.TryGetValue(id, out var activity);
                    rows.Add(row with { Elo = elo, Level = LevelFor(elo), TournamentFrom = activity.From, TournamentUntil = activity.Until });
                }

        return rows.ToArray();
    }
}












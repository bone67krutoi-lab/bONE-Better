using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

// Fixes broken offer negotiation fast-paths on current game builds, pre-parses
// EMSkin MapPools files asynchronously during career load, and raises the PlayerStatsData
// warmup budget so post-cover background catches up promptly.
internal static class CareerSpeedOptimizer
{
    private readonly record struct ParsedMap(
        DateTime Date, string A, string B, MapType Map, bool AWon,
        int ACtW, int ACtP, int ATW, int ATP, int BCtW, int BCtP, int BTW, int BTP);

    private sealed class ParsedPoolFile
    {
        public string Path;
        public long HeaderDayTicks;
        public int MatchGroupsCount;
        public List<(string Id, List<ParsedMap> Maps)> Events = new();
        public Dictionary<string, List<ParsedMap>> ByMatch = new(StringComparer.Ordinal);
    }

    private static Task<ParsedPoolFile> preparseTask;
    private static string preparsePath;
    private static Func<string> keptFileFn;
    private static FieldInfo eventsField, byMatchField, keptLoadedField;
    private static FieldInfo evIdField, evDoneField, evMapsField;
    private static Func<object> makeEv;
    private static Func<DateTime, string, string, MapType, bool, int, int, int, int, int, int, int, int, object> makeMapRes;
    private static FieldInfo statsReadyField;

    // Watch-then-fast O(1) active negotiation index (repairs EMSkin FastOffers' renamed methods).
    private static readonly object indexLock = new();
    private static (long Act, IntPtr C, int CV, int CC, IntPtr T, int TV, int TC, IntPtr CT, int CTV, int CTC) offerVersion;
    private static readonly HashSet<string> activeNegotiationUserIds = new(StringComparer.Ordinal);
    private static readonly HashSet<string> allOfferAndTransferUserIds = new(StringComparer.Ordinal);
    private static int verifyDataOffers, verifyAiRules, verifyForUser;
    private static volatile bool disabledDataOffers, disabledAiRules, disabledForUser;
    private static bool fastDataOffers, fastAiRules, fastForUser;
    [ThreadStatic] private static int bypassDepth;

    internal static void Attach(EmSkinUi ui, Harmony harmony)
    {
        AttachNegotiationIndex(harmony);
        AttachMapPoolPrewarm(ui, harmony);
        AttachStatsWarmup(ui, harmony);
    }

    private static void AttachNegotiationIndex(Harmony harmony)
    {
        verifyDataOffers = verifyAiRules = verifyForUser = 0;
        disabledDataOffers = disabledAiRules = disabledForUser = false;
        fastDataOffers = fastAiRules = fastForUser = false;

        var m1 = AccessTools.Method(typeof(DataOffers), "HasActiveNegotiations", new[] { typeof(DataUser) });
        if (m1 != null)
            harmony.Patch(m1, prefix: new HarmonyMethod(typeof(CareerSpeedOptimizer), nameof(CheckDataOffersNegotiations)));

        var m2 = AccessTools.Method(typeof(AiMarketRules), "HasActiveNegotiations", new[] { typeof(DataUser) });
        if (m2 != null)
            harmony.Patch(m2, prefix: new HarmonyMethod(typeof(CareerSpeedOptimizer), nameof(CheckAiRulesNegotiations)));

        var m3 = AccessTools.Method(typeof(AiMarketRules), "HasActiveNegotiationsForUser", new[] { typeof(string) });
        if (m3 != null)
            harmony.Patch(m3, prefix: new HarmonyMethod(typeof(CareerSpeedOptimizer), nameof(CheckAiRulesNegotiationsForUser)));
    }

    private static bool IsUserInActiveNegotiationsFast(string userId, bool includeAgreedTransfers)
    {
        if (string.IsNullOrEmpty(userId)) return false;
        lock (indexLock)
        {
            var co = DataOffers.ContractOffers;
            var to = DataOffers.TransferOffers;
            var ct = DataOffers.ContractTransfers;
            var cur = (
                DataOffers.OfferActivityVersion,
                co?.Pointer ?? IntPtr.Zero, co?._version ?? 0, co?.Count ?? 0,
                to?.Pointer ?? IntPtr.Zero, to?._version ?? 0, to?.Count ?? 0,
                ct?.Pointer ?? IntPtr.Zero, ct?._version ?? 0, ct?.Count ?? 0);
            if (cur != offerVersion)
            {
                activeNegotiationUserIds.Clear();
                allOfferAndTransferUserIds.Clear();
                CollectActive(co, activeNegotiationUserIds, onlyActiveFlag: true);
                CollectActive(to, activeNegotiationUserIds, onlyActiveFlag: true);
                allOfferAndTransferUserIds.UnionWith(activeNegotiationUserIds);
                CollectActive(ct, allOfferAndTransferUserIds, onlyActiveFlag: true);
                offerVersion = cur;
            }
            return includeAgreedTransfers
                ? allOfferAndTransferUserIds.Contains(userId)
                : activeNegotiationUserIds.Contains(userId);
        }
    }

    private static void CollectActive(Il2CppSystem.Collections.Generic.List<ContractOffer> list, HashSet<string> target, bool onlyActiveFlag)
    {
        if (list == null) return;
        int n = list.Count;
        for (int i = 0; i < n; i++)
        {
            var o = list[i];
            if (o != null && (!onlyActiveFlag || o.IsActiveNegolations) && !string.IsNullOrEmpty(o.UserId))
                target.Add(o.UserId);
        }
    }

    private static bool CheckDataOffersNegotiations(DataUser __0, ref bool __result)
    {
        if (bypassDepth > 0 || disabledDataOffers) return true;
        if (__0 == null) { __result = false; return false; }
        string id = __0.Id;
        bool ours = IsUserInActiveNegotiationsFast(id, includeAgreedTransfers: false);
        int count = Interlocked.Increment(ref verifyDataOffers);
        if (fastDataOffers && (count % 500) != 0)
        {
            __result = ours;
            return false;
        }
        bypassDepth++;
        bool native;
        try { native = DataOffers.HasActiveNegotiations(__0); }
        finally { bypassDepth--; }
        if (native != ours)
        {
            disabledDataOffers = true;
            BetterPlugin.Instance.Log.LogInfo($"[Better/Perf] DataOffers.HasActiveNegotiations index disabled on mismatch for '{id}' (ours={ours}, game={native}).");
            __result = native;
            return false;
        }
        if (!fastDataOffers && count >= 100)
        {
            fastDataOffers = true;
            BetterPlugin.Instance.Log.LogInfo("[Better/Perf] DataOffers.HasActiveNegotiations O(1) index verified & active.");
        }
        __result = native;
        return false;
    }

    private static bool CheckAiRulesNegotiations(DataUser __0, ref bool __result)
    {
        if (bypassDepth > 0 || disabledAiRules) return true;
        if (__0 == null) { __result = false; return false; }
        string id = __0.Id;
        bool ours = IsUserInActiveNegotiationsFast(id, includeAgreedTransfers: true);
        int count = Interlocked.Increment(ref verifyAiRules);
        if (fastAiRules && (count % 500) != 0)
        {
            __result = ours;
            return false;
        }
        bypassDepth++;
        bool native;
        try { native = AiMarketRules.HasActiveNegotiations(__0); }
        finally { bypassDepth--; }
        if (native != ours)
        {
            disabledAiRules = true;
            BetterPlugin.Instance.Log.LogInfo($"[Better/Perf] AiMarketRules.HasActiveNegotiations index disabled on mismatch for '{id}' (ours={ours}, game={native}).");
            __result = native;
            return false;
        }
        if (!fastAiRules && count >= 100)
        {
            fastAiRules = true;
            BetterPlugin.Instance.Log.LogInfo("[Better/Perf] AiMarketRules.HasActiveNegotiations O(1) index verified & active.");
        }
        __result = native;
        return false;
    }

    private static bool CheckAiRulesNegotiationsForUser(string __0, ref bool __result)
    {
        if (bypassDepth > 0 || disabledForUser) return true;
        if (string.IsNullOrEmpty(__0)) { __result = false; return false; }
        bool ours = IsUserInActiveNegotiationsFast(__0, includeAgreedTransfers: true);
        int count = Interlocked.Increment(ref verifyForUser);
        if (fastForUser && (count % 500) != 0)
        {
            __result = ours;
            return false;
        }
        bypassDepth++;
        bool native;
        try { native = AiMarketRules.HasActiveNegotiationsForUser(__0); }
        finally { bypassDepth--; }
        if (native != ours)
        {
            disabledForUser = true;
            BetterPlugin.Instance.Log.LogInfo($"[Better/Perf] AiMarketRules.HasActiveNegotiationsForUser index disabled on mismatch for '{__0}' (ours={ours}, game={native}).");
            __result = native;
            return false;
        }
        if (!fastForUser && count >= 100)
        {
            fastForUser = true;
            BetterPlugin.Instance.Log.LogInfo("[Better/Perf] AiMarketRules.HasActiveNegotiationsForUser O(1) index verified & active.");
        }
        __result = native;
        return false;
    }

    private static void AttachMapPoolPrewarm(EmSkinUi ui, Harmony harmony)
    {
        var mapPools = ui.Type("MapPools");
        if (mapPools == null) return;
        keptFileFn = AccessTools.Method(mapPools, "KeptFile")?.CreateDelegate<Func<string>>();
        eventsField = AccessTools.Field(mapPools, "_events");
        byMatchField = AccessTools.Field(mapPools, "_byMatch");
        keptLoadedField = AccessTools.Field(mapPools, "_keptLoaded");
        var evType = mapPools.GetNestedType("Ev", BindingFlags.NonPublic);
        var resType = mapPools.GetNestedType("MapRes", BindingFlags.NonPublic);
        if (keptFileFn == null || eventsField == null || byMatchField == null || keptLoadedField == null || evType == null || resType == null)
            return;

        evIdField = evType.GetField("Id");
        evDoneField = evType.GetField("Done");
        evMapsField = evType.GetField("Maps");
        makeEv = Expression.Lambda<Func<object>>(Expression.New(evType)).Compile();

        var pDate = Expression.Parameter(typeof(DateTime), "date");
        var pA = Expression.Parameter(typeof(string), "a");
        var pB = Expression.Parameter(typeof(string), "b");
        var pMap = Expression.Parameter(typeof(MapType), "map");
        var pWon = Expression.Parameter(typeof(bool), "won");
        var pACtW = Expression.Parameter(typeof(int), "actw");
        var pACtP = Expression.Parameter(typeof(int), "actp");
        var pATW = Expression.Parameter(typeof(int), "atw");
        var pATP = Expression.Parameter(typeof(int), "atp");
        var pBCtW = Expression.Parameter(typeof(int), "bctw");
        var pBCtP = Expression.Parameter(typeof(int), "bctp");
        var pBTW = Expression.Parameter(typeof(int), "btw");
        var pBTP = Expression.Parameter(typeof(int), "btp");
        var resBindings = new MemberBinding[]
        {
            Expression.Bind(resType.GetField("Date"), pDate),
            Expression.Bind(resType.GetField("A"), pA),
            Expression.Bind(resType.GetField("B"), pB),
            Expression.Bind(resType.GetField("Map"), pMap),
            Expression.Bind(resType.GetField("AWon"), pWon),
            Expression.Bind(resType.GetField("ACtW"), pACtW),
            Expression.Bind(resType.GetField("ACtP"), pACtP),
            Expression.Bind(resType.GetField("ATW"), pATW),
            Expression.Bind(resType.GetField("ATP"), pATP),
            Expression.Bind(resType.GetField("BCtW"), pBCtW),
            Expression.Bind(resType.GetField("BCtP"), pBCtP),
            Expression.Bind(resType.GetField("BTW"), pBTW),
            Expression.Bind(resType.GetField("BTP"), pBTP)
        };
        var resInit = Expression.MemberInit(Expression.New(resType), resBindings);
        makeMapRes = Expression.Lambda<Func<DateTime, string, string, MapType, bool, int, int, int, int, int, int, int, int, object>>(
            resInit, pDate, pA, pB, pMap, pWon, pACtW, pACtP, pATW, pATP, pBCtW, pBCtP, pBTW, pBTP).Compile();

        harmony.Patch(AccessTools.Method(typeof(SlotController), nameof(SlotController.LoadSlot)),
            prefix: new HarmonyMethod(typeof(CareerSpeedOptimizer), nameof(OnLoadSlot)));
        harmony.Patch(AccessTools.Method(mapPools, "LoadKept", new[] { typeof(DateTime) }),
            prefix: new HarmonyMethod(typeof(CareerSpeedOptimizer), nameof(FastLoadKept)));
        harmony.Patch(AccessTools.Method(mapPools, "Tick"),
            prefix: new HarmonyMethod(typeof(CareerSpeedOptimizer), nameof(AllowMapPoolTick)));
    }

    private static bool AllowMapPoolTick() => !BatchDayPace.Running;

    private static void OnLoadSlot(string __0)
    {
        if (string.IsNullOrEmpty(__0)) return;
        try
        {
            var meta = SlotController.GetSlotMeta(__0);
            if (meta == null) return;
            var start = meta.StartGameDate;
            string dateTag = start.Year >= 1900 ? new DateTime(start.Ticks).ToString("yyyyMMdd", CultureInfo.InvariantCulture) : "x";
            string key = new((__0 + "-" + dateTag).Select(c => !char.IsLetterOrDigit(c) && c != '-' ? '_' : c).ToArray());
            string path = Path.Combine(Paths.BepInExRootPath, "emskin", "mappools-" + key + ".txt");
            if (!File.Exists(path)) return;
            preparsePath = path;
            preparseTask = Task.Run(() => ParseMapPoolFile(path));
        }
        catch { }
    }

    private static ParsedPoolFile ParseMapPoolFile(string path)
    {
        var parsed = new ParsedPoolFile { Path = path };
        if (!File.Exists(path)) return parsed;
        var seenEvents = new HashSet<string>(StringComparer.Ordinal);
        List<ParsedMap> curEvMaps = null;
        List<ParsedMap> curMatchMaps = null;
        bool acceptP = false;

        using var reader = new StreamReader(path);
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.Length < 2 || line[1] != '|') continue;
            char kind = line[0];
            ReadOnlySpan<char> span = line.AsSpan(2);
            if (kind == 'M')
            {
                if (curEvMaps == null && curMatchMaps == null) continue;
                if (!TryParseMapLine(span, out var m)) continue;
                if (curMatchMaps != null) curMatchMaps.Add(m);
                else curEvMaps.Add(m);
            }
            else if (kind == 'E')
            {
                curMatchMaps = null;
                acceptP = false;
                string evId = span.ToString();
                if (seenEvents.Add(evId))
                {
                    curEvMaps = new List<ParsedMap>(16);
                    parsed.Events.Add((evId, curEvMaps));
                }
                else curEvMaps = null;
            }
            else if (kind == 'K')
            {
                curEvMaps = null;
                if (!acceptP) { curMatchMaps = null; continue; }
                string mid = span.ToString();
                if (!parsed.ByMatch.ContainsKey(mid))
                {
                    curMatchMaps = new List<ParsedMap>(3);
                    parsed.ByMatch[mid] = curMatchMaps;
                    parsed.MatchGroupsCount++;
                }
                else curMatchMaps = null;
            }
            else if (kind == 'P')
            {
                curEvMaps = null;
                curMatchMaps = null;
                acceptP = true;
            }
            else if (kind == 'D')
            {
                if (long.TryParse(span, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
                    parsed.HeaderDayTicks = ticks;
            }
        }
        return parsed;
    }

    private static bool TryParseMapLine(ReadOnlySpan<char> span, out ParsedMap map)
    {
        map = default;
        if (!NextField(ref span, out var f0) || !long.TryParse(f0, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks)) return false;
        if (!NextField(ref span, out var f1)) return false;
        if (!NextField(ref span, out var f2)) return false;
        if (!NextField(ref span, out var f3) || !int.TryParse(f3, NumberStyles.Integer, CultureInfo.InvariantCulture, out int mapId)) return false;
        if (!NextField(ref span, out var f4)) return false;
        if (!NextInt(ref span, out int f5) || !NextInt(ref span, out int f6) ||
            !NextInt(ref span, out int f7) || !NextInt(ref span, out int f8) ||
            !NextInt(ref span, out int f9) || !NextInt(ref span, out int f10) ||
            !NextInt(ref span, out int f11) || !NextInt(ref span, out int f12))
            return false;
        map = new ParsedMap(new DateTime(ticks), f1.ToString(), f2.ToString(), (MapType)mapId, f4.Length == 1 && f4[0] == '1',
            f5, f6, f7, f8, f9, f10, f11, f12);
        return true;
    }

    private static bool NextField(ref ReadOnlySpan<char> s, out ReadOnlySpan<char> field)
    {
        int idx = s.IndexOf('|');
        if (idx < 0)
        {
            if (s.Length == 0) { field = default; return false; }
            field = s;
            s = ReadOnlySpan<char>.Empty;
            return true;
        }
        field = s.Slice(0, idx);
        s = s.Slice(idx + 1);
        return true;
    }

    private static bool NextInt(ref ReadOnlySpan<char> s, out int val)
    {
        if (!NextField(ref s, out var f)) { val = 0; return false; }
        return int.TryParse(f, NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
    }

    private static bool FastLoadKept(DateTime __0)
    {
        try
        {
            string path = keptFileFn?.Invoke();
            if (path == null) return true;
            keptLoadedField.SetValue(null, true);
            if (!File.Exists(path)) return false;

            ParsedPoolFile data = null;
            var task = preparseTask;
            if (task != null && string.Equals(preparsePath, path, StringComparison.OrdinalIgnoreCase))
            {
                data = task.GetAwaiter().GetResult();
                preparseTask = null;
            }
            if (data == null)
                data = ParseMapPoolFile(path);

            var events = eventsField.GetValue(null) as IDictionary;
            var byMatch = byMatchField.GetValue(null) as IDictionary;
            if (events == null || byMatch == null) return true;

            bool later = data.HeaderDayTicks > 0 && new DateTime(data.HeaderDayTicks) > __0.AddDays(1.0);
            bool acceptPending = data.HeaderDayTicks > 0 && new DateTime(data.HeaderDayTicks) <= __0;
            DateTime cutoff = __0.AddDays(-204.0);
            DateTime laterCutoff = __0.AddDays(-16.0);
            int evCount = 0, mapCount = 0;
            for (int i = 0; i < data.Events.Count; i++)
            {
                var (id, srcMaps) = data.Events[i];
                if (events.Contains(id)) continue;
                if (later && srcMaps.Count > 0)
                {
                    bool hasFuture = false;
                    for (int k = 0; k < srcMaps.Count; k++)
                        if (srcMaps[k].Date >= cutoff && srcMaps[k].Date > laterCutoff) { hasFuture = true; break; }
                    if (hasFuture) continue;
                }
                object ev = makeEv();
                evIdField.SetValue(ev, id);
                evDoneField.SetValue(ev, true);
                var dstMaps = evMapsField.GetValue(ev) as IList;
                for (int k = 0; k < srcMaps.Count; k++)
                {
                    var m = srcMaps[k];
                    if (m.Date < cutoff) continue;
                    dstMaps.Add(makeMapRes(m.Date, m.A, m.B, m.Map, m.AWon, m.ACtW, m.ACtP, m.ATW, m.ATP, m.BCtW, m.BCtP, m.BTW, m.BTP));
                    mapCount++;
                }
                events[id] = ev;
                evCount++;
            }
            int matchGroups = 0;
            if (acceptPending)
            {
                foreach (var kv in data.ByMatch)
                {
                    if (byMatch.Contains(kv.Key)) continue;
                    var list = (IList)Activator.CreateInstance(byMatchField.FieldType.GenericTypeArguments[1]);
                    for (int k = 0; k < kv.Value.Count; k++)
                    {
                        var m = kv.Value[k];
                        list.Add(makeMapRes(m.Date, m.A, m.B, m.Map, m.AWon, m.ACtW, m.ACtP, m.ATW, m.ATP, m.BCtW, m.BCtP, m.BTW, m.BTP));
                    }
                    byMatch[kv.Key] = list;
                    matchGroups++;
                }
            }
            BetterPlugin.Instance.Log.LogInfo(
                $"[Better/Perf] MapPools kept loaded via async span reader: {evCount} events ({mapCount} maps), {matchGroups} pending matches.");
            return false;
        }
        catch (Exception e)
        {
            BetterPlugin.Instance.Log.LogWarning($"[Better/Perf] FastLoadKept fallback: {e.Message}");
            return true;
        }
    }

    private static void AttachStatsWarmup(EmSkinUi ui, Harmony harmony)
    {
        var stats = ui.Type("PlayerStatsData");
        if (stats == null) return;
        statsReadyField = AccessTools.Field(stats, "Ready");
        var tick = AccessTools.Method(stats, "Tick", new[] { typeof(int) });
        if (tick != null && statsReadyField != null)
            harmony.Patch(tick, prefix: new HarmonyMethod(typeof(CareerSpeedOptimizer), nameof(BoostStatsWarmup)));
    }

    private static void BoostStatsWarmup(ref int __0)
    {
        if (__0 == 5 && !BatchDayPace.Running && !BatchDayPace.AdvancingSingleDay && statsReadyField?.GetValue(null) is false)
            __0 = 150;
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;

namespace IamgriBetter.History;

internal static class BatchDayPace
{
    private static IntPtr activeLoop;
    private static IntPtr activeSingleDay;
    private static NextDayPopup clockPopup;
    private static bool closeRequested;
    private static int presentationClosedFrame = -2;
    private static ConfigEntry<bool> logDayTimings;
    private static readonly Stopwatch dayWall = new();
    private static double msDate, msEngine, msSync, msEvents;
    private static int dayFrames;
    private static readonly ConcurrentQueue<(string name, long ms)> dayHandlers = new();
    private static readonly ConcurrentDictionary<string, long[]> daySubStats = new();
    [ThreadStatic] private static Stopwatch stepWatch;
    [ThreadStatic] private static Stack<long> subStartTicks;
    internal static bool AdvancingSingleDay => Volatile.Read(ref activeSingleDay) != IntPtr.Zero;
    private static bool Advancing => Running || AdvancingSingleDay;
    internal static bool Running => Volatile.Read(ref activeLoop) != IntPtr.Zero;
    internal static bool Transitioning => Advancing || closeRequested || Time.frameCount <= presentationClosedFrame + 1;

    private static PropertyInfo loopCurrent;
    private static PropertyInfo singleDayCurrent;

    // IL2CPP preserves the coroutine name but regenerates the numeric suffix when the game changes.
    private static Type FindIterator(string method, out PropertyInfo current)
    {
        string prefix = "_" + method + "_d__";
        var type = typeof(CalendarController).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
            .SingleOrDefault(t => t.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                                  int.TryParse(t.Name.Substring(prefix.Length), out _))
            ?? throw new MissingMemberException(typeof(CalendarController).FullName, prefix + "*");
        current = AccessTools.Property(type, "__2__current");
        if (current?.PropertyType != typeof(Il2CppSystem.Object) || !current.CanRead || !current.CanWrite)
            throw new MissingMemberException(type.FullName, "__2__current");
        return type;
    }

    internal static void Attach(EmSkinUi ui, Harmony harmony)
    {
        if (IL2CPPChainloader.Instance.Plugins.ContainsKey("local.em2026.perfboost")) return;
        logDayTimings ??= BetterPlugin.Instance.Config.Bind("Performance", "LogDayTimings", false, "Log detailed per-day CalendarController timings.");
        var loop = FindIterator(nameof(CalendarController.NextDayLoop), out loopCurrent);
        var singleDay = FindIterator(nameof(CalendarController.NextDay), out singleDayCurrent);
        var moveNext = AccessTools.Method(loop, "MoveNext");
        harmony.Patch(moveNext, prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(StartLoop)),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(ShortenPause)),
            finalizer: new HarmonyMethod(typeof(BatchDayPace), nameof(EndOnError)));
        harmony.Patch(AccessTools.Method(singleDay, "MoveNext"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(StartSingleDay)),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(ShortenSinglePause)),
            finalizer: new HarmonyMethod(typeof(BatchDayPace), nameof(EndSingleOnError)));
        foreach (var name in new[] { "System_IDisposable_Dispose", "__m__Finally1" })
            harmony.Patch(AccessTools.Method(singleDay, name),
                finalizer: new HarmonyMethod(typeof(BatchDayPace), nameof(ClearSingleDay)));
        harmony.Patch(AccessTools.Method(typeof(NextDayPopup), "UpdateDate"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(ShowCurrentDay)));
        foreach (var name in new[] { "InitAnimation", "ShowTimeAfter" })
            harmony.Patch(AccessTools.Method(typeof(NextDayPopup), name),
                postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(SteadyClock)));
        harmony.Patch(AccessTools.Method(typeof(NextDayPopup), "Show"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(ClockShown)));
        harmony.Patch(AccessTools.Method(typeof(NextDayPopup), "Hide"),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(ClockHidden)));
        var fontTick = AccessTools.Method(ui.Type("GameFont"), "Tick");
        if (fontTick != null)
            harmony.Patch(fontTick, prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(AllowFontRefresh)));
        // These are presentation-only ticks. Repaint the current page once the
        // calendar run ends, rather than rebuilding the same portrait/header
        // behind the progress popup on every intermediate date.
        foreach (var page in new[] { "Header", "PlayerMain", "HomePage", "ClubPage", "SquadTable", "StatisticsPage", "StatsPlayers", "StatsWindow", "TournamentsPage", "PhotoSwap", "Smooth" })
        {
            var m = AccessTools.Method(ui.Type(page), "Tick");
            if (m != null) harmony.Patch(m, prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(AllowFontRefresh)));
        }
        foreach (var name in new[] { "System_IDisposable_Dispose", "__m__Finally1" })
            harmony.Patch(AccessTools.Method(loop, name),
                finalizer: new HarmonyMethod(typeof(BatchDayPace), nameof(ClearLoop)));
        AttachDayProfiler(ui, harmony);
    }

    private static void AttachDayProfiler(EmSkinUi ui, Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(CalendarController), "BeginDay"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(OnBeginDay)));
        harmony.Patch(AccessTools.Method(typeof(CalendarController), "NextDayDate"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(StepStart)),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(DoneDate)));
        harmony.Patch(AccessTools.Method(typeof(CalendarController), "NextDayEngine"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(StepStart)),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(DoneEngine)));
        harmony.Patch(AccessTools.Method(typeof(CalendarController), "NextDayEngineSync"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(StepStart)),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(DoneSync)));
        harmony.Patch(AccessTools.Method(typeof(CalendarController), "CheckForEvents"),
            prefix: new HarmonyMethod(typeof(BatchDayPace), nameof(StepStart)),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(DoneEvents)));
        harmony.Patch(AccessTools.Method(typeof(CalendarController), "RecordHandler"),
            postfix: new HarmonyMethod(typeof(BatchDayPace), nameof(OnRecordHandler)));
        if (logDayTimings?.Value != true) return;
        var subPre = new HarmonyMethod(typeof(BatchDayPace), nameof(SubEnter));
        var subPost = new HarmonyMethod(typeof(BatchDayPace), nameof(SubExit));
        var targets = new (Type type, string[] methods)[]
        {
            (typeof(ContractEngine), new[]
            {
                "TickAiSquadMaintenance", "RunMonthlyAiPasses", "TickPerTeamWeeklyCounters",
                "RunWeeklyAiPasses", "RunPoachingPasses", "RunDailyAiPasses",
                "FlushDailyTransferNews", "IncrementFreeAgentDays", "CheckEvents",
                "TickDueTransferOfferReplies", "TickDueContractOfferReplies",
                "TickDueTransfers", "TickStaffContractExpiries", "GuaranteedUserLoanRequestPass"
            }),
            (typeof(AiRosterLifecyclePasses), new[] { "TickPlayerContractExpiries", "AIRetirementReplacementPass", "AIProactiveReleasesPass", "AIContractRenewalPass", "AIBenchRotationPass", "AIAcademyMeritPromotionPass", "AIAcademyOveragePass", "AIBenchGameTimePass", "FormDecayPass", "AITransferRequestPass", "AIAcademyCallUpPass" }),
            (typeof(AiListingPasses), new[] { "AIProactiveTransferListingPass", "AIPricelistDecayPass", "AIProactiveLoanListingPass", "AIFireSalePass", "AIContractExpiryListingPass", "AIRebuildClearoutPass", "AISeasonEndClearoutSpikePass", "AIPricelistInterestPass", "AIStaffPricelistInterestPass", "AIListedPlayerInterestPass" }),
            (typeof(AiEventReactionPasses), new[] { "AIFormSurgePoachingPass", "AIContractVulnerabilityPoachPass", "AIYoungTalentScoutingPass", "AIRivalRosterGapFillPass" }),
            (typeof(MatchesEngine), new[] { "ProcessAIMatches", "ProccesAIMatch", "ResolveSeries", "AutoGenerateMatch", "RecordMatchResults", "RecordERSResults", "PrepareSquadsForMatch" }),
            (typeof(TournamentEngine), new[] { "CheckEvents", "CreateSchedule", "FillRegisteredList", "FillRegisteredListWithQualifications", "InitializeQualification", "BackfillOnlineTiers", "GetAvailableTeams" }),
            (typeof(Stage), new[] { "SetupRound", "CreateCurrentRoundMatches", "CheckForAdvanceOrElimination" }),
            (typeof(DataTournament), new[] { "ProcessCurrentStage", "Finish", "MoveToNextStage" }),
            (typeof(AiAcquisitionPasses), new[] { "SortCpuTeamsByErs", "BuildAITransfersBuckets", "BuildAIOptimisationBuckets", "AITransfers", "AIYouthProspectPickupPass", "AIElitePoachingPass", "AIOptimisationPass", "AITopFreeAgentPickupPass" }),
            (typeof(UserEventEngine), new[] { "ClearExpiredPhysicalStatuses", "TickPendingStaffTransitions", "CheckForInactiveUsers", "CheckEvents" })
        };
        foreach (var (type, methods) in targets)
        {
            foreach (var name in methods)
            {
                try
                {
                    foreach (var m in AccessTools.GetDeclaredMethods(type).Where(x => x.Name == name && !x.IsVirtual))
                        harmony.Patch(m, prefix: subPre, finalizer: subPost);
                }
                catch { }
            }
        }
        foreach (var (typeName, methodNames) in new[]
        {
            ("Veto", new[] { "Make" }),
            ("MapPools", new[] { "For", "Read" }),
            ("ListedSales", new[] { "PickTimed" }),
            ("SquadNeeds", new[] { "NeedOf", "GainFor" }),
            ("AiSight", new[] { "StarsError" }),
            ("AiIdentity", new[] { "Takes" }),
            ("Negotiations", new[] { "Will" }),
            ("DoubleDays", new[] { "AdvHandler", "BgHandler", "FixHandler", "CheckPost", "Extra" }),
            ("Formats", new[] { "ProcessPre", "FinishPre" }),
            ("Invites", new[] { "FinishPost" })
        })
        {
            var emType = ui.Type(typeName);
            if (emType == null) continue;
            foreach (var name in methodNames)
            {
                try
                {
                    foreach (var m in AccessTools.GetDeclaredMethods(emType).Where(x => x.Name == name))
                        harmony.Patch(m, prefix: subPre, finalizer: subPost);
                }
                catch { }
            }
        }
    }

    private static void SubEnter()
    {
        if (logDayTimings?.Value != true) return;
        (subStartTicks ??= new Stack<long>()).Push(Stopwatch.GetTimestamp());
    }

    private static void SubExit(System.Reflection.MethodBase __originalMethod)
    {
        if (logDayTimings?.Value != true || subStartTicks == null || subStartTicks.Count == 0) return;
        long elapsed = Stopwatch.GetTimestamp() - subStartTicks.Pop();
        string key = (__originalMethod.DeclaringType?.Name ?? "?") + "." + __originalMethod.Name;
        var slot = daySubStats.GetOrAdd(key, _ => new long[2]);
        Interlocked.Increment(ref slot[0]);
        Interlocked.Add(ref slot[1], elapsed);
    }

    private static void OnRecordHandler(Il2CppSystem.Action __0, Il2CppSystem.Diagnostics.Stopwatch __1)
    {
        if (logDayTimings?.Value != true || __1 == null) return;
        long ms = __1.ElapsedMilliseconds;
        if (ms < 10) return;
        string name = "?";
        try
        {
            var m = __0?.Method;
            if (m != null) name = (m.DeclaringType != null ? m.DeclaringType.Name + "." : "") + m.Name;
        }
        catch { }
        dayHandlers.Enqueue((name, ms));
    }

    private static void OnBeginDay()
    {
        if (logDayTimings?.Value != true) return;
        dayWall.Restart();
        msDate = msEngine = msSync = msEvents = 0;
        dayFrames = 0;
        while (dayHandlers.TryDequeue(out _)) { }
        daySubStats.Clear();
    }

    private static void StepStart()
    {
        if (logDayTimings?.Value != true) return;
        (stepWatch ??= new Stopwatch()).Restart();
    }

    private static void DoneDate() { if (logDayTimings?.Value == true && stepWatch != null) msDate += stepWatch.Elapsed.TotalMilliseconds; }
    private static void DoneEngine() { if (logDayTimings?.Value == true && stepWatch != null) msEngine += stepWatch.Elapsed.TotalMilliseconds; }
    private static void DoneSync() { if (logDayTimings?.Value == true && stepWatch != null) msSync += stepWatch.Elapsed.TotalMilliseconds; }

    private static void DoneEvents()
    {
        if (logDayTimings?.Value != true || stepWatch == null) return;
        msEvents += stepWatch.Elapsed.TotalMilliseconds;
        var list = new List<(string name, long ms)>();
        while (dayHandlers.TryDequeue(out var entry)) list.Add(entry);
        list.Sort((a, b) => b.ms.CompareTo(a.ms));
        string top = string.Join(", ", list.Take(8).Select(h => $"{h.name}:{h.ms}ms"));
        var subList = daySubStats
            .Select(kv => (name: kv.Key, calls: Interlocked.Read(ref kv.Value[0]), ms: Interlocked.Read(ref kv.Value[1]) * 1000.0 / Stopwatch.Frequency))
            .Where(x => x.ms >= 3.0)
            .OrderByDescending(x => x.ms)
            .Take(16)
            .Select(x => $"{x.name}({x.calls}x):{x.ms:0.0}ms");
        BetterPlugin.Instance.Log.LogInfo(
            $"[Better/DayPerf] {GlobalValues.CurrentDate.ToString("yyyy-MM-dd")} wall={dayWall.ElapsedMilliseconds}ms frames={dayFrames} " +
            $"date={msDate:0.0}ms eng={msEngine:0.0}ms sync={msSync:0.0}ms ev={msEvents:0.0}ms | " +
            $"tick={CalendarController._dayTickMs}ms offload={CalendarController._offloadedWorkMs}ms | top=[{top}] | sub=[{string.Join(", ", subList)}]");
    }

    // EMSkin redraws thousands of labels at once. Its pending repair runs on the first
    // regular ticks after the progress popup finishes, including on cancellation.
    private static bool AllowFontRefresh() => !Advancing;

    private static void ClearLoop(Il2CppSystem.Object __instance) =>
        Interlocked.CompareExchange(ref activeLoop, IntPtr.Zero, __instance.Pointer);

    private static void StartSingleDay(Il2CppSystem.Object __instance)
    {
        Volatile.Write(ref activeSingleDay, __instance.Pointer);
    }

    private static void ClearSingleDay(Il2CppSystem.Object __instance) =>
        Interlocked.CompareExchange(ref activeSingleDay, IntPtr.Zero, __instance.Pointer);

    private static void EndSingleOnError(Il2CppSystem.Object __instance, Exception __exception)
    {
        if (__exception != null) ClearSingleDay(__instance);
    }

    private static void ShortenSinglePause(Il2CppSystem.Object __instance, bool __result)
    {
        if (logDayTimings?.Value == true) dayFrames++;
        if (!__result)
        {
            ClearSingleDay(__instance);
            FinishPresentation();
        }
        else if (Volatile.Read(ref activeSingleDay) == __instance.Pointer && IsFixedPause((Il2CppSystem.Object)singleDayCurrent.GetValue(__instance), 0.04f))
            singleDayCurrent.SetValue(__instance, null);
    }

    private static void StartLoop(Il2CppSystem.Object __instance)
    {
        Volatile.Write(ref activeLoop, __instance.Pointer);
    }

    private static void EndOnError(Il2CppSystem.Object __instance, Exception __exception)
    {
        if (__exception != null) ClearLoop(__instance);
    }

    private static void ShowCurrentDay(ref Il2CppSystem.DateTime __0)
    {
        if (Advancing && __0.Date.Ticks != GlobalValues.CurrentDate.Date.Ticks)
            __0 = GlobalValues.CurrentDate;
    }

    private static void SteadyClock(NextDayPopup __instance)
    {
        if (Advancing && __instance.animationTween is { } tween)
            tween.timeScale = 1f;
    }

    private static void ClockShown(NextDayPopup __instance)
    {
        clockPopup = __instance;
        closeRequested = false;
    }

    private static void ClockHidden(NextDayPopup __instance)
    {
        clockPopup = __instance;
        closeRequested = true;
        FinishPresentation();
    }

    internal static void FinishPresentation()
    {
        if (!closeRequested || clockPopup == null || Advancing || CalendarController.IsDayBeingComputed
            || CalendarController.Instance?.IsDayInProgress == true) return;
        // Hide has already run the game's transition logic. Once the final day
        // is complete, don't leave its empty backdrop covering the restored UI.
        var popup = clockPopup;
        closeRequested = false;
        clockPopup = null;
        presentationClosedFrame = Time.frameCount;
        if (popup._gameCanvas != null)
        {
            popup._gameCanvas.alpha = 1;
            popup._gameCanvas.interactable = true;
            popup._gameCanvas.blocksRaycasts = true;
        }
        popup.gameObject.SetActive(false);
    }

    private static void ShortenPause(Il2CppSystem.Object __instance, bool __result)
    {
        if (logDayTimings?.Value == true) dayFrames++;
        if (!__result)
        {
            ClearLoop(__instance);
            FinishPresentation();
            return;
        }
        if (Volatile.Read(ref activeLoop) != __instance.Pointer) return;
        // A null yield still gives Unity a frame for input and painting the progress screen.
        // Keep every game coroutine and asynchronous wait in the original order.
        if (IsFixedPause((Il2CppSystem.Object)loopCurrent.GetValue(__instance), 0.001f))
            loopCurrent.SetValue(__instance, null);
    }

    private static bool IsFixedPause(Il2CppSystem.Object yielded, float minSeconds) =>
        yielded?.TryCast<WaitForSeconds>() is { } wait && wait.m_Seconds >= minSeconds && wait.m_Seconds <= 2.5f;
}

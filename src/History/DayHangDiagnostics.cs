using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

// Diagnostic only: a worker reports long native calls without touching Unity,
// interrupting simulation, or modifying a career from another thread.
internal static class DayHangDiagnostics
{
    private sealed class Stamp
    {
        public int Thread;
        public string Name;
        public long Started, LastWarning;
        public Stamp Parent;
    }
    private static readonly ConcurrentDictionary<int, Stamp> Active = new();
    private static readonly Timer Watch = new(Check, null, 5000, 5000);

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        GC.KeepAlive(Watch);
        foreach (var target in new (Type Type, string Method)[] {
            (typeof(CalendarController), "NextDayEngineSync"),
            (typeof(CalendarController), "CheckForEvents"),
            (typeof(ContractEngine), "CheckEvents"),
            (typeof(TournamentEngine), "CheckEvents"),
            (typeof(TournamentEngine), "CreateSchedule"),
            (typeof(TournamentEngine), "FillRegisteredList"),
            (typeof(TournamentEngine), "FillRegisteredListWithQualifications"),
            (typeof(TournamentEngine), "InitializeQualification"),
            (typeof(TournamentEngine), "GetAvailableTeams"),
            (typeof(TalkEventEngine), "CheckEvents"),
            (typeof(ContractEngine), "RunDailyAiPasses"),
            (typeof(MatchesEngine), "ProcessAIMatches"),
            (typeof(PlayerGeneration), "ChecForCreateEvent"),
            (typeof(DataTournament), "ProcessCurrentStage"),
            (typeof(DataTournament), "Finish"),
            (typeof(Stage), "PrepareCurrentRound"),
            (ui.Type("DoubleDays"), "BgHandler") })
        {
            var method = target.Type == null ? null : AccessTools.Method(target.Type, target.Method);
            if (method == null || method.DeclaringType != target.Type || method.IsAbstract || method.IsVirtual) continue;
            patches.Patch(method,
                prefix: new HarmonyMethod(typeof(DayHangDiagnostics), nameof(Enter)),
                finalizer: new HarmonyMethod(typeof(DayHangDiagnostics), nameof(Exit)));
        }
    }

    private static void Enter(MethodBase __originalMethod, out Stamp __state)
    {
        int thread = Environment.CurrentManagedThreadId;
        Active.TryGetValue(thread, out var parent);
        __state = new Stamp { Thread = thread, Parent = parent,
            Name = __originalMethod.DeclaringType?.Name + "." + __originalMethod.Name,
            Started = Stopwatch.GetTimestamp() };
        Active[thread] = __state;
    }

    private static void Exit(Stamp __state)
    {
        if (__state == null) return;
        if (__state.Parent != null) Active[__state.Thread] = __state.Parent;
        else Active.TryRemove(__state.Thread, out _);
    }

    private static void Check(object state)
    {
        long now = Stopwatch.GetTimestamp();
        foreach (var item in Active.Values)
        {
            double elapsed = (now - item.Started) / (double)Stopwatch.Frequency;
            if (elapsed < 30 || (now - Interlocked.Read(ref item.LastWarning)) / (double)Stopwatch.Frequency < 30) continue;
            Interlocked.Exchange(ref item.LastWarning, now);
            BetterPlugin.Instance?.Log.LogWarning($"[Better/DayWatch] {item.Name} has not returned for {elapsed:F0}s; thread={item.Thread}. Simulation was not interrupted. Keep this log and the save before this day.");
        }
    }
}


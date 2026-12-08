using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using TMPro;
using UnityEngine;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private static int profilePeriod;
    private static readonly int[] periodMonths = { 0, 1, 3, 6, 12 };
    private static Task<(MapResult[] Recent, FaceitTotals Totals)> periodRequest;
    private static LadderView requestedView;
    private static string requestedPlayer;
    private static int requestedPeriod, requestedSeason;
    private static bool periodNeedsRender;
    private static CancellationTokenSource periodCancellation;
    private static string[] PeriodLabels(bool ru) => ru
        ? new[] { "За всё время", "Последний месяц", "Последние 3 месяца", "Последние 6 месяцев", "Последние 12 месяцев" }
        : new[] { "All time", "Last month", "Last 3 months", "Last 6 months", "Last 12 months" };
    private static (MapResult[] Recent, FaceitTotals Totals)? RequestPeriod(Player player)
    {
        var view = liveLadder;
        if (view == null) return null;
        if (requestedView != view || requestedPlayer != player.Id || requestedPeriod != profilePeriod || requestedSeason != seasonOffset)
        {
            requestedView = view; requestedPlayer = player.Id; requestedPeriod = profilePeriod; requestedSeason = seasonOffset;
            int months = periodMonths[profilePeriod];
            long from = months == 0 ? view.CareerFrom : new DateTime(view.Day * TimeSpan.TicksPerDay).AddMonths(-months).Ticks / TimeSpan.TicksPerDay;
            if (view.ArchiveFrom > 0) from = Math.Max(from, view.ArchiveFrom);
            long season = seasonOffset > 0 ? SeasonOf(view.Day) - seasonOffset : long.MinValue;
            periodCancellation?.Cancel();
            periodCancellation = new CancellationTokenSource();
            var token = periodCancellation.Token;
            periodRequest = Task.Run(() => PeriodHistory(view, player, from, season, months == 0, token), token);
            periodNeedsRender = true;
        }
        if (periodRequest.Status == TaskStatus.RanToCompletion) return periodRequest.Result;
        if (periodRequest.IsFaulted) return (Array.Empty<MapResult>(), new FaceitTotals());
        return null;
    }
    private static void TickProfilePeriod()
    {
        if (periodNeedsRender && periodRequest?.IsCompleted == true && selected != null && panel != null && panel.activeInHierarchy && matchWindow == null)
        {
            periodNeedsRender = false;
            if (periodRequest.IsFaulted) BetterPlugin.Instance.Log.LogWarning("[Better/FACEIT] Period archive: " + periodRequest.Exception?.GetBaseException().Message);
            Render();
        }
    }
    private static void DrawPeriodFilter(GameObject parent, float width, bool ru)
    {
        Card(parent, "PeriodBar", 20, 100, width, 72, ProfileSurface, ProfileEdge, 10);
        MatchText(parent, "PeriodLabel", ru ? "ФИЛЬТР ВРЕМЕНИ" : "TIME FILTER", 32, 104, width - 24, 20, 11, true, ProfileMuted);
        var picker = Activator.CreateInstance(ui.Type("UiPicker"), parent.transform, parent.transform, "FaceitPeriod",
            new List<string>(PeriodLabels(ru)), profilePeriod, (Action<int>)(value => { profilePeriod = value; Render(); }), detailClicks);
        ui.CallOn(picker, "Place", 32f, 128f, Math.Min(260f, width - 24), 36f, 32f, 168f);
        StyleLadderPicker(picker);
    }
}



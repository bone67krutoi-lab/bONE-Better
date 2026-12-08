using System;
using System.IO;
namespace IamgriBetter.History;
internal static partial class FaceitScouting {
    private static string reportedLadderError;
    private static string displayedLadderSlot, compactedSlot;
    private static float ladderPoll, lastBusyAt;
    private static long displayedLadderDay = -1, captureDay = -1;
    private static string captureSlot;
    private static int captureIndex;
    private static IntPtr captureDatabase;
    private static readonly System.Collections.Generic.List<Player> captureRows = new();
    private static void TickLadder()
    {
        if (ui == null) return;
        string currentSlot = SlotController.CurrentSlot;
        if (!GlobalValues.IsDefaultDB && !string.IsNullOrEmpty(currentSlot) && GlobalValues.StartGameDate.Year >= 1900 && compactedSlot != currentSlot)
        {
            compactedSlot = currentSlot;
            string safe = string.Concat(currentSlot.Split(Path.GetInvalidFileNameChars()));
            QueueCompactExisting(Path.Combine((string)ui.Static("Diag", "StateDir"), "faceit-v2-" + safe + ".json.gz"), currentSlot);
        }
        bool busy = GlobalValues.IsDefaultDB || CalendarController.IsDayBeingComputed
            || CalendarController.Instance?.IsDayInProgress == true || BatchDayPace.Running
            || string.IsNullOrEmpty(SlotController.CurrentSlot);
        if (busy)
        {
            lastBusyAt = UnityEngine.Time.unscaledTime;
            return;
        }
        bool panelOpen = panel != null && panel.activeInHierarchy;
        if (!panelOpen && UnityEngine.Time.unscaledTime < lastBusyAt + 2.5f) return;
        if (UnityEngine.Time.unscaledTime < ladderPoll) return;
        ladderPoll = UnityEngine.Time.unscaledTime + (panelOpen ? 0.5f : 2.5f);
        long day = GlobalValues.CurrentDate.Ticks / TimeSpan.TicksPerDay;
        string slot = SlotController.CurrentSlot;
        if (queuedLadderDay != day || ladderSlot != slot)
        {
            var players = DataBase<DataPlayers, DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
            if (players == null) return;
            if (captureDay != day || captureSlot != slot || captureDatabase != players.Pointer)
            {
                captureDay = day; captureSlot = slot; captureDatabase = players.Pointer;
                captureIndex = 0; captureRows.Clear();
            }
            // Capture native data in small pieces on the main thread, never in the worker.
            captureRows.AddRange(CaptureLadderPlayers(players, day, captureIndex, 100));
            captureIndex += 100;
            if (captureIndex < players.Count) { ladderPoll = 0; return; }
            var rows = captureRows.ToArray();
            string safe = string.Concat(slot.Split(Path.GetInvalidFileNameChars()));
            string path = Path.Combine((string)ui.Static("Diag", "StateDir"), "faceit-v2-" + safe + ".json.gz");
            QueueLadder(rows, slot, day, day, path);
        }
        if (ladderError != null && ladderError != reportedLadderError) {
            reportedLadderError = ladderError;
            BetterPlugin.Instance.Log.LogError("[Better/FACEIT] " + ladderError);
        }
        var view = liveLadder;
        if (view != null && (displayedLadderDay != view.Day || displayedLadderSlot != slot) && panel != null && panel.activeInHierarchy && matchWindow == null)
        {
            displayedLadderDay = view.Day;
            displayedLadderSlot = slot;
            string playerId = selected?.Id;
            snapshot = default;
            Open();
            if (playerId != null)
            {
                var row = System.Array.Find(leaderboard, p => p.Id == playerId);
                if (row != null) OpenProfile(row);
            }
        }
    }
}




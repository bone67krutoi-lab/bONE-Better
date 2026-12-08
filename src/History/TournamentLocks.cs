using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class TournamentLocks
{
    private sealed record Snapshot(string Slot, long Day, int Revision, HashSet<string> MajorTeams,
        Dictionary<string, DataTournament> Rosters);

    private static EmSkinUi ui;
    private static volatile Snapshot cache;

    internal static void Attach(EmSkinUi bridge, Harmony harmony)
    {
        ui = bridge;
        cache = null;
        HarmonyMethod Hook(string name) => new(typeof(TournamentLocks), name);
        harmony.Patch(AccessTools.Method(typeof(AiMarketRules), "SilentAINegotiation"), prefix: Hook(nameof(Negotiate)));
        harmony.Patch(AccessTools.Method(typeof(LoanEngine), "SilentAILoanNegotiation"), prefix: Hook(nameof(Negotiate)));
        harmony.Patch(AccessTools.Method(typeof(AiDealSettlement), "ApplyAIDeal"), prefix: Hook(nameof(Settle)));
        harmony.Patch(AccessTools.Method(typeof(AiDealSettlement), "SettleAiSigning"), prefix: Hook(nameof(Settle)));
        harmony.Patch(AccessTools.Method(typeof(ContractEngine), "ProcessDueSellerSideTransfer"),
            prefix: Hook(nameof(DeferDueTransfer)));
        foreach (string name in new[] { "AddPlayerToMainSquad", "RemovePlayerFromMainSquad" })
            harmony.Patch(AccessTools.Method(typeof(DataTeam), name), prefix: Hook(nameof(EditSquad)));
        foreach (string name in new[] { "ClickAdd", "ClickRemove", "ClickAddToAcademy" })
            harmony.Patch(AccessTools.Method(typeof(PlayerSquadCard), name), prefix: Hook(nameof(EditCard)));
    }

    private static bool Negotiate(DataPlayer __0, DataTeam __1, DataTeam __2, ref bool __result)
    {
        if (!BlockTransfer(__0, __1, __2)) return true;
        __result = false;
        return false;
    }

    private static bool Settle(DataTeam __0, DataTeam __1, DataPlayer __2) => !BlockTransfer(__2, __0, __1);

    private static bool DeferDueTransfer(ContractOffer __0)
    {
        if (__0?.User?.TryCast<DataPlayer>() is not DataPlayer player) return true;
        var buyer = DataBase<DataTeams, DataTeam>.Get(__0.TeamInput);
        var seller = DataBase<DataTeams, DataTeam>.Get(player.TeamId);
        if (!BlockTransfer(player, buyer, seller)) return true;
        __0.TransferDate = GlobalValues.CurrentDate.Date.AddDays(1);
        return false;
    }

    private static bool BlockTransfer(DataPlayer player, DataTeam buyer, DataTeam seller)
    {
        if (GlobalValues.IsDefaultDB || buyer == null || player == null || buyer.Id == seller?.Id) return false;
        if (GlobalValues.CurrentDate.Date.Ticks == GlobalValues.StartGameDate.Date.Ticks) return true;
        var teams = Current()?.MajorTeams;
        return teams != null && (teams.Contains(buyer.Id) || teams.Contains(seller?.Id ?? player.TeamId ?? ""));
    }

    private static bool EditSquad(DataTeam __instance)
    {
        if (CalendarController.IsDayBeingComputed || TournamentRoster.PreparingMatch) return true;
        if (GlobalValues.IsDefaultDB || __instance == null) return true;
        var own = GlobalValues.DataTeam;
        if (own == null || (__instance.Id != own.Id && __instance.Id != own.GetAcademyTeam()?.Id)) return true;
        if (ActiveTournament(__instance.Id) == null) return true;
        ExplainRosterLock();
        return false;
    }

    private static bool EditCard(PlayerSquadCard __instance, System.Reflection.MethodBase __originalMethod)
    {
        var player = __instance?._player;
        var main = GlobalValues.DataTeam;
        if (player == null || main == null || GlobalValues.IsDefaultDB) return true;
        var academy = main.GetAcademyTeam();
        if (player.TeamId != main.Id && player.TeamId != academy?.Id) return true;
        bool allowed = ActiveTournament(player.TeamId) == null;
        if (__originalMethod.Name == "ClickAddToAcademy") allowed &= ActiveTournament(academy?.Id) == null;
        if (__originalMethod.Name == "ClickAdd" && player.TeamId == academy?.Id) allowed &= ActiveTournament(main.Id) == null;
        if (!allowed) ExplainRosterLock();
        return allowed;
    }

    private static float lastRosterNotice = -10;
    internal static DataTournament ActiveTournament(string teamId)
    {
        if (string.IsNullOrEmpty(teamId)) return null;
        // A team may start or leave an event without the date changing. The AI
        // transfer cache is daily; interactive roster edits need live membership.
        var tournaments = DataTournaments.ActiveTournaments?.TryCast<Il2CppSystem.Collections.Generic.List<DataTournament>>();
        if (tournaments == null) return null;
        long date = GlobalValues.CurrentDate.Date.Ticks;
        foreach (var tournament in tournaments)
            if (tournament != null && tournament.State == TournamentState.InProgress &&
                tournament.DateStart.Date.Ticks <= date && tournament.DateEnd.Date.Ticks >= date &&
                tournament.Participants?.TryGetValue(teamId, out var participant) == true && participant?.IsActive == true)
                return tournament;
        return null;
    }
    private static void ExplainRosterLock()
    {
        if (UnityEngine.Time.unscaledTime - lastRosterNotice < 1) return;
        lastRosterNotice = UnityEngine.Time.unscaledTime;
        PopupCreator.Instance?.ShowInfoPopup(TournamentBulletins.Russian ? "Состав зарегистрирован" : "Roster registered",
            TournamentBulletins.Russian ? "Во время турнира вы не можете менять состав вашей команды" : "You cannot change your team's roster during a tournament");
    }

    private static Snapshot Current()
    {
        string slot = SlotController.CurrentSlot;
        if (string.IsNullOrEmpty(slot)) return null;
        var date = GlobalValues.CurrentDate.Date;
        int revision = (int)(ui.Static("Invites", "Changes") ?? 0);
        var prior = cache;
        if (prior != null && prior.Slot == slot && prior.Day == date.Ticks && prior.Revision == revision) return prior;

        var majorTeams = new HashSet<string>(StringComparer.Ordinal);
        var rosters = new Dictionary<string, DataTournament>(StringComparer.Ordinal);
        var own = GlobalValues.DataTeam;
        string mainId = own?.Id;
        string academyId = own?.GetAcademyTeam()?.Id;
        var records = ui.Static("Invites", "_recs") as IDictionary;
        var inspected = new HashSet<string>(StringComparer.Ordinal);
        if (ui.Call("Invites", "Events") is IEnumerable events)
            foreach (var ev in events)
            {
                if (ev == null) continue;
                var t = EmSkinUi.Field<DataTournament>(ev, "T");
                if (t == null || t.State == TournamentState.Finished || t.DateEnd.Date.Ticks < date.Ticks) continue;
                bool major = t.Tier == TournamentType.Major;
                if (!major && t.DateStart.Date.Ticks > date.Ticks) continue;
                inspected.Add(t.Id);
                if (major && records?[t.Id] is object rec && EmSkinUi.Field(rec, "St") is IDictionary statuses)
                    foreach (DictionaryEntry row in statuses)
                        if (row.Key is string id && row.Value is 'P' or 'A' or 'Q' or 'R')
                        {
                            majorTeams.Add(id);
                        }
                InspectParticipants(t);
            }
        var active = DataTournaments.ActiveTournaments?.TryCast<Il2CppSystem.Collections.Generic.List<DataTournament>>();
        if (active != null)
            foreach (var t in active)
                if (t != null && t.State != TournamentState.Finished && t.DateEnd.Date.Ticks >= date.Ticks &&
                    !inspected.Contains(t.Id)) InspectParticipants(t);
        return cache = new Snapshot(slot, date.Ticks, revision, majorTeams, rosters);

        void InspectParticipants(DataTournament t)
        {
            var participants = t.Participants;
            if (participants == null) return;
            bool major = t.Tier == TournamentType.Major;
            if (major)
                foreach (var row in participants) majorTeams.Add(row.Key);
            if (t.State != TournamentState.InProgress || t.DateStart.Date.Ticks > date.Ticks || t.DateEnd.Date.Ticks < date.Ticks) return;
            if (!string.IsNullOrEmpty(mainId) && participants.TryGetValue(mainId, out var own) && own?.IsActive == true) rosters.TryAdd(mainId, t);
            if (!string.IsNullOrEmpty(academyId) && participants.TryGetValue(academyId, out var academy) && academy?.IsActive == true) rosters.TryAdd(academyId, t);
        }
    }
}

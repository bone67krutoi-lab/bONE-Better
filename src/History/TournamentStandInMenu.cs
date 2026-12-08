using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class TournamentStandInMenu
{
    private static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        patches.Patch(AccessTools.Method(ui.Type("SquadTable"), "MoveOptions"),
            postfix: new HarmonyMethod(typeof(TournamentStandInMenu), nameof(Options)));
    }

    private static void Options(object __0, ref List<(string, Action)> __result)
    {
        var player = EmSkinUi.Field<DataPlayer>(__0, "Player");
        var team = player == null ? null : DataBase<DataTeams, DataTeam>.Get(player.TeamId);
        var own = GlobalValues.DataTeam;
        if (team == null || own == null || (team.Id != own.Id && team.Id != own.GetAcademyTeam()?.Id)) return;
        var tournament = TournamentLocks.ActiveTournament(team.Id);
        var entry = tournament == null ? null : TournamentRoster.Read(team.Id, tournament.Id);
        if (entry == null || string.IsNullOrEmpty(entry.StandIn)) return;
        bool restore = player.Id == entry.StandIn && !string.IsNullOrEmpty(entry.Replaces) &&
            team.MainSquad?.Contains(player.Id) == true;
        bool replace = entry.Players.Contains(player.Id) && team.MainSquad?.Contains(player.Id) == true &&
            team.MainSquad?.Contains(entry.StandIn) != true;
        if (!restore && !replace) return;
        __result ??= new();
        string label = restore ? L("Вернуть основного игрока", "Restore starting player") : L("Заменить стенд-ином", "Replace with stand-in");
        __result.Insert(0, (label, () => Switch(team.Id, tournament.Id, player.Id, restore)));
    }

    private static void Switch(string teamId, string tournamentId, string playerId, bool restore)
    {
        if (CalendarController.IsDayBeingComputed) return;
        var tournament = TournamentLocks.ActiveTournament(teamId);
        var team = DataBase<DataTeams, DataTeam>.Get(teamId);
        var entry = TournamentRoster.Read(teamId, tournamentId);
        if (team == null || tournament?.Id != tournamentId || entry == null) return;
        string outgoing = restore ? entry.StandIn : playerId;
        string incoming = restore ? entry.Replaces : entry.StandIn;
        var player = string.IsNullOrEmpty(incoming) ? null : DataBase<DataPlayers, DataPlayer>.Get(incoming);
        if (player == null || player.TeamId != teamId || player.Retired ||
            player.PhysicalStatus?.CurrentStatus is not (PhysicalStatusType.Active or PhysicalStatusType.OnEvent))
        {
            PopupCreator.Instance?.ShowInfoPopup(L("Замена недоступна", "Substitution unavailable"),
                L("Игрок недоступен для участия в матче.", "The player is unavailable for this match."));
            return;
        }
        var original = team.MainSquad;
        if (original == null || !original.Contains(outgoing) || original.Contains(incoming)) return;
        if (!restore && !entry.Players.Contains(outgoing)) return;
        if (restore && playerId != entry.StandIn) return;
        var squad = new Il2CppSystem.Collections.Generic.List<string>();
        for (int i = 0; i < original.Count; i++) squad.Add(original[i] == outgoing ? incoming : original[i]);
        TournamentRoster.Save(tournament, team, entry with { Replaces = restore ? "" : outgoing });
        team._MainSquad_k__BackingField = squad;
        team.RaiseMainSquadChanged();
        AccessTools.Field(ui.Type("SquadTable"), "_dirty").SetValue(null, true);
    }

    private static string L(string ru, string en) => TournamentBulletins.Russian ? ru : en;
}

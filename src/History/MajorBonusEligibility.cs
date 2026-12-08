using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class MajorBonusEligibility
{
    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        var earn = ui.Type("ContractTerms").GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Single(method => method.Name.Contains("<Pay>g__Earn", StringComparison.Ordinal));
        patches.Patch(earn, prefix: new HarmonyMethod(typeof(MajorBonusEligibility), nameof(Participated)));
    }

    private static bool Participated(object[] __args)
    {
        string key = __args.OfType<string>().FirstOrDefault(value =>
            value.StartsWith("major|", StringComparison.Ordinal) || value.StartsWith("stage3|", StringComparison.Ordinal)
            || value.StartsWith("mplayoffs|", StringComparison.Ordinal) || value.StartsWith("winmajor|", StringComparison.Ordinal));
        if (key == null) return true;
        var terms = __args.FirstOrDefault(value => value != null && value.GetType().Name == "Terms");
        if (terms == null) return true;
        string playerId = EmSkinUi.Field<string>(terms, "Player"), teamId = EmSkinUi.Field<string>(terms, "Team");
        string tournamentId = key.Substring(key.IndexOf('|') + 1);
        if (TournamentRoster.Registered(tournamentId, teamId, playerId)) return true;
        var history = DataBase<PlayerStatsDatabase, EntityStats>.Get(playerId)?.OverAll?._matchHistory;
        if (history != null)
            for (int i = history.Count - 1; i >= 0; i--)
            {
                var match = ResultRecovery.ReadMatch(history[i]);
                if (match?.TournamentId == tournamentId && match.IsMatchOver && !match.ByTechicalIssue) return true;
            }
        BetterPlugin.Instance.Log.LogInfo("[Better/Bonus] Skipped Major bonus without player registration or match: " + playerId + " / " + tournamentId);
        return false;
    }
}

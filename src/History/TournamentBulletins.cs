using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class TournamentBulletins
{
    private const string InviteKey = "better-event-invite:";
    private const string ResultKey = "better-event-result:";
    private static EmSkinUi ui;
    internal static bool Russian => (ui.Static("Tr", "Culture") as CultureInfo)?.TwoLetterISOLanguageName == "ru";

    internal static void Attach(EmSkinUi bridge, Harmony harmony)
    {
        ui = bridge;
        harmony.Patch(AccessTools.Method(typeof(TournamentEngine), "SendFinalEmail", new[] { typeof(DataTournament) }),
            postfix: new HarmonyMethod(typeof(TournamentBulletins), nameof(FinalEmail)));
    }

    private static void Invitations(DateTime __0)
    {
        try
        {
            var team = GlobalValues.DataTeam;
            if (team == null || GlobalValues.IsDefaultDB || ui.Static("Invites", "_recs") is not IDictionary records) return;
            string teamId = team.Id;
            var keys = team.SentContractExpiryKeys ??= new();
            var due = new Dictionary<string, char>(StringComparer.Ordinal);
            foreach (DictionaryEntry row in records)
            {
                if (row.Key is not string id || row.Value == null ||
                    EmSkinUi.Field(row.Value, "St") is not IDictionary states ||
                    states[teamId] is not char state || state is not ('P' or 'A') ||
                    (keys.Contains(InviteKey + id) && (state != 'P' || HasInvitation(id)))) continue;
                due[id] = state;
            }
            if (due.Count == 0 || ui.Call("Invites", "Events") is not IEnumerable events) return;
            foreach (var ev in events)
            {
                if (ev == null || EmSkinUi.Field(ev, "Id") is not string id || !due.Remove(id, out char state) ||
                    __0 >= EmSkinUi.Field<DateTime>(ev, "Start")) continue;
                var tournament = EmSkinUi.Field<DataTournament>(ev, "T");
                if (tournament == null || MvpCups.Singapore(tournament.Name)) continue;
                if (state == 'P' && __0 >= (DateTime)ui.Call("Invites", "EntryDay", ev)) continue;
                if (!HasMail(id, true))
                {
                    var mail = new DataEmail(EmailAuthorFactory.Create(tournament), true)
                        { Date = GlobalValues.CurrentDate, IsRead = false };
                    mail.WithSubject((Russian ? "Приглашение на " : "Invitation to ") + tournament.Name);
                    mail.WithBodyBeforeContent(state == 'P'
                        ? (Russian ? "Подтвердите участие или отклоните приглашение." : "Accept or decline the invitation.")
                        : (Russian ? "Организаторы подтвердили участие вашей команды." : "The organizers confirmed your team's entry."));
                    DataEmails.Add(mail);
                }
                if (!keys.Contains(InviteKey + id)) keys.Add(InviteKey + id);
            }
        }
        catch (Exception ex) { BetterPlugin.Instance.Log.LogWarning("[Better/Invitation] " + ex.GetBaseException().Message); }
    }

    internal static void RecoverInvitations(DateTime today) => Invitations(today);

    private static void FinalEmail(DataTournament __0)
    {
        try
        {
            if (__0?.Tier is not (TournamentType.T1 or TournamentType.Major) || GlobalValues.IsDefaultDB) return;
            var team = GlobalValues.DataTeam;
            if (team == null) return;
            var keys = team.SentContractExpiryKeys ??= new();
            string key = ResultKey + __0.Id;
            if (keys.Contains(key)) return;
            if (!HasMail(__0.Id, false))
            {
                var summary = TournamentEngine.BuildFinalSummary(__0);
                if (summary?.Records == null) return;
                var places = new Il2CppSystem.Collections.Generic.List<TournamentFinalData>();
                foreach (var result in summary.Records)
                {
                    if (result == null || result.PlaceFrom <= 0) continue;
                    var club = DataBase<DataTeams, DataTeam>.Get(result.TeamId);
                    if (club == null) continue;
                    int prize = __0.PrizeFundList != null && result.PlaceFrom <= __0.PrizeFundList.Count
                        ? __0.PrizeFundList[result.PlaceFrom - 1] : 0;
                    places.Add(new TournamentFinalData(result.PlaceFrom, club, prize, 0));
                }
                if (places.Count == 0) return;
                var mail = new DataEmail(EmailAuthorFactory.Create(__0), true, new TournamentFinalContent(places, summary))
                    { Date = GlobalValues.CurrentDate, IsRead = false };
                mail.WithSubject((Russian ? "Итоги " : "Results of ") + __0.Name);
                DataEmails.Add(mail);
            }
            keys.Add(key);
        }
        catch (Exception ex) { BetterPlugin.Instance.Log.LogWarning("[Better/Results] " + ex.GetBaseException().Message); }
    }

    internal static bool HasInvitation(string tournamentId) => HasMail(tournamentId, true);

    private static bool HasMail(string tournamentId, bool invite)
    {
        var emails = DataEmails.Emails;
        for (int i = (emails?.Count ?? 0) - 1; i >= 0; i--)
        {
            var email = emails[i];
            if (email == null) continue;
            bool authorMatches = email.Author?.Type == EmailAuthorType.Tournament && email.Author.AuthorId == tournamentId;
            if (invite)
            {
                if (authorMatches && TournamentRoster.ForMail(email)?.Id == tournamentId) return true;
            }
            else if (email.Content?.TryCast<TournamentFinalContent>() is { } result &&
                (authorMatches || result.Summary?.TournamentId == tournamentId)) return true;
        }
        return false;
    }
}


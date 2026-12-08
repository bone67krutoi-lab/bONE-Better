using System;
using System.Collections;
using System.Linq;
using System.Text;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class InviteRules
{
    internal static readonly DateTime AfterRivals=new(2026,11,16);
    internal static bool Singapore(bool major,string name,DateTime end) => major && end.Year==2026 && end.Month==12 && (name??"").Contains("Singapore",StringComparison.OrdinalIgnoreCase) && (name??"").Contains("PGL",StringComparison.OrdinalIgnoreCase);
    internal static DateTime WinterDay(bool major, string slot, DateTime start, DateTime end, DateTime original)
    {
        if (!major || end.Year < 2027 ||
            (slot != "major-winter" && (!string.IsNullOrEmpty(slot) || end.Month < 11))) return original;
        var november = new DateTime(end.Year, 11, 1);
        return november < start.AddDays(-4) ? november : original;
    }
}
internal static class SingaporeInvites
{
    private static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        patches.Patch(AccessTools.PropertyGetter(ui.Type("Invites+Ev"),"InviteDay"),postfix:new HarmonyMethod(typeof(SingaporeInvites),nameof(InviteDay)));
        // Observe committed invitation records instead of copying MajorFill's
        // reload-sensitive private generic/local-function types into a trampoline.
        patches.Patch(AccessTools.Method(ui.Type("Invites"),"MajorQuotas",new[]{typeof(DateTime),typeof(DateTime).MakeByRefType()}),postfix:new HarmonyMethod(typeof(SingaporeInvites),nameof(Quotas)));
    }
    private static bool Target(object ev) => InviteRules.Singapore(EmSkinUi.Field<bool>(ev,"Major"),EmSkinUi.Field(ev,"Name") as string,EmSkinUi.Field<DateTime>(ev,"End"));
    internal static void Processed(DateTime __0)
    {
        try {
            if(ui.Static("Invites","_recs") is not IDictionary records || ui.Call("Invites","Events") is not IEnumerable events) return;
            foreach(var ev in events) {
                if(ev==null || !Target(ev)) continue;
                string id=EmSkinUi.Field(ev,"Id") as string,me=GlobalValues.TeamId;
                if(string.IsNullOrEmpty(me) || id==null || !records.Contains(id) || EmSkinUi.Field(records[id],"St") is not IDictionary states || !states.Contains(me)) continue;
                char state=Convert.ToChar(states[me]);
                if(state=='A' || state=='P') Deliver(ev,__0,me,state);
            }
        } catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Major invites] Record notification: "+e.Message); }
    }
    private static void InviteDay(object __instance,ref DateTime __result)
    {
        if (Target(__instance))
        {
            __result = InviteRules.AfterRivals;
            return;
        }
        if (GlobalValues.IsDefaultDB || !EmSkinUi.Field<bool>(__instance, "Major")) return;
        var calendar = EmSkinUi.Field(__instance, "Cal");
        var slot = calendar == null ? null : EmSkinUi.Field(calendar, "Slot") as string;
        var date = InviteRules.WinterDay(true, slot, EmSkinUi.Field<DateTime>(__instance, "Start"),
            EmSkinUi.Field<DateTime>(__instance, "End"), __result);
        if (date == __result) return;
        string id = EmSkinUi.Field(__instance, "Id") as string;
        if (id != null && ui.Static("Invites", "_recs") is IDictionary records && records[id] is { } record &&
            EmSkinUi.Field(record, "Sent") is DateTime sent && sent != default && sent < date)
            return; // Preserve invitations already issued in an existing career.
        __result = date;
    }
    private static void Quotas(DateTime __0,ref DateTime __1,ref (int[] s3,int[] s2,string from) __result)
    {
        // A November-start world has no simulated June Major. Use its real regional results
        // only when the native system would otherwise fall back to Budapest 2025.
        if(GlobalValues.IsDefaultDB || GlobalValues.StartGameDate.Ticks<RealisticCareer.Start.Ticks || __0.Year!=2026 || __0.Month<11 || !(__result.from??"").Contains("Budapest",StringComparison.OrdinalIgnoreCase)) return;
        __1=new DateTime(2026,6,2);
        __result=(new[]{6,2,0},new[]{6,1,1},"IEM Cologne Major 2026 (real)");
    }
    private const string OldRussian = "Участие подтверждено автоматически.";
    private const string OldEnglish = "Participation is confirmed automatically.";
    private const string NewRussian = "Подтвердите участие или отклоните приглашение.";
    private const string NewEnglish = "Accept or decline the invitation.";

    private static void Deliver(object ev, DateTime today, string me, char state)
    {
        try {
            if(today<InviteRules.AfterRivals || today>=EmSkinUi.Field<DateTime>(ev,"Start")) return;
            var tournament=EmSkinUi.Field<DataTournament>(ev,"T");
            if(tournament==null)return;
            int stage=(int)ui.Call("Invites","ExplicitStage",tournament,me);
            if(stage<1 || stage>3) return;
            var team=DataBase<DataTeams,DataTeam>.Get(me); if(team==null) return;
            var ledger=team.SentContractExpiryKeys??(team.SentContractExpiryKeys=new Il2CppSystem.Collections.Generic.List<string>());
            string suffix=Convert.ToBase64String(Encoding.UTF8.GetBytes(tournament.Id));
            string token="better-major-invite|"+suffix;
            string choice="better-major-choice|"+suffix;
            bool delivered=ledger.Contains(token) && TournamentBulletins.HasInvitation(tournament.Id);
            // A save's delivery marker is not proof the mailbox still contains
            // the invitation. Recover pending mail only while a response is valid.
            if (state == 'P' && !CanRespond(ev,tournament,today)) return;
            if(!ledger.Contains(choice) && CanRespond(ev,tournament,today))
            {
                var old=delivered?PreviousAutomaticMail(tournament.Id):null;
                if(!delivered || old!=null)
                {
                    if(state=='A') ui.Call("Invites","Add",today,tournament.Id,me,'P');
                    state='P';
                    if(old!=null) old.WithBodyBeforeContent(old.BodyBeforeContent.Replace(OldRussian,NewRussian).Replace(OldEnglish,NewEnglish));
                    ledger.Add(choice);
                }
            }
            if(delivered) return;
            bool ru=string.Equals(ui.Static("Tr","Lang")?.ToString(),"RU",StringComparison.OrdinalIgnoreCase);
            int rank=(int)ui.Call("Invites","MyRank",today);
            string name=EmSkinUi.Field(ev,"Name") as string;
            var mail=new DataEmail(EmailAuthorFactory.Create(tournament),true) {Date=new Il2CppSystem.DateTime(today.Ticks),IsRead=false};
            mail.WithSubject(ru?"Приглашение на "+name:"Invitation to "+name);
            string body=ru
                ? "Ваша команда получила прямое приглашение на <b>"+name+"</b> по рейтингу VRS после BLAST Rivals.\n\nЭтап "+stage+"."+(rank>0?" Место в общем рейтинге: <b>#"+rank+"</b>.":"")+"\n\n"+(state=='P'?NewRussian:OldRussian)
                : "Your team has received a direct invitation to <b>"+name+"</b> based on the VRS ranking after BLAST Rivals.\n\nStage "+stage+"."+(rank>0?" Global ranking: <b>#"+rank+"</b>.":"")+"\n\n"+(state=='P'?NewEnglish:OldEnglish);
            mail.WithBodyBeforeContent(body); DataEmails.Add(mail); if (!ledger.Contains(token)) ledger.Add(token);
            BetterPlugin.Instance.Log.LogInfo("[Better/Major invites] "+me+" invited to "+name+", Stage "+stage+"; notification delivered once.");
        } catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Major invites] "+e.Message); }
    }

    private static bool CanRespond(object ev, DataTournament tournament, DateTime today) =>
        tournament.State is TournamentState.Upcoming or TournamentState.Registration &&
        today < (DateTime)ui.Call("Invites","EntryDay",ev) &&
        (int)ui.Call("Invites","Entered",tournament)==0;

    private static DataEmail PreviousAutomaticMail(string tournamentId)
    {
        var emails=DataEmails.Emails;
        for(int i=(emails?.Count??0)-1;i>=0;i--)
        {
            var email=emails[i];
            if(email?.IsIncoming!=true || email.Author?.Type!=EmailAuthorType.Tournament ||
                email.Author.AuthorId!=tournamentId || email.Content!=null) continue;
            var body=email.BodyBeforeContent;
            if(body?.Contains(OldRussian)==true || body?.Contains(OldEnglish)==true) return email;
        }
        return null;
    }
}


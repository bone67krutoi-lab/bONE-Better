using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class AcademyMail {
    internal static void Attach(EmSkinUi ui,Harmony patches){
        SquadTalk.Attach(patches);
        var ailments=ui.Type("Ailments");
        var route=new HarmonyMethod(typeof(AcademyMail),nameof(RoutePhysio));
        patches.Patch(AccessTools.Method(ailments,"Mail"),transpiler:route);
        patches.Patch(AccessTools.Method(ailments,"Start"),transpiler:route);
        patches.Patch(AccessTools.Method(typeof(TrainingEventEngine),"ClickReport"),prefix:new HarmonyMethod(typeof(AcademyMail),nameof(TrainingAuthor)));
        patches.Patch(AccessTools.Method(typeof(UserEventEngine),"SendInjuryRecoveryEmail"),prefix:new HarmonyMethod(typeof(AcademyMail),nameof(RecoveryAuthor)));
    }
    static IEnumerable<CodeInstruction> RoutePhysio(IEnumerable<CodeInstruction> instructions){
        var lookup=AccessTools.Method(typeof(DataStaffs),"GetMyStaffByRole",new[]{typeof(StaffRole)});
        foreach(var instruction in instructions){
            if(instruction.Calls(lookup)){
                var load=new CodeInstruction(OpCodes.Ldarg_0);
                load.labels.AddRange(instruction.labels);instruction.labels.Clear();
                yield return load;
                instruction.operand=AccessTools.Method(typeof(AcademyMail),nameof(ForPlayer));
            }
            yield return instruction;
        }
    }
    static DataStaff ForPlayer(StaffRole role,DataPlayer p)=>p==null || string.IsNullOrEmpty(p.TeamId)?null:DataStaffs.GetByRoleAndTeam(role,p.TeamId);
    static bool TrainingAuthor(StaffRole __0,DataPlayer __1,ref DataStaff __2){
        if(__1==null || __1.TeamId!=GlobalValues.DataTeam?.GetAcademyTeam()?.Id)return true;
        __2=ForPlayer(__0,__1);
        return __2!=null;
    }
    static bool RecoveryAuthor(DataPlayer __0,ref DataStaff __1){
        if(__0==null || __0.TeamId!=GlobalValues.DataTeam?.GetAcademyTeam()?.Id)return true;
        __1=ForPlayer(StaffRole.Physiotherapist,__0);
        if(__1!=null)return true;
        var team=DataBase<DataTeams,DataTeam>.Get(__0.TeamId);
        if(team!=null)Send(EmailAuthorFactory.Create(team),ModLocale.Pick("Восстановление · ","Recovery · ")+__0.Nick,ModLocale.Pick(__0.Nick+" восстановился после травмы.",__0.Nick+" has recovered from injury."));
        return false;
    }
    internal static void Send(EmailAuthor author,string title,string body){
        var mail=new DataEmail(author,true,new AcknowledgementContent()){Date=GlobalValues.CurrentDate,IsRead=false};
        mail.WithSubject(title);mail.WithBodyBeforeContent(body);mail.WithActiveState();DataEmails.Add(mail);
    }
    internal static void Monthly(DataTeam main,DateTime day,Il2CppSystem.Collections.Generic.List<string> keys){
        string marker="better-academy-month|"+day.ToString("yyyy-MM");
        if(keys.Contains(marker))return;
        var squad=main.GetAcademyTeam();
        if(squad==null || squad.Id==main.Id)return;
        var coach=DataStaffs.GetByRoleAndTeam(StaffRole.Coach,squad.Id);
        if(coach==null || coach.TeamId!=squad.Id)return;
        var players=squad.GetMainSquadThenBench()?.ToArray().Where(p=>p!=null && p.TeamId==squad.Id).ToArray();
        if(players==null || players.Length==0)return;
        var engine=TrainingEventEngine.Instance;
        var talks=TalkEventEngine.Instance;
        if(engine==null || talks==null)return;
        foreach(var player in players){
            if(engine.ReturnIsUserTraining(player,coach))continue;
            talks.CreateDialogBySubject(DialogSubject.technical_training_of_the_team,coach,player.Nick);
            break;
        }
        keys.Add(marker);
    }
}

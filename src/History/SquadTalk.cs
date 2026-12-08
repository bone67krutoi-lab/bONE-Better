using System;
using System.Linq;
using HarmonyLib;
namespace IamgriBetter.History;
internal static class SquadTalk {
    internal static void Attach(Harmony h){
        Hook(typeof(DataEmails),"Add",nameof(Mail));
        Hook(typeof(TalkEventEngine),"CreateDialog",nameof(Dialog));
        Hook(typeof(TalkEventEngine),"CreateDialogBySubject",nameof(Subject));
        Hook(typeof(TrainingEventEngine),"GetDailyTrainingDelta",nameof(Delta));
        void Hook(Type t,string m,string n)=>h.Patch(AccessTools.Method(t,m),prefix:new HarmonyMethod(typeof(SquadTalk),n));
    }
    static bool Delta(DataPlayer __0,DataStaff __1,ref float __result){
        if(__0==null || __1==null || __0.TeamId==__1.TeamId)return true;
        var main=GlobalValues.DataTeam;var a=main?.GetAcademyTeam();
        if(a==null || !((__0.TeamId==a.Id && __1.TeamId==main.Id)||(__0.TeamId==main.Id && __1.TeamId==a.Id)))return true;
        __result=0;return false;
    }
    static bool Dialog(int __0,ref DataUser __1,string __3){
        if(__1==null || string.IsNullOrWhiteSpace(__3))return true;
        var dialog=DataChatDialogs.ReturnChatDialogById(__0);
        return dialog==null || Subject(dialog.Subject,ref __1,__3);
    }
    static bool Subject(DialogSubject __0,ref DataUser __1,string __2){
        if(__1==null || string.IsNullOrWhiteSpace(__2))return true;
        var role=__0 switch{
            DialogSubject.technical_training_of_the_team=>StaffRole.Coach,
            DialogSubject.psychology_training_of_the_team or DialogSubject.psychological_help=>StaffRole.Psychologist,
            DialogSubject.physio_training_of_the_team or DialogSubject.treatment_of_the_injured=>StaffRole.Physiotherapist,
            _=>StaffRole.None};
        if(role==StaffRole.None)return true;
        var main=GlobalValues.DataTeam;var academy=main?.GetAcademyTeam();
        if(main==null || (__1.TeamId!=main.Id && __1.TeamId!=academy?.Id))return true;
        var p=DataBase<DataPlayers,DataPlayer>.Get(__2);
        if(p==null){
            var hits=new[]{main,academy}.Where(t=>t!=null).SelectMany(t=>t.GetAllPlayers()?.ToArray()??Array.Empty<DataPlayer>()).Where(x=>x!=null && string.Equals(x.Nick,__2,StringComparison.OrdinalIgnoreCase)).DistinctBy(x=>x.Id).Take(2).ToArray();
            if(hits.Length==1)p=hits[0];
        }
        if(p==null || (p.TeamId!=main.Id && p.TeamId!=academy?.Id))return true;
        var assigned=DataStaffs.GetByRoleAndTeam(role,p.TeamId);
        if(assigned!=null && (__0==DialogSubject.technical_training_of_the_team || __0==DialogSubject.physio_training_of_the_team || __0==DialogSubject.psychology_training_of_the_team)
            && TrainingEventEngine.Instance?.ReturnIsUserTraining(p,assigned)==true)return false;
        if(p.TeamId==__1.TeamId)return true;
        __1=DataStaffs.GetByRoleAndTeam(role,p.TeamId);
        return __1!=null && __1.TeamId==p.TeamId;
    }
    static bool Mail(DataEmail __0){
        if(__0?.Author?.Type!=EmailAuthorType.Staff || !__0.IsIncoming)return true;
        var staff=DataBase<DataStaffs,DataStaff>.Get(__0.Author.AuthorId);
        if(staff==null || staff.Role is not (StaffRole.Coach or StaffRole.Psychologist or StaffRole.Physiotherapist) || staff.TeamId!=GlobalValues.DataTeam?.GetAcademyTeam()?.Id)return true;
        // Interactive letters must keep their game actions.
        if(__0.Content!=null && __0.Content.TryCast<AcknowledgementContent>()==null && __0.Content.TryCast<TrainingReportContent>()==null)return true;
        var body=__0.Subject+"\n"+__0.BodyBeforeContent;
        var report=__0.Content?.TryCast<TrainingReportContent>();
        if(report?.Data!=null)foreach(var entry in report.Data)body+="\n"+entry.Key+" · "+entry.Value.ToString("+0.00;-0.00;0.00");
        return !Notify(staff,body+"\n"+__0.BodyAfterContent);
    }
    internal static bool Notify(DataStaff staff,string text){
        var list=DataTalks.Talks;if(list==null)return false;
        var talk=list.ToArray().FirstOrDefault(t=>t!=null && t.UserId==staff.Id && t.AuthorType==TypeAuthor.STAFF);
        bool fresh=talk==null;
        talk??=new DataTalk(staff,TypeAuthor.STAFF);
        var messages=talk.Messages??=new();
        var msg=new ChatMessage(Guid.NewGuid().ToString("N"),text,new(),TypeMessage.RESULT,DialogSubject.technical_training_of_the_team,false);
        var notice=new TalkMessage{Message=msg,Date=GlobalValues.CurrentDate,UserId=staff.Id,IsRead=false};
        if(!fresh && !talk.IsEnd && messages.Count>0)messages.Insert(messages.Count-1,notice);
        else{messages.Add(notice);talk.IsEnd=true;}
        if(fresh)list.Add(talk);
        DataTalks.EnsureMessageLimit(talk);
        TalkEventEngine.Instance?.InvokeEvents();
        return true;
    }
}

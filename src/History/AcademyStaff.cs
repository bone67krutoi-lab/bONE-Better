using System;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using TMPro;

namespace IamgriBetter.History;

internal static class AcademyStaff
{
    static EmSkinUi ui;
    static object button;
    static DataStaff member;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        HarmonyMethod Hook(string name)=>new(typeof(AcademyStaff),name);
        patches.Patch(AccessTools.Method(typeof(TrainingEventEngine),"BeforeNextDay"),prefix:new HarmonyMethod(typeof(AcademyStaff),nameof(TrainingDay)){priority=Priority.First});
        patches.Patch(AccessTools.Method(typeof(DataTrainings),"Initialize"),postfix:Hook(nameof(Repair)));
        patches.Patch(AccessTools.Method(ui.Type("TrainingTab"),"FillTraining"),prefix:Hook(nameof(PlayerScope)),finalizer:Hook(nameof(EndScope)));
        patches.Patch(AccessTools.Method(ui.Type("TrainingPage"),"Fill"),prefix:Hook(nameof(PageScope)),finalizer:Hook(nameof(EndScope)));
        patches.Patch(AccessTools.Method(ui.Type("TrainingTab"),"FindStaff"),postfix:Hook(nameof(SquadCoaches)));
        patches.Patch(AccessTools.Method(ui.Type("TrainingPage"),"FillCards"),prefix:Hook(nameof(CardPlayers)));
        patches.Patch(AccessTools.Method(ui.Type("TrainingPage"),"AutoSchedule"),prefix:Hook(nameof(Schedule)));
        patches.Patch(AccessTools.Method(typeof(TrainingWindow),"OnAutoFill"),prefix:Hook(nameof(AutoFill)),finalizer:Hook(nameof(RestoreAutoFill)));
        AcademyTable.Attach(ui,patches);
        AcademyRoles.Attach(patches);
        AcademyHiring.Attach(ui,patches);
        AcademyMaps.Attach(ui,patches);
        patches.Patch(AccessTools.Method(typeof(SlotController),"MoveAcademyStaffToParentClub"),prefix:new HarmonyMethod(typeof(AcademyStaff),nameof(KeepStaff)));
        patches.Patch(AccessTools.Method(ui.Type("StaffPage"),"FillMain"),postfix:new HarmonyMethod(typeof(AcademyStaff),nameof(Show)));
        patches.Patch(AccessTools.Method(typeof(TrainingEventEngine),"UpdateTrainPlan"),prefix:new HarmonyMethod(typeof(AcademyStaff),nameof(Plan)));
    }
    static bool Schedule(int __0){
        var team=PageTeam();
        var roles=new[]{StaffRole.Coach,StaffRole.Psychologist,StaffRole.Physiotherapist};
        if(team==null || !team.IsAcademy || __0<0 || __0>=roles.Length)return true;
        var coach=Coach(team,roles[__0]);if(coach==null)return false;
        var allowed=TrainingWindow._attributesPair[roles[__0]];
        int limit=(int)ui.Call("TrainingTab","Limit");
        var squad=team.GetMainSquadThenBench();
        if(squad==null || TrainingEventEngine.Instance==null)return false;
        foreach(var player in squad){
            if(player==null || player.TeamId!=team.Id || !player.IsActiveForTrainings())continue;
            var attributes=new List<AttributeType>();foreach(var attr in allowed)attributes.Add(attr);
            attributes.Sort((a,b)=>player.Attributes.GetValue(a).CompareTo(player.Attributes.GetValue(b)));
            if(ui.Call("RolePlans","Pick",player,roles[__0],limit) is List<AttributeType> rolePlan)attributes=rolePlan;
            var chosen=new Il2CppSystem.Collections.Generic.HashSet<AttributeType>();
            for(int i=0;i<Math.Min(limit,attributes.Count);i++)chosen.Add(attributes[i]);
            TrainingEventEngine.Instance.UpdateTrainPlan(chosen,player,coach);
        }
        AccessTools.Field(ui.Type("TrainingPage"),"_dirty").SetValue(null,true);
        AccessTools.Field(ui.Type("TrainingPage"),"_trendDay").SetValue(null,-1L);
        return false;
    }
    static DataTeam Main() => DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);
    static DataStaff Coach(DataTeam team, StaffRole role)
    {
        if(team?.FullStaff==null)return null;
        foreach(string id in team.FullStaff){
            var s=DataBase<DataStaffs,DataStaff>.Get(id);
            if(s!=null && s.TeamId==team.Id && s.Role==role)return s;
        }
        return null;
    }
    static string repairedScope;
    static IntPtr repairedTeam;
    static void TrainingDay(){
        var team=Main();
        string scope=SlotController.CurrentSlot+"|"+team?.Id;
        if(team!=null && (repairedScope!=scope || repairedTeam!=team.Pointer)){
            Repair();repairedScope=scope;repairedTeam=team.Pointer;
        }
        AcademyMaps.WithoutMapPools();
    }
    static void Repair()
    {
        var plans=DataTrainings.Trainings;
        var main=Main(); var academy=main?.GetAcademyTeam();
        if(plans==null || academy==null || academy.Id==main.Id)return;
        var ownStaff=new HashSet<string>(StringComparer.Ordinal);
        foreach(var team in new[]{main,academy}){
            if(team.FullStaff!=null)foreach(string id in team.FullStaff)ownStaff.Add(id);
        }
        for(int i=plans.Count-1;i>=0;i--){
            var plan=plans[i];
            if(plan==null || !ownStaff.Contains(plan.StaffId))continue;
            var p=plan.DataPlayer; var s=plan.DataStaff;
            if(p==null || s==null || p.TeamId==s.TeamId)continue;
            bool crossed=(p.TeamId==main.Id && s.TeamId==academy.Id)||(p.TeamId==academy.Id && s.TeamId==main.Id);
            if(!crossed)continue;
            var replacement=Coach(p.TeamId==main.Id?main:academy,s.Role);
            if(replacement!=null){
                DataTraining existing=null;
                foreach(var candidate in plans)
                    if(candidate?.PlayerId==p.Id && candidate.StaffId==replacement.Id){existing=candidate;break;}
                if(existing==null){plan.StaffId=replacement.Id; plan.DataStaff=replacement;continue;}
                if(existing.Attributes!=null && plan.Attributes!=null)
                    foreach(var attr in plan.Attributes)if(!existing.Attributes.Contains(attr))existing.Attributes.Add(attr);
            }
            plans.RemoveAt(i);
        }
    }
    static DataTeam trainingSquad;
    static void PlayerScope(DataPlayer __0,out DataTeam __state){
        __state=trainingSquad;trainingSquad=__0==null || string.IsNullOrEmpty(__0.TeamId)?null:DataBase<DataTeams,DataTeam>.Get(__0.TeamId);
    }
    static DataTeam PageTeam(){
        var team=Main();return (int)ui.Static("TrainingPage","_teamTab")==1?team?.GetAcademyTeam():team;
    }
    static void PageScope(out DataTeam __state){__state=trainingSquad;trainingSquad=PageTeam();}
    static void EndScope(DataTeam __state){trainingSquad=__state;}
    sealed record AutoState(DataStaff Staff,Il2CppSystem.Collections.Generic.List<DataPlayer> Players);
    static bool AutoFill(TrainingWindow __instance,out AutoState __state){
        __state=null;
        if(trainingSquad==null)return true;
        var coach=Coach(trainingSquad,__instance._trainingType);
        if(coach==null)return false;
        var squad=trainingSquad.GetMainSquadThenBench();
        if(squad==null)return false;
        __state=new(__instance._staff,__instance._players);
        __instance._staff=coach;__instance._players=squad;
        return true;
    }
    static void RestoreAutoFill(TrainingWindow __instance,AutoState __state){
        if(__state==null)return;
        __instance._players=__state.Players;__instance._staff=__state.Staff;
    }
    static void SquadCoaches(){
        if(trainingSquad==null)return;
        var staff=(Dictionary<StaffRole,DataStaff>)ui.Static("TrainingTab","_staff");
        if(staff==null)return;
        staff.Clear();
        if(trainingSquad.FullStaff==null)return;
        foreach(string id in trainingSquad.FullStaff){
            var s=DataBase<DataStaffs,DataStaff>.Get(id);
            if(s!=null && s.TeamId==trainingSquad.Id)staff.TryAdd(s.Role,s);
        }
    }
    static void CardPlayers(ref List<DataPlayer> __0){
        __0??=new List<DataPlayer>();
        if(trainingSquad!=null)__0=__0.FindAll(p=>p!=null && p.TeamId==trainingSquad.Id);
    }
    static bool KeepStaff(ref int __result){__result=0;return false;}
    static bool Plan(DataPlayer __1,ref DataStaff __2)
    {
        if(__1==null || __2==null || __1.TeamId==__2.TeamId)return true;
        var main=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);
        var academy=main?.GetAcademyTeam();
        if(academy==null || !((__1.TeamId==academy.Id && __2.TeamId==main.Id)||(__1.TeamId==main.Id && __2.TeamId==academy.Id)))return true;
        __2=Coach(__1.TeamId==main.Id?main:academy,__2.Role);
        return __2!=null && __2.TeamId==__1.TeamId;
    }
    static void Show(DataStaff __0)
    {
        var header=ui.Static("StaffPage","_header") as GameObject;if(header==null)return;
        member=__0;
        var go=header.transform.Find("BetterStaffSquad")?.gameObject;
        var main=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);
        var academy=main?.GetAcademyTeam();
        if(member==null || academy==null || academy.Id==main.Id || (member.TeamId!=main.Id && member.TeamId!=academy.Id)){
            if(go!=null)go.SetActive(false);return;
        }
        if(go==null){
            button=ui.Call("GearKit","Button",header.transform,"BetterStaffSquad","",13f,false,(Action)Move,(List<IntPtr>)ui.Static("StaffPage","_clickables"));
            ui.Call("GearKit","PlaceButton",button,520f,78f,214f,32f);
            ui.Call("GearKit","Outline",button,8f);
            go=EmSkinUi.Field<GameObject>(button,"Go");
        }
        go.SetActive(true);
        EmSkinUi.Field<TMP_Text>(button,"Label").text=member.TeamId==main.Id
            ? ModLocale.Pick("Перевести в штаб академии","Move to academy staff")
            : ModLocale.Pick("Перевести в основной штаб","Move to main staff");
    }
    static void Move()
    {
        var s=member;if(s==null || ui.Static("Day","Running") is true)return;
        var main=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);var academy=main?.GetAcademyTeam();
        if(academy==null || academy.Id==main.Id)return;
        var from=DataBase<DataTeams,DataTeam>.Get(s.TeamId);
        if(from==null || (from.Id!=main.Id && from.Id!=academy.Id))return;
        var to=from.Id==main.Id?academy:main;
        var occupant=Coach(to,s.Role);
        if(occupant!=null && occupant.Id!=s.Id){
            EmSkinUi.Field<TMP_Text>(button,"Label").text=ModLocale.Pick("Должность уже занята: ","Role already filled: ")+occupant.Nick;
            return;
        }
        if(!from.FullStaff.Contains(s.Id) || to.FullStaff.Contains(s.Id))return;
        try{
            from.RemoveUser(s);to.AddUser(s);
            if(s.TeamId!=to.Id || !to.FullStaff.Contains(s.Id))throw new InvalidOperationException("Staff move was not applied");
        }catch{
            if(to.FullStaff.Contains(s.Id))to.RemoveUser(s);
            if(!from.FullStaff.Contains(s.Id))from.AddUser(s);
            throw;
        }
        Repair();
        Show(s);
    }
}


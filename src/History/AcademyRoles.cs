using System;
using System.Collections.Generic;
using HarmonyLib;
namespace IamgriBetter.History;

internal static class AcademyRoles {
    static string slot;
    static string source;
    static readonly Dictionary<string,string> coaches=new(StringComparer.Ordinal);
    internal static void Attach(Harmony h){
        h.Patch(AccessTools.Method(typeof(DataTeam),"AddUser"),prefix:new HarmonyMethod(typeof(AcademyRoles),nameof(Before)),postfix:new HarmonyMethod(typeof(AcademyRoles),nameof(After)));
    }
    static void Before(DataTeam __instance,DataUser __0,out DataStaff __state){
        __state=__instance.IsAcademy?__0?.TryCast<DataStaff>():null;
        if(__state?.Role!=StaffRole.Coach)__state=null;
    }
    static void After(DataTeam __instance,DataStaff __state){
        if(__state==null || __state.TeamId!=__instance.Id || GlobalValues.IsDefaultDB)return;
        __state.Role=StaffRole.Coach;
        if(GlobalValues.DataTeam?.GetAcademyTeam()?.Id!=__instance.Id)return;
        string key="better-academy-coach:"+__state.Id;
        if(DataBase<PlayerStatsDatabase,EntityStats>.Get(key)==null)
            DataBase<PlayerStatsDatabase,EntityStats>.Add(new EntityStats(key));
    }
    internal static void Restore(DataTeam team){
        if(team?.FullStaff==null)return;
        foreach(var id in team.FullStaff){
            var staff=DataBase<DataStaffs,DataStaff>.Get(id);
            if(staff==null || staff.TeamId!=team.Id || staff.Role!=StaffRole.EventManager)continue;
            if(DataBase<PlayerStatsDatabase,EntityStats>.Get("better-academy-coach:"+id)!=null){staff.Role=StaffRole.Coach;continue;}
            if(!EmdbCsvOverride.TryGet("Staff.csv",out var csv) || string.IsNullOrEmpty(csv))continue;
            if(slot!=SlotController.CurrentSlot || !ReferenceEquals(source,csv) && source!=csv){
                coaches.Clear();slot=SlotController.CurrentSlot;source=csv;
                StartingPeople.Read(csv,header=>{
                    int key=Array.IndexOf(header,"Id"),role=Array.IndexOf(header,"Role"),nick=Array.IndexOf(header,"Nick");
                    return row=>{if(key>=0 && role>=0 && nick>=0 && row[role].Equals("Coach",StringComparison.OrdinalIgnoreCase))coaches[row[key]]=row[nick];};
                });
            }
            if(coaches.TryGetValue(id,out var name) && string.Equals(name,staff.Nick,StringComparison.OrdinalIgnoreCase))staff.Role=StaffRole.Coach;
        }
    }
}

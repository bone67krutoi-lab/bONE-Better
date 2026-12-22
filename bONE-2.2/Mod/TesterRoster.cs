using HarmonyLib;
using System.Reflection;
using UnityEngine;
namespace Bone22;

// Only the two mod-owned ids are withdrawn. Never edit a player's save archive directly.
internal static class TesterRoster {
    const string A="bone-tester-koch",B="bone-tester-sanya_dolbaeb";
    static string scope;
    static readonly HashSet<string> attempted=new();
    static float next;
    static bool warned;
    internal static void Attach(){
        var type=Plugin.TypeOf("IamgriBetter.History.TesterPlayers");
        Plugin.Hooks.Patch(AccessTools.Method(type,"Tick"),postfix:new HarmonyMethod(typeof(TesterRoster),nameof(OnPool)));
        Plugin.Hooks.Patch(AccessTools.Method(Plugin.TypeOf("IamgriBetter.History.CareerOptions"),"TesterFilter"),
            postfix:new HarmonyMethod(typeof(TesterRoster),nameof(Hide)));
        var faceit=Plugin.TypeOf("IamgriBetter.History.FaceitScouting");
        Plugin.Hooks.Patch(AccessTools.Method(faceit,"DisplayNick"),postfix:new HarmonyMethod(typeof(TesterRoster),nameof(ArchiveLabel)));
        var field=AccessTools.Field(type,"Roster");
        AccessTools.Method(typeof(TesterRoster),nameof(Filter)).MakeGenericMethod(field.FieldType.GetElementType()).Invoke(null,new object[]{field});
    }
    static void Filter<T>(FieldInfo field){
        ref var roster=ref AccessTools.StaticFieldRefAccess<T[]>(field)();
        var get=AccessTools.PropertyGetter(typeof(T),"Id");
        var filtered=roster.Where(e=>(string)get.Invoke(e,null) is not (A or B)).ToArray();
        Plugin.Info($"Tester roster {roster.Length} -> {filtered.Length}");
        roster=filtered;
    }
    // Saved FACEIT results have independent snapshots. Keep the ten lines and
    // all historical scores intact, without exposing withdrawn tester handles.
    static void ArchiveLabel(object __0,ref string __result){
        if(__result!="SANYA_DOLBAEB"&&__result!="koch"&&__result!="KOCH")return;
        if(__0!=null&&AccessTools.PropertyGetter(__0.GetType(),"Id")?.Invoke(__0,null) is string id){
            if(id==A)__result="Архив 01";
            if(id==B)__result="Архив 02";
        }
    }
    static void Hide(ref string __result){
        __result=string.IsNullOrEmpty(__result)?A+","+B:__result+","+A+","+B;
    }
    static void OnPool(){
        if(Time.unscaledTime<next||CalendarController.IsDayBeingComputed)return;
        next=Time.unscaledTime+1;
        try{
            if(GlobalValues.IsDefaultDB||string.IsNullOrEmpty(SlotController.CurrentSlot)||MainWindows.Instance?._currentWindowName!="home")return;
            if(ContractEngine.Instance==null)return;
            if(scope!=SlotController.CurrentSlot){attempted.Clear();scope=SlotController.CurrentSlot;}
            Withdraw(A);
            Withdraw(B);
        }catch(Exception e){if(!warned)Plugin.Warn("Legacy roster: "+e.Message);warned=true;}
    }
    static void Withdraw(string id){
        var p=DataBase<DataPlayers,DataPlayer>.Get(id);
        if(p==null||p.Id!=id||p.Retired&&string.IsNullOrEmpty(p.TeamId))return;
        // A retired player still on a roster can be unretired by EM26 on load.
        // Let the game unlink the contract first. Keep the player key for historical matches.
        if(!string.IsNullOrEmpty(p.TeamId)){
            if(!attempted.Add(id+"|"+p.Pointer))return;
            ContractEngine.Instance.EndContract(p,false,DepartureReason.Retired);
            if(!string.IsNullOrEmpty(p.TeamId)){
                Plugin.Warn("Retirement deferred, contract still active: "+id);return;
            }
        }
        if(!p.Retired){
            p.RetirementStaffPlan=RetirementStaffOutcome.None;
            RetirementRoll.ForceRetire(p);
        }
        Plugin.Info("Withdrawn tester "+id+" retired="+p.Retired);
    }
}
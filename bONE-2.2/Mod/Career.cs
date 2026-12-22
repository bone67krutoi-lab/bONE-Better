using HarmonyLib;
using System.Reflection;
using UnityEngine;
namespace Bone22;

internal static class Career {
    static int lastLadder=-1;
    static FieldInfo cancellation,request,source,person,redraw,focus,surfaced;
    static Func<bool> inboxActive;
    static Func<Il2CppSystem.Collections.Generic.List<DataEmail>,DataEmail,bool> contains;
    static HarmonyMethod Patch(string name)=>new(typeof(Career),name);
    internal static void Attach(){
        // EM26 1.1.4.8 has active negotiations absent from the 2.1 lookup.
        // Use the mod's existing fail-safe from the first call, including days
        // between its periodic samples. The native decision stays authoritative.
        if(Application.version=="1.1.4.8"){
            var speed=Plugin.TypeOf("IamgriBetter.History.CareerSpeedOptimizer");
            if(speed!=null)AccessTools.Field(speed,"disabledDataOffers")?.SetValue(null,true);
        }
        // During loading, squads exist before ContractEngine.Awake. Defer the
        // whole poll before it records the week as processed. Never replay a
        // partially executed transfer or invoke EndContract ourselves.
        var squads=Plugin.TypeOf("SquadMoves");
        if(squads!=null)Plugin.Hooks.Patch(AccessTools.Method(squads,"Tick"),prefix:Patch(nameof(ContractsReady)));
        var faceit=Plugin.TypeOf("IamgriBetter.History.FaceitScouting");
        FieldInfo Required(Type type,string field)=>AccessTools.Field(type,field)??throw new MissingFieldException(field);
        cancellation=Required(faceit,"periodCancellation");
        request=Required(faceit,"periodRequest");
        source=Required(faceit,"requestedView");
        person=Required(faceit,"requestedPlayer");
        redraw=Required(faceit,"periodNeedsRender");
        foreach(var name in new[]{"BackToRanking","Close"})
            Plugin.Hooks.Patch(AccessTools.Method(faceit,name),postfix:Patch(nameof(LeaveProfile)));
        Plugin.Hooks.Patch(AccessTools.Method(faceit,"TickLadder"),prefix:Patch(nameof(Once)));
        var inbox=Plugin.TypeOf("IamgriBetter.History.InboxTaskRecovery");
        focus=Required(inbox,"pendingFocusEmail");
        surfaced=Required(inbox,"surfacedThisVisit");
        inboxActive=AccessTools.PropertyGetter(Plugin.TypeOf("InboxPage"),"Active").CreateDelegate<Func<bool>>();
        contains=AccessTools.Method(inbox,"ContainsEmail").CreateDelegate<Func<Il2CppSystem.Collections.Generic.List<DataEmail>,DataEmail,bool>>();
        Plugin.Hooks.Patch(AccessTools.Method(inbox,"AfterInboxTick"),prefix:Patch(nameof(CheckFocus)));
        Plugin.Info("FACEIT lifetime and inbox guards enabled");
    }
    static bool ContractsReady()=>ContractEngine.Instance!=null;
    // TickImages can run both during a render and during BetterPlugin.Tick.
    // Only collapse the repeated ladder work. Image and filter updates still run.
    static bool Once(){
        int frame=Time.frameCount;
        if(lastLadder==frame)return false;
        lastLadder=frame;
        return true;
    }
    // DestroyProfile also runs during a change of period, so it is not a close event.
    static void LeaveProfile(){
        if(source.GetValue(null)==null && cancellation.GetValue(null)==null)return;
        var token=cancellation.GetValue(null) as CancellationTokenSource;
        var task=request.GetValue(null) as Task;
        cancellation.SetValue(null,null);
        redraw.SetValue(null,false);
        request.SetValue(null,null);
        source.SetValue(null,null);
        person.SetValue(null,null);
        if(token==null)return;
        try{
            token.Cancel();
            if(task==null || task.IsCompleted)token.Dispose();
            else task.ContinueWith(_=>token.Dispose(),TaskScheduler.Default);
        }catch(Exception e){Plugin.Warn("FACEIT request cleanup: "+e.Message);}
    }
    static void CheckFocus(){
        if(!inboxActive() || focus.GetValue(null) is not DataEmail pending)return;
        // A queued notification may outlive deletion or a career change.
        // Compare native identity, never an id from another save.
        var list=DataEmails.Emails;
        if(list==null || contains(list,pending))return;
        focus.SetValue(null,null);
        surfaced.SetValue(null,false);
    }
}

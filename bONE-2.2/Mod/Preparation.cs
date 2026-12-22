using System.Collections;
using System.Reflection;
using System.Diagnostics;
using HarmonyLib;
using UnityEngine;
namespace Bone22;

// Only prepare layout under an inactive parent. Never simulate navigation,
// change filters, invoke a purchase, or query the roster to warm a view.
internal static class Preparation {
    static FieldInfo win,players,root,rows,size;
    static MethodInfo build,row;
    static GameObject owner;
    static string slot;
    static int since,step;
    static bool attached,skip;
    static int initialFrame=-1;
    // IAMGRI retries until the key is populated. Defer just its first unforced
    // fill so it cannot block the frame that opens the native scouting window.
    static bool Refresh(object __instance,bool __0){
        if(__0||!attached||players.GetValue(null)!=__instance)return true;
        if(initialFrame<0)initialFrame=Time.frameCount;
        return Time.frameCount!=initialFrame;
    }
    static FieldInfo pageFrame,barFrame,barWin;
    static int opened=-1;
    // Missed discovery can otherwise leave the game's default table visible for
    // hundreds of frames. Nudge only a missing window, after first presentation.
    static void Schedule(FieldInfo counter,int retry){
        bool searched=(bool)AccessTools.Field(counter.DeclaringType,"_searched").GetValue(null);
        int n=(int)counter.GetValue(null);
        int cycle=searched?600:120;
        counter.SetValue(null,n+(cycle+(searched?retry:cycle)-1-n%cycle)%cycle);
    }
    internal static void Attach(){
        var scout=Plugin.TypeOf("ScoutPage");
        var bar=Plugin.TypeOf("ScoutBar");
        barWin=AccessTools.Field(bar,"_win");
        pageFrame=AccessTools.Field(scout,"_frame");
        barFrame=AccessTools.Field(bar,"_frame");
        win=AccessTools.Field(scout,"_win");
        players=AccessTools.Field(scout,"_players");
        var table=players.FieldType;
        root=AccessTools.Field(table,"_root");
        rows=AccessTools.Field(table,"_rows");
        size=AccessTools.Field(table,"_perPage");
        build=AccessTools.Method(table,"Build");
        row=AccessTools.Method(table,"NewRow");
        Plugin.Hooks.Patch(AccessTools.Method(table,"Refresh"),prefix:new HarmonyMethod(typeof(Preparation),nameof(Refresh)));
        attached=true;
    }
    static bool More(){
        // Let IAMGRI discover its windows on its own schedule. Forcing a
        // scan during load also moves ScoutBar's first paint into the frame
        // that creates the game's native scouting window.
        var w=(ScoutingWindow)win.GetValue(null);
        if(!w||!(ScoutingWindow)barWin.GetValue(null)){
            var active=MainWindows.Instance._currentWindow;
            if(active&&active.TryCast<ScoutingWindow>()){
                if(opened<0)opened=Time.frameCount;
                int age=Time.frameCount-opened;
                if(age==1&&!w)Schedule(pageFrame,377);
                if(age==3&&!(ScoutingWindow)barWin.GetValue(null))Schedule(barFrame,389);
                if(age<=3)return true;
            }else opened=-1;
        }
        var t=players.GetValue(null);
        if(step==1&&w&&t!=null&&!w.gameObject.activeInHierarchy){
            if(!(GameObject)root.GetValue(t)){
                build.Invoke(t,null);
                var view=(GameObject)root.GetValue(t);
                if(!view)return false;
                view.SetActive(false);
                return true;
            }
            var pool=(IList)rows.GetValue(t);
            int limit=Math.Min((int)size.GetValue(t),32);
            if(pool.Count<limit){
                long begin=Stopwatch.GetTimestamp();
                for(int n=0;n<4&&pool.Count<limit;n++){
                    pool.Add(row.Invoke(t,new object[]{pool.Count}));
                    if((Stopwatch.GetTimestamp()-begin)*1000d/Stopwatch.Frequency>9)break;
                }
                return true;
            }
        }
        if(w&&t!=null&&(ScoutingWindow)barWin.GetValue(null))step=2;
        if(w&&w.gameObject.activeInHierarchy)return Time.frameCount-since<720;
        if(Bone.Faceit.Plugin.Prime())return true;
        return step==1&&Time.frameCount-since<720;
    }
    internal static void Tick(){
        if(!attached)return;
        try{
            var main=MainWindows.Instance;
            if(!main||!main.gameObject.activeInHierarchy){owner=null;return;}
            if(owner!=main.gameObject||slot!=SlotController.CurrentSlot){
                owner=main.gameObject;slot=SlotController.CurrentSlot;since=Time.frameCount;opened=-1;skip=false;step=1;initialFrame=-1;
            }
            if(skip||Time.frameCount-since<1||GlobalValues.IsDefaultDB||string.IsNullOrEmpty(slot)||CalendarController.IsDayBeingComputed)return;
            var start=Stopwatch.GetTimestamp();
            skip=!More();
            double ms=(Stopwatch.GetTimestamp()-start)*1000d/Stopwatch.Frequency;
            if(ms>14||skip)Plugin.Info($"Prepare {step} +{Time.frameCount-since} {ms:F1}ms done={skip}");
        }catch(Exception e){skip=true;Plugin.Warn("Preparation stopped: "+e);}
    }
}
using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.UI;

namespace Bone22;
internal static class Ladder {
    static FieldInfo panel,selected,host,page,live,shownDay,shownSlot,ladderSlot;
    static object lastView;
    static Action pump;
    static FieldInfo poll,cursor;
    static int wake;
    static bool paused;
    static GameObject last;
    static Transform owner;
    static int opened=-100;
    static string slot;
    static long day;
    static Action clearImages;
    static readonly Queue<(ImageLoader loader,string id,bool ignore,string slot)> queue=new();
    static readonly Dictionary<string,List<Image>> visible=new();
    internal static void Attach(){
        var type=Plugin.TypeOf("IamgriBetter.History.FaceitScouting");
        panel=AccessTools.Field(type,"panel");
        selected=AccessTools.Field(type,"selected");
        host=AccessTools.Field(type,"host");
        page=AccessTools.Field(type,"page");
        live=AccessTools.Field(type,"liveLadder");
        shownDay=AccessTools.Field(type,"displayedLadderDay");
        shownSlot=AccessTools.Field(type,"displayedLadderSlot");
        ladderSlot=AccessTools.Field(type,"ladderSlot");
        clearImages=AccessTools.Method(type,"ResetImages").CreateDelegate<Action>();
        poll=AccessTools.Field(type,"ladderPoll");
        cursor=AccessTools.Field(type,"captureIndex");
        var tick=AccessTools.Method(type,"TickLadder");
        pump=tick.CreateDelegate<Action>();
        Plugin.Hooks.Patch(tick,postfix:Patch(nameof(ContinueCapture)));
        HarmonyMethod Patch(string n)=>new(typeof(Ladder),n);
        Plugin.Hooks.Patch(AccessTools.Method(type,"Open"),prefix:Patch(nameof(Once)),postfix:Patch(nameof(Opened)));
        Plugin.Hooks.Patch(AccessTools.Method(type,"Close"),postfix:Patch(nameof(Clear)));
        Plugin.Hooks.Patch(AccessTools.Method(type,"UpdateRows"),prefix:Patch(nameof(BeginRows)));
        Plugin.Hooks.Patch(AccessTools.Method(type,"ImageSlot"),transpiler:Patch(nameof(Defer)),postfix:Patch(nameof(Bind)));
    }
    static bool Once(out bool __state){
        __state=true;
        if(Time.frameCount-opened>4||last==null||!last.activeInHierarchy||last!=(GameObject)panel.GetValue(null)||
            owner!=(Transform)host.GetValue(null)||selected.GetValue(null)!=null||!Equals(page.GetValue(null),0))return true;
        if(slot!=SlotController.CurrentSlot||day!=GlobalValues.CurrentDate.Ticks||!ReferenceEquals(live.GetValue(null),lastView))return true;
        __state=false;
        return false;
    }
    static void Opened(bool __state){
        if(!__state)return;
        last=(GameObject)panel.GetValue(null);
        if(last==null)return;
        owner=(Transform)host.GetValue(null);
        opened=Time.frameCount;slot=SlotController.CurrentSlot;day=GlobalValues.CurrentDate.Ticks;
        // The initial Open may have consumed an already published view.
        // TickLadder must still publish a genuinely NEW snapshot.
        lastView=live.GetValue(null);
        if(lastView!=null&&Equals(ladderSlot.GetValue(null),slot)&&
            AccessTools.Property(lastView.GetType(),"Day")?.GetValue(lastView) is long d&&d==day/TimeSpan.TicksPerDay&&
            AccessTools.Property(lastView.GetType(),"Players")?.GetValue(lastView) is Array roster&&roster.Length!=0){
            shownSlot.SetValue(null,slot);shownDay.SetValue(null,d);
        }
    }
    static void Clear(){last=null;owner=null;lastView=null;BeginRows();}
    static void BeginRows(){visible.Clear();queue.Clear();}
    static IEnumerable<CodeInstruction> Defer(IEnumerable<CodeInstruction> instructions){
        var init=AccessTools.Method(typeof(ImageLoader),"Init",new[]{typeof(string),typeof(ImageLoaderType),typeof(bool)});
        foreach(var i in instructions){
            if(i.Calls(init)){
                i.opcode=OpCodes.Call;
                i.operand=AccessTools.Method(typeof(Ladder),nameof(Load));
            }
            yield return i;
        }
    }
    static void Load(ImageLoader loader,string id,ImageLoaderType kind,bool ignore){
        if(kind!=ImageLoaderType.PLAYER||queue.Count>=48){loader.Init(id,kind,ignore);return;}
        queue.Enqueue((loader,id,ignore,SlotController.CurrentSlot));
    }
    static void Bind(Image __result,ImageLoaderType __2,string __3){
        if(__2!=ImageLoaderType.PLAYER||string.IsNullOrEmpty(__3)||__result==null)return;
        if(!visible.TryGetValue(__3,out var slots))visible[__3]=slots=new();
        slots.Add(__result);
        if(Kits.Current(__3) is Sprite sprite){__result.sprite=sprite;__result.enabled=true;}
    }
    internal static void Changed(string id,Sprite sprite){
        clearImages?.Invoke();
        if(sprite==null||!visible.TryGetValue(id,out var slots))return;
        foreach(var img in slots)if(img!=null&&img.gameObject.activeInHierarchy){img.sprite=sprite;img.enabled=true;}
    }
    // The closed panel normally polls only every ~30 frames despite the capture
    // loop explicitly requesting its next batch immediately (ladderPoll = 0).
    // Only continue an existing capture. The original slot/day guards still run.
    static void ContinueCapture(){
        if(!paused&&poll.GetValue(null) is float next&&next==0f&&(int)cursor.GetValue(null)>0&&
           !GlobalValues.IsDefaultDB&&last==null&&!CalendarController.IsDayBeingComputed)wake=Time.frameCount+1;
    }
    internal static void Tick(){
        if(wake>0&&Time.frameCount>=wake){
            wake=0;
            if(last==null&&!CalendarController.IsDayBeingComputed){
                try{pump();}
                catch(Exception e){paused=true;Plugin.Warn("Background ladder capture stopped: "+e.Message);}
            }
        }
        if(queue.Count==0||CalendarController.IsDayBeingComputed)return;
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        for(int i=0;i<3&&queue.TryDequeue(out var job);i++){
            var loader=job.loader;
            if(loader==null||loader._logo==null||loader._logo.sprite!=null||!loader.gameObject.activeInHierarchy||job.slot!=SlotController.CurrentSlot)continue;
            try{
                loader.Init(job.id,ImageLoaderType.PLAYER,job.ignore);
                if(loader._logo!=null&&loader._logo.sprite!=null)loader._logo.enabled=true;
            }catch(Exception e){Plugin.Warn("FACEIT portrait "+job.id+": "+e.Message);}
            if(System.Diagnostics.Stopwatch.GetTimestamp()-start>System.Diagnostics.Stopwatch.Frequency/300)break;
        }
    }
}
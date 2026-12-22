using HarmonyLib;
using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
namespace Bone22;

// Only the list's optional badge waits. Profiles, mail, grading and sorting
// retain their normal synchronous semantics. Never publish partial results.
internal static class ScoutWork {
    static Func<DataPlayer,string> grade;
    static Func<DateTime> today;
    static Func<DataPlayer,bool> own;
    static Func<string,DateTime,int?> age;
    static Func<int,List<DataTournament>> events;
    static Func<DataTournament,string> eventId;
    static MethodInfo read,place,load;
    static FieldInfo table,key,yearDay,yearTop,kept,cache;
    static DateTime date,skip;
    static string slot;
    static bool requested;
    static List<DataTournament> todo;
    static int index,year;
    static Slice work;
    sealed class Slice {
        public string Id;
        public List<string> Matches;
        public int Offset;
        public object Value;
        public bool More;
    }
    [ThreadStatic] static Slice current;
    static HarmonyMethod Patch(string name)=>new(typeof(ScoutWork),name);
    internal static void Attach(){
        var perf=Plugin.TypeOf("ScoutPerf");
        var top=Plugin.TypeOf("TopTwenty");
        var home=Plugin.TypeOf("HomeData");
        var know=Plugin.TypeOf("ScoutKnow");
        grade=AccessTools.Method(Plugin.TypeOf("ScoutGrade"),"Cached").CreateDelegate<Func<DataPlayer,string>>();
        today=AccessTools.Method(home,"Today").CreateDelegate<Func<DateTime>>();
        own=AccessTools.Method(know,"Own").CreateDelegate<Func<DataPlayer,bool>>();
        age=AccessTools.Method(know,"ReportAge").CreateDelegate<Func<string,DateTime,int?>>();
        yearDay=AccessTools.Field(perf,"_yearDay");
        yearTop=AccessTools.Field(perf,"_yearTop");
        place=AccessTools.Method(perf,"YearPlace");
        table=AccessTools.Field(Plugin.TypeOf("ScoutPage"),"_players");
        key=AccessTools.Field(table.FieldType,"_key");
        events=AccessTools.Method(top,"ByEnd").CreateDelegate<Func<int,List<DataTournament>>>();
        eventId=AccessTools.Method(home,"Id",new[]{typeof(DataTournament)}).CreateDelegate<Func<DataTournament,string>>();
        read=AccessTools.Method(top,"ReadLive");
        load=AccessTools.Method(top,"LoadKept");
        kept=AccessTools.Field(top,"_keptLoaded");
        cache=AccessTools.Field(top,"_events");
        Plugin.Hooks.Patch(read,transpiler:Patch(nameof(Split)));
        Plugin.Hooks.Patch(AccessTools.Method(top,"Tick"),prefix:Patch(nameof(AllowPreload)));
        Plugin.Hooks.Patch(AccessTools.Method(table.FieldType,"Fill"),transpiler:Patch(nameof(Badges)));
        Plugin.Info("Incremental scout reports enabled");
    }
    static bool AllowPreload()=>!requested;
    static IEnumerable<CodeInstruction> Badges(IEnumerable<CodeInstruction> instructions){
        foreach(var i in instructions){
            if(i.Calls(grade.Method))i.operand=AccessTools.Method(typeof(ScoutWork),nameof(Badge));
            yield return i;
        }
    }
    static string Badge(DataPlayer p){
        if(p==null)return null;
        try{
            var d=today().Date;
            if(d!=skip&&!Warm(d)){
                if(own(p)||!age(p.Id,d).HasValue)return null;
                if(!requested){date=d;slot=SlotController.CurrentSlot;requested=true;}
                return null;
            }
        }catch(Exception e){Plugin.Warn("Report fallback: "+e.Message);}
        return grade(p);
    }
    static bool Warm(DateTime d)=>yearTop.GetValue(null)!=null&&Equals(yearDay.GetValue(null),d);
    static void Finish(){
        work=null;todo=null;requested=false;
        var t=table.GetValue(null);
        if(t!=null)key.SetValue(t,null);
    }
    internal static void Tick(){
        if(!requested)return;
        try{
            if(slot!=SlotController.CurrentSlot||CalendarController.IsDayBeingComputed||date!=today().Date||Warm(date)){Finish();return;}
            if(todo==null){
                if(!(bool)kept.GetValue(null))load.Invoke(null,new object[]{date});
                year=date.Month>=4?date.Year:date.Year-1;
                todo=events(year);index=0;
                return;
            }
            var completed=(IDictionary)cache.GetValue(null);
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            while(index<todo.Count){
                var t=todo[index];
                string id=eventId(t);
                if(id==null||completed.Contains(id)||(int)t.State!=4||(int)t.Tier>2){
                    index++;work=null;
                }else{
                    if(work==null||work.Id!=id)work=new Slice{Id=id};
                    current=work;
                    try{read.Invoke(null,new object[]{t,year,id});}
                    finally{current=null;}
                    if(work.More)return;
                    index++;work=null;
                }
                if(System.Diagnostics.Stopwatch.GetTimestamp()-start>System.Diagnostics.Stopwatch.Frequency/400)return;
            }
            place.Invoke(null,new object[]{null});
            Finish();
        }catch(Exception e){
            skip=date;Finish();Plugin.Warn("Synchronous reports restored: "+e);
        }
    }
    // Preserve iteration order and the actual 4.1.1 formulas. The detached
    // accumulator belongs only to a warm-up call, never a normal ranking read.
    static T Resume<T>(T value) where T:class {
        if(current==null)return value;
        current.Value??=value;
        return (T)current.Value;
    }
    static List<string> Batch(List<string> source){
        var s=current;
        if(s==null)return source;
        s.Matches??=source??new();
        int n=Math.Min(3,s.Matches.Count-s.Offset);
        var batch=s.Matches.GetRange(s.Offset,n);
        s.Offset+=n;s.More=s.Offset<s.Matches.Count;
        return batch;
    }
    static void Commit<T>(Dictionary<string,T> events,string id,T result){
        if(current==null||current.Id!=id||!current.More)events[id]=result;
    }
    static IEnumerable<CodeInstruction> Split(IEnumerable<CodeInstruction> instructions){
        var ev=read.ReturnType;
        var dict=typeof(Dictionary<,>).MakeGenericType(typeof(string),ev);
        int create=0,batch=0,commit=0;
        foreach(var i in instructions){
            if(i.Calls(AccessTools.PropertySetter(dict,"Item"))){
                commit++;
                i.opcode=OpCodes.Call;
                i.operand=AccessTools.Method(typeof(ScoutWork),nameof(Commit)).MakeGenericMethod(ev);
            }
            yield return i;
            if(i.opcode==OpCodes.Newobj&&i.operand is ConstructorInfo ctor&&ctor.DeclaringType==ev){
                create++;
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ScoutWork),nameof(Resume)).MakeGenericMethod(ev));
            }
            if(i.operand is MethodInfo m&&m.DeclaringType?.Name=="RawRead"&&m.Name=="StringHashSet"&&m.ReturnType==typeof(List<string>)){
                batch++;
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ScoutWork),nameof(Batch)));
            }
        }
        if(create!=1||batch!=1||commit!=2)throw new NotSupportedException($"Ranking format {create}/{batch}/{commit}");
    }
}
using HarmonyLib;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
namespace Bone22Checks;
public sealed partial class Check {
    static bool Measuring=>Environment.GetEnvironmentVariable("BONE22_MEASURE")=="yes";
    static readonly Dictionary<string,(long ticks,int count)> times=new();
    static bool timing;
    static long lap;
    static void Checkpoint(string label){
        if(!timing)return;
        long t=Stopwatch.GetTimestamp();
        if(label.Length>0){
            var old=times.GetValueOrDefault(label);
            times[label]=(old.ticks+t-lap,old.count+1);
        }
        lap=t;
    }
    static IEnumerable<CodeInstruction> Details(IEnumerable<CodeInstruction> instructions,MethodBase original){
        var measure=AccessTools.Method(typeof(Check),nameof(Checkpoint));
        yield return new CodeInstruction(OpCodes.Ldstr,"");
        yield return new CodeInstruction(OpCodes.Call,measure);
        int i=0;
        foreach(var line in instructions){
            yield return line;
            if((line.opcode==OpCodes.Call||line.opcode==OpCodes.Callvirt) && line.operand is MethodInfo m){
                yield return new CodeInstruction(OpCodes.Ldstr,"@"+original.Name+"."+i+" "+m.DeclaringType.Name+"."+m.Name);
                yield return new CodeInstruction(OpCodes.Call,measure);
            }
            i++;
        }
    }
    static void StartWatch(out long __state)=>__state=timing?Stopwatch.GetTimestamp():0;
    static void EndWatch(MethodBase __originalMethod,long __state){
        if(__state==0)return;
        long cost=Stopwatch.GetTimestamp()-__state;
        string name=__originalMethod.DeclaringType.Name+"."+__originalMethod.Name;
        var current=times.GetValueOrDefault(name);
        times[name]=(current.ticks+cost,current.count+1);
    }
    static void MeasureHooks(){
        var h=new Harmony("bone22.lab.timings");
        void Track(string type,string names){
            var t=Find(type);
            if(t==null)return;
            foreach(var m in AccessTools.GetDeclaredMethods(t).Where(m=>names.Split(' ').Contains(m.Name)&&!m.ContainsGenericParameters))
                h.Patch(m,prefix:new HarmonyMethod(typeof(Check),nameof(StartWatch)),postfix:new HarmonyMethod(typeof(Check),nameof(EndWatch)));
        }
        Track("ScoutPage+Table","Tick Fill Refresh Build NewRow Index Scroll");
        h.Patch(AccessTools.Method(Find("ScoutPage+Table"),"Fill"),transpiler:new HarmonyMethod(typeof(Check),nameof(Details)));
        foreach(var m in new[]{"CachedVerdict","Judge"})
            h.Patch(AccessTools.Method(Find("ScoutGrade"),m),transpiler:new HarmonyMethod(typeof(Check),nameof(Details)));
        h.Patch(AccessTools.Method(Find("MailScoutJob"),"GradeLines"),transpiler:new HarmonyMethod(typeof(Check),nameof(Details)));
        Track("ScoutBar","Tick Build");
        Track("ScoutGrade","Cached CachedVerdict Judge NotInterested MyFive World");
        Track("MailScoutJob","GradeLines");
        Track("ScoutKnow","Own Verdict ReportAge");
        Track("ClubReputation","Build Ensure Refresh");
        Track("ScoutPerf","Of Build Ensure Get");
        Track("ScoutKnow","View Known");
        Track("RolePrefs","ShownOf");
        Track("Look","SetAvatar SetBadge SetStarRange ExactSizes NameLink Underline");
        Track("UiKit","TeamName");
        Track("Watchlist","Has");
        Track("PlayerMain","SetText");
        Track("Theme","TeamColour");
        Track("RawRead","TmpColorHex");
        Track("ScoutPage","NoteHidden T On");
        Track("ScoutColumns","Value");
        Track("ScoutPage+Table","ShowStars");
        Track("ScoutFilters","Tick");
        Track("TopTwenty","ReadLive Rank");
        Track("EventAwards","Of");
        Track("ScoutPerf","YearPlace");
        Track("IamgriBetter.History.SkinLayout","AfterRows AfterFill");
        Track("PhotoSwap","Want Get Resolve");
        Track("LogoKit","Set");
        Track("IamgriBetter.History.PlayerPortrait","ResolveSelected PackPortrait GetRender");
        Track("IamgriBetter.History.FaceitScouting","Open Close Render TickLadder TickFrame ImageSlot UpdateRows CaptureLadderPlayers BuildLadderPortrait BuildLadderFlag Filtered PrepareLadderArt TickImages");
    }
    static readonly string[] route={"scouting","transfers","scouting","bonefaceit","transfers","bonefaceit","organization"};
    static int stop=-1;
    static double startTime,prevTime,worst,switchMs;
    static float steady;
    static void RankingDigest(bool direct){
        var perf=Find("ScoutPerf");
        if(direct)Call(perf,"YearPlace",new object[]{null});
        var first=(Dictionary<string,int>)Field(perf,"_yearTop");
        var low=(Dictionary<string,int>)Field(perf,"_yearLow");
        if(first==null||low==null||first.Count==0||low.Count==0)throw new Exception("No completed scouting ranking");
        string Entries(Dictionary<string,int> data)=>string.Join("\n",data.OrderBy(kv=>kv.Key,StringComparer.Ordinal).Select(kv=>kv.Key+"="+kv.Value));
        byte[] raw=System.Text.Encoding.UTF8.GetBytes(Entries(first)+"\n---\n"+Entries(low));
        Note("Ranking "+first.Count+"/"+low.Count+" "+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw)));
    }
    static void Benchmark(){
        double now=Clock.Elapsed.TotalSeconds;
        if(stop<0 && (now<after||last-entered<5))return;
        if(stop>=0){
            worst=Math.Max(worst,now-prevTime);
            prevTime=now;
            if(now-startTime<3.6 || last-entered<25)return;
            if(steady==0){
                steady=1;timing=false;
                Window(route[stop]);
                Note($"TIMING {stop} {route[stop]} switch={switchMs:F1} worst={worst*1000:F1} frames={last-entered}");
                foreach(var e in times.OrderByDescending(e=>e.Value.ticks)){
                    double ms=1000d*e.Value.ticks/Stopwatch.Frequency;
                    if(ms>0.5)Note($"{e.Key} {ms:F1} ({e.Value.count})");
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(Output,stop+"-"+route[stop]+".png"));
                Next(.45);return;
            }
            if(now<after||last-entered<4)return;
        }
        if(++stop>=route.Length){if(Fix)RankingDigest(false);Note("DONE");stage=-1;Application.Quit();return;}
        steady=0;worst=0;times.Clear();timing=true;entered=last;
        startTime=prevTime=Clock.Elapsed.TotalSeconds;
        MainWindows.Instance.SwitchWindows(route[stop]);
        switchMs=(Clock.Elapsed.TotalSeconds-startTime)*1000;
    }
}
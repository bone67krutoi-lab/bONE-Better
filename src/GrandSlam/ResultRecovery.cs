using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace IamgriGrandSlam;

// Replays persisted, actually finished career events through the same eligibility
// and deduplication path as live Finish. It does not invent historical outcomes.
internal static class ResultRecovery
{
    private static string scope;
    private static float next;
    private static readonly Queue<DataTournament> pending=new();
    internal static DataMatch ReadMatch(string id)
    {
        try { return string.IsNullOrEmpty(id)?null:ChunkedStorage<MatchStorage,DataMatch>.Get(id); }
        catch { return null; } // A discarded map/match chunk cannot discard an event win.
    }
    private static DateTime scannedThrough,target,from;
    private static int year;
    private static List<DataTournament> calendar;
    private static readonly List<DataTournament> candidates=new();
    private static int cursor;
    private static EmSkinUi ui;
    private static object activeState;
    internal static void Reset(){
        scope=null;activeState=null;scannedThrough=target=default;pending.Clear();
        calendar=null;candidates.Clear();cursor=0;
    }
    internal static void Tick()
    {
        if(Time.unscaledTime<next)return;
        next=Time.unscaledTime+0.5f;
        if(!Plugin.Ensure())return;
        var core=EmSkinUi.ActiveCore();if(core==null)return;
        var today=new DateTime(GlobalValues.CurrentDate.Ticks).Date;
        var start=new DateTime(GlobalValues.StartGameDate.Ticks).Date;
        string key=Plugin.CareerKey+"|"+core.GetHashCode();
        if(key!=scope || !ReferenceEquals(activeState,Plugin.State) || today<target || today<scannedThrough){
            Reset();scope=key;activeState=Plugin.State;
        }
        if(pending.Count==0 && year>target.Year && target!=default)scannedThrough=target;
        // Finish handles live results immediately. This sweep recovers missed callbacks
        // after load, then reconciles the intervening week and the monthly archive.
        bool monthly=scannedThrough.Month!=today.Month || scannedThrough.Year!=today.Year;
        if(pending.Count==0 && (monthly || (today-scannedThrough).Days>=7) && (target==default || year>target.Year)){
            bool reconcile=scannedThrough==default || scannedThrough.Year!=today.Year || scannedThrough.Month!=today.Month;
            from=reconcile?start:scannedThrough;
            target=today;year=from.Year;
        }
        if(pending.Count==0 && year<=target.Year && target!=default){
            try {
                if(ui?.Core!=core)ui=new EmSkinUi(core);
                calendar??=ui.Call("HomeData","OfYear",year) as List<DataTournament>;
                if(calendar==null)return;
                int stop=Math.Min(cursor+32,calendar.Count);
                long until=target.AddDays(1).Ticks;
                for(;cursor<stop;cursor++){
                    var t=calendar[cursor];
                    if(t==null)continue;
                    var end=t.DateEnd.Ticks;
                    if(end<from.Ticks || end>=until || t.State!=TournamentState.Finished ||
                        !TournamentEligibility.EligibleTier((int)t.Tier) || t.FinalList==null || t.FinalList.Count<2)continue;
                    var ev=Plugin.CalendarEvent(t);
                    if(Plugin.EligibleTournament(t,ev))candidates.Add(t);
                }
                if(cursor<calendar.Count)return;
                foreach(var t in candidates.OrderBy(t=>t.DateEnd.Ticks).ThenBy(t=>t.Id,StringComparer.Ordinal))pending.Enqueue(t);
                calendar=null;candidates.Clear();cursor=0;
                year++;
            }catch(Exception e){next=Time.unscaledTime+5;Plugin.Instance.Log.LogWarning("[GrandSlam] Recovery: "+e.Message);return;}
        }
        for(int n=0;n<2 && pending.Count>0;n++)Plugin.Finished(pending.Dequeue());
    }
}

using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace IamgriBetter.History;

internal static class KollMatchLines
{
    private static IntPtr simulation;
    private static readonly Dictionary<(TeamSide Side,string Nick),int> kills = new();
    private static int attackers, defenders, minLead, maxLead, roundStreak;
    private static int priorMap = -1;
    private static bool bombCalled, defuseCalled, saveCalled, pistol, matchEnded, mapPointCalled;
    private static TeamSide? clutchSide, streakSide;
    private static BuyType attackBuy, defendBuy;
    private static (TeamSide Side,string Killer,float Time)? lastKill;
    private static float lastCall;

    internal static void Attach(Harmony harmony)
    {
        HarmonyMethod Hook(string method)=>new(typeof(KollMatchLines),method);
        harmony.Patch(AccessTools.Method(typeof(SimManager),nameof(SimManager.StartNextRound)),postfix:Hook(nameof(StartRound)));
        harmony.Patch(AccessTools.Method(typeof(SimManager),nameof(SimManager.DoRoundFinished)),prefix:Hook(nameof(FinishRound)));
        harmony.Patch(AccessTools.Method(typeof(SimManager),nameof(SimManager.ProceedSaveWeapons)),postfix:Hook(nameof(SaveWeapons)));
        harmony.Patch(AccessTools.Method(typeof(SimPlayer),nameof(SimPlayer.DefusingBomb)),postfix:Hook(nameof(StartDefuse)));
        harmony.Patch(AccessTools.Method(typeof(SimUi),nameof(SimUi.OnTimerUpdateIngame)),postfix:Hook(nameof(WatchBomb)));
        harmony.Patch(AccessTools.Method(typeof(SimUi),nameof(SimUi.SpawnKillLine)),postfix:Hook(nameof(Kill)));
        harmony.Patch(AccessTools.Method(typeof(SimUi),nameof(SimUi.UpdateScore)),postfix:Hook(nameof(Score)));
        harmony.Patch(AccessTools.Method(typeof(SimUi),nameof(SimUi.UpdateMapsScore)),postfix:Hook(nameof(Maps)));
    }

    private static bool Live(SimManager manager) => manager != null && !manager.ReplayPresentation &&
        !manager.IsSkippingToRoundEnd && KollCaster.IsSelected(manager.casterPlayer);

    private static bool Live(SimUi ui) => ui != null && !ui.IsReplayViewer && !ui.ReplayScreenActive && Live(ui.manager);

    private static void Say(InGameCasterPlayer player,string line)
    {
        if (line == null || Time.unscaledTime-lastCall < 1.8f || player.casterSource?.isPlaying == true) return;
        lastCall = Time.unscaledTime;
        player.PlayLine("koll_"+line,0);
    }

    private static void StartRound(SimManager __instance,RoundData __0,bool __1,bool __2,bool __3)
    {
        if (!Live(__instance)) return;
        if (simulation != __instance.Pointer)
        {
            simulation = __instance.Pointer;
            priorMap = -1;
            matchEnded = false;
            lastCall = float.NegativeInfinity;
        }
        if (__2)
        {
            minLead = maxLead = roundStreak = 0;
            streakSide = null;
            mapPointCalled = false;
        }
        kills.Clear();
        attackers = defenders = 5;
        lastKill = null;
        clutchSide = null;
        bombCalled = defuseCalled = saveCalled = false;
        pistol = __1;
        attackBuy = __0?.attackBuyType ?? BuyType.FullBuy;
        defendBuy = __0?.defenceBuyType ?? BuyType.FullBuy;
        if (!__3)
            Say(__instance.casterPlayer,__2 ? "map_start" :
                __1 || attackBuy is BuyType.Eco or BuyType.Force || defendBuy is BuyType.Eco or BuyType.Force ? null : "round_start");
    }

    private static void StartDefuse(SimPlayer __instance)
    {
        var manager = __instance.manager;
        if (!Live(manager) || manager.Pointer!=simulation || manager.IsRoundFinished || defuseCalled || !manager.IsBombPlanted()) return;
        defuseCalled = true;
        Say(manager.casterPlayer,"defuse_started");
    }

    private static void WatchBomb(SimUi __instance)
    {
        if (bombCalled || !Live(__instance) || __instance.manager.Pointer!=simulation || __instance.manager.IsRoundFinished ||
            !__instance.manager.IsBombPlanted()) return;
        bombCalled = true;
        Say(__instance.casterPlayer,"bomb_planted");
    }

    private static void SaveWeapons(SimManager __instance)
    {
        if (!Live(__instance) || __instance.Pointer!=simulation || saveCalled || __instance.IsRoundFinished) return;
        saveCalled = true;
        Say(__instance.casterPlayer,"save_call");
    }

    private static void Kill(SimUi __instance,TeamSide __0,string __1,TeamSide __2,string __3,string __4)
    {
        if (!Live(__instance) || __instance.manager.Pointer!=simulation || __0==__2 || __1==null) return;
        var key = (__0,__1);
        int multi = kills.GetValueOrDefault(key)+1;
        kills[key] = multi;
        if (__2==TeamSide.Attack) attackers = Math.Max(0,attackers-1);
        else defenders = Math.Max(0,defenders-1);
        string line = null;
        if (attackers==1 && defenders>=1 || defenders==1 && attackers>=1)
        {
            var side = attackers==1 ? TeamSide.Attack : TeamSide.Defend;
            int opponents = side==TeamSide.Attack ? defenders : attackers;
            if (clutchSide==null && opponents<=3)
            {
                clutchSide = side;
                line = opponents switch { 1=>"one_vs_one",2=>"one_vs_two",_=>"one_vs_three" };
            }
        }
        float now = Time.time;
        bool trade = lastKill is { } prior && prior.Side==__2 && prior.Killer==__3 && now-prior.Time<=3f;
        bool opening = lastKill==null;
        lastKill = (__0,__1,now);
        line = multi switch
        {
            5 => "ace",
            4 => "four_kill",
            3 => pistol ? line : "triple_kill",
            _ when __4?.Contains("grenade",StringComparison.OrdinalIgnoreCase)==true ||
                __4?.Contains("molotov",StringComparison.OrdinalIgnoreCase)==true => "grenade_kill",
            _ when trade => "instant_trade",
            2 => "double_kill",
            _ when opening => "opening_pick",
            _ => line
        };
        Say(__instance.casterPlayer,line);
    }

    private static void FinishRound(SimManager __instance,RoundData.RoundResult __0)
    {
        if (!Live(__instance) || __instance.Pointer!=simulation || __0==RoundData.RoundResult.NotPlayed) return;
        bool winAttack = __0 is RoundData.RoundResult.BombExploded or RoundData.RoundResult.AttackKilledAll
            or RoundData.RoundResult.AttackKilledAllBombPlanted or RoundData.RoundResult.AttackKilledAllBombExploaded;
        var winner = winAttack ? TeamSide.Attack : TeamSide.Defend;
        roundStreak = winner==streakSide ? roundStreak+1 : 1;
        streakSide = winner;
        string line = __0 switch
        {
            RoundData.RoundResult.BombExploded or RoundData.RoundResult.AttackKilledAllBombExploaded => "bomb_exploded",
            RoundData.RoundResult.BombDefused => "defuse_complete",
            RoundData.RoundResult.TimeUp => "time_expired",
            _ when winner==clutchSide => "clutch_won",
            _ when (winAttack ? attackBuy : defendBuy)==BuyType.Eco => "eco_win",
            _ when roundStreak==5 => "streak",
            _ when pistol || roundStreak == 1 => winAttack ? "t_round" : "ct_round",
            _ => null
        };
        Say(__instance.casterPlayer,line);
    }

    private static void Score(SimUi __instance,Il2CppStructArray<int> __0)
    {
        if (!Live(__instance) || __instance.manager.Pointer!=simulation || __0==null || __0.Count<2) return;
        int a=__0[0], b=__0[1], lead=a-b;
        if (lead==0 && (minLead<=-5 || maxLead>=5))
        {
            minLead = maxLead = 0;
            Say(__instance.casterPlayer,"comeback_tie");
        }
        else if (!mapPointCalled && Math.Max(a,b)==12 && Math.Min(a,b)<12)
        {
            mapPointCalled = true;
            Say(__instance.casterPlayer,"map_point");
        }
        minLead = Math.Min(minLead,lead);
        maxLead = Math.Max(maxLead,lead);
    }

    private static void Maps(SimUi __instance,int __3,bool __5)
    {
        if (!Live(__instance) || matchEnded || __instance.manager.Pointer!=simulation) return;
        if (__5)
        {
            matchEnded = true;
            Say(__instance.casterPlayer,"series_end");
        }
        else if (priorMap>=0 && __3>priorMap)
            Say(__instance.casterPlayer,"series_next");
        priorMap = __3;
    }
}

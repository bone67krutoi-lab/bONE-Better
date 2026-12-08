using System;
using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;

namespace IamgriClassicOdds;
public sealed class ClassicOddsPlugin : IamgriBetter.Module
{
    public static ClassicOddsPlugin Instance;
    internal static ConfigEntry<bool> Percentages;
    private readonly Harmony harmony=new("local.iamgri.better.odds");
    private Assembly attached;
    private static Type preMatch;
    private static string pendingSlot,pendingMatch;
    private static float pendingChance;
    public override void Load()
    {
        Instance=this;
        Percentages=IamgriBetter.BetterPlugin.Instance.Config.Bind("Display","ShowWinPercentages",true,"Show match win percentages. Disable for decimal bookmaker odds.");
    }
    public static void OnHostTick()=>Instance?.Poll();
    private void Poll()
    {
        var core=IamgriBetter.BetterPlugin.ActiveCore();
        if(core==null || core==attached)return;
        try
        {
            harmony.UnpatchSelf();
            preMatch=core.GetType("PreMatch",true);
            harmony.Patch(AccessTools.Method(preMatch,"ReadGame"),postfix:new HarmonyMethod(typeof(ClassicOddsPlugin),nameof(Prepare)));
            harmony.Patch(AccessTools.Method(preMatch,"FillTop"),prefix:new HarmonyMethod(typeof(ClassicOddsPlugin),nameof(Prepare)),postfix:new HarmonyMethod(typeof(ClassicOddsPlugin),nameof(Render)));
            harmony.Patch(AccessTools.Method(typeof(PopupStartDebugMatch),"FastResult"),prefix:new HarmonyMethod(typeof(ClassicOddsPlugin),nameof(Quick)));
            foreach(var method in typeof(MatchesEngine).GetMethods())
                if(method.Name=="EndMatch")harmony.Patch(method,postfix:new HarmonyMethod(typeof(ClassicOddsPlugin),nameof(Ended)));
            attached=core;
        }
        catch(Exception e){harmony.UnpatchSelf();Log.LogError("[Better/Odds] "+e.Message);}
    }
    private static object Field(string n)=>AccessTools.Field(preMatch,n)?.GetValue(null);
    private static void Set(string n,object v)=>AccessTools.Field(preMatch,n)?.SetValue(null,v);
    private static float Chance(PopupStartDebugMatch pop)
    {
        if(pop==null || pop._currentMatch==null || pop._oddsPlanMapCount<=0)return -1;
        var p=pop._team1SeriesChance;
        return float.IsFinite(p) && p>=0 && p<=1?p:-1;
    }
    private static string Value(float p,int side)=>OddsMath.Display(p,side,Percentages.Value);
    private static void Prepare()
    {
        float p=Chance(Field("_pop") as PopupStartDebugMatch);
        Set("_bookies",!Percentages.Value);Set("_chance1",p);
        if(Field("_side") is IList sides)
            for(int i=0;i<Math.Min(2,sides.Count);i++)
                if(sides[i]!=null)AccessTools.Field(sides[i].GetType(),"Odds")?.SetValue(sides[i],Value(p,i));
    }
    private static void Render()
    {
        float p=Chance(Field("_pop") as PopupStartDebugMatch);
        string label=Percentages.Value
            ? IamgriBetter.History.ModLocale.Pick("Шанс на победу","Win probability")
            : IamgriBetter.History.ModLocale.Pick("Букмекерский коэффициент","Bookmaker odds");
        if(Field("_chanceLbl") is TMP_Text title)title.text=label;
        for(int i=0;i<2;i++){
            string value=Value(p,i);
            if(Field(i==0?"_chance1Txt":"_chance2Txt") is TMP_Text t)t.text=value;
            if(Field("_box") is IList boxes && i<boxes.Count && boxes[i] is object box){
                if(AccessTools.Field(box.GetType(),"OddsLbl")?.GetValue(box) is TMP_Text h)h.text=label;
                if(AccessTools.Field(box.GetType(),"Odds")?.GetValue(box) is TMP_Text v)v.text=value;
            }
        }
    }
    private static void Quick(PopupStartDebugMatch __instance)
    {
        pendingChance=Chance(__instance);pendingSlot=SlotController.CurrentSlot;
        pendingMatch=pendingChance>=0?__instance?._currentMatch?.Id:null;
    }
    private static void Ended(DataMatch __0)
    {
        if(pendingMatch==null || pendingSlot!=SlotController.CurrentSlot || __0==null || pendingMatch!=__0.Id || !__0.IsMatchOver)return;
        string winner=__0.WinnerId;
        if(winner!=__0.Team1Id && winner!=__0.Team2Id)return;
        pendingMatch=null;
        Instance.Log.LogInfo($"[Better/QuickOdds] {__0.Id}: {__0.Team1Id} vs {__0.Team2Id}; P(team1)={pendingChance:F4}; winner={winner}");
    }
}

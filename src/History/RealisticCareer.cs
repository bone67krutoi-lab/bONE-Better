using System;
using BepInEx.Configuration;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class RealisticCareer
{
    internal static readonly DateTime Start=new(2026,11,17);
    private static ConfigEntry<bool> enabled;
    internal static ConfigEntry<bool> StartSetting => enabled;
    internal static void Initialize(Harmony patches,ConfigFile config)
    {
        MenuPresentation.Initialize(config);
        enabled=config.Bind("Career","StartOn17November2026",true,"Start newly created 2026 careers on 17 November 2026. Existing saves retain their date.");
        patches.Patch(AccessTools.Method(typeof(CareerStartYear),"Apply"),prefix:new HarmonyMethod(typeof(RealisticCareer),nameof(BeforeStart)),postfix:new HarmonyMethod(typeof(RealisticCareer),nameof(AfterStart)),finalizer:new HarmonyMethod(typeof(RealisticCareer),nameof(RestoreDefault)));
    }
    private static void BeforeStart(int __0,out long __state)
    {
        __state=GlobalValues.DefaultStartGameDate.Ticks;
        if(enabled.Value && __0==2026) GlobalValues.DefaultStartGameDate=new Il2CppSystem.DateTime(Start.Ticks);
    }
    private static void AfterStart(int __0,long __state)
    {
        GlobalValues.DefaultStartGameDate=new Il2CppSystem.DateTime(__state);
        if(!enabled.Value || __0!=2026) return;
        GlobalValues.StartGameDate=new Il2CppSystem.DateTime(Start.Ticks);
        GlobalValues.CurrentDate=new Il2CppSystem.DateTime(Start.Ticks);
        BetterPlugin.Instance.Log.LogInfo("[Better/Career] New 2026 career starts on 2026-11-17.");
    }
    private static Exception RestoreDefault(long __state,Exception __exception)
    {
        GlobalValues.DefaultStartGameDate=new Il2CppSystem.DateTime(__state);
        return __exception;
    }
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        CareerSettings.Attach(bridge,patches);
    }
}

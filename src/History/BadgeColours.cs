using System.Collections;
using System;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class BadgeColours
{
    private static EmSkinUi ui;
    private static Func<string,uint> teamColour;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        teamColour=AccessTools.Method(bridge.Type("Theme"),"TeamColour",new[]{typeof(string)}).CreateDelegate<Func<string,uint>>();
        patches.Patch(AccessTools.Method(ui.Type("Badges"),"Get"),
            prefix:new HarmonyMethod(typeof(BadgeColours),nameof(BeforeGet)));
    }
    private static void BeforeGet(string __1,bool __2,ref uint __6)
    {
        if(__2 || string.IsNullOrEmpty(__1))return;
        // Badges.Get includes forceCol in its cache key and uses it when composing
        // the background. Keeping that native path also retains its frame budget.
        __6=teamColour(__1);
    }
    internal static void Invalidate(string teamId)
    {
        MenuPresentation.InvalidateColours();
        if(ui?.Static("Look","_badges") is not IEnumerable badges)return;
        foreach(var badge in badges)
        {
            if(badge==null || !Equals(EmSkinUi.Field(badge,"Id"),teamId) ||
                Equals(EmSkinUi.Field(badge,"Tour"),true))continue;
            EmSkinUi.Set(badge,"From",null);
        }
    }
}

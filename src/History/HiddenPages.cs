using System;
using BepInEx.Configuration;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;

namespace IamgriBetter.History;

internal static class HiddenPages
{
    private static ConfigEntry<bool> enabled;
    private static int frame=-1;
    private static string screen;
    private static readonly float[] next={0,0,0,0};
    private static readonly bool[] wasVisible={false,false,false,false};

    internal static void Attach(EmSkinUi ui,Harmony patches)
    {
        enabled=BetterPlugin.Instance.Config.Bind("Performance","ThrottleHiddenPages",true,
            "Poll hidden EMSkin mail, talk, shop and basecamp pages twice per second. Visible pages still update normally.");
        string[] pages={"Inbox","Talk","Shop","Basecamp"};
        foreach(string page in pages)
            patches.Patch(AccessTools.Method(ui.Type(page+"Page"),"Tick"),prefix:new HarmonyMethod(typeof(HiddenPages),page));
    }

    private static bool Inbox(InboxWindow ____win)=>Run(0,"inbox",____win);
    private static bool Talk(TalkWindow ____win)=>Run(1,"talk",____win);
    private static bool Shop(ShopWindow_v2 ____win)=>Run(2,"shop",____win);
    private static bool Basecamp(Basecamp_v2 ____win)=>Run(3,"basecamp",____win);

    private static bool Run(int index,string name,Component window)
    {
        if(!enabled.Value)return true;
        var current=Time.frameCount;
        if(current!=frame){
            frame=current;
            screen=MainWindows.Instance?._currentWindowName;
        }
        // Overlays may be visible even when their name is not the navigation key.
        bool visible=screen==name || (window!=null && window.gameObject.activeInHierarchy);
        bool closing=wasVisible[index] && !visible;
        wasVisible[index]=visible;
        if(visible || closing || string.IsNullOrEmpty(screen))return true;
        float now=Time.unscaledTime;
        if(now<next[index])return false;
        next[index]=now+.5f;
        return true;
    }
}

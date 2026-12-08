using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using IamgriGrandSlam;
namespace IamgriBetter.History;
internal static class TrophyArtwork
{
    private static readonly Harmony patches=new("local.iamgri.better.trophy-artwork");
    private static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge)
    {
        patches.UnpatchSelf(); ui=bridge;
        patches.Patch(AccessTools.Method(ui.Type("Trophies"),"For",new[]{typeof(string),typeof(string),typeof(int)}),postfix:new HarmonyMethod(typeof(TrophyArtwork),nameof(Resolve)));
        patches.Patch(AccessTools.Method(ui.Type("Trophies"),"For",new[]{typeof(string),typeof(string),typeof(int),typeof(string)}),postfix:new HarmonyMethod(typeof(TrophyArtwork),nameof(Resolve)));
    }
    private static Sprite Load(string name) => ui.Call("Trophies","Load",name) as Sprite;
    private static void Resolve(string __0,string __1,int __2,ref Sprite __result)
    {
        try
        {
            if(__0?.StartsWith("better-role:")==true){__result=RoleAwards.Art;return;}
            if(MvpCups.Singapore(__1)){__result=MvpCups.Asset("singapore-cup.png");return;}
            string fixedMajor=ArtworkRules.FixedMajorFile(__0,__1,__2);
            if(fixedMajor!=null) {
                var exact=Load(fixedMajor); if(exact!=null) { __result=exact; return; }
            }
            string major=MajorArtwork.FileFor(__0,__2);
            if(major!=null) {
                var chosen=Load(major); if(chosen!=null) { __result=chosen; return; }
            }
            string packed=ArtworkRules.PackFile(__1,__2);
            if(packed!=null) {
                var supplied=Load("better pack "+packed);
                if(supplied!=null) { __result=supplied; return; }
            }
            if(__0?.StartsWith("better-history-grandslam:",StringComparison.Ordinal)==true)
            {
                __result=Load("grand slam")??__result; return;
            }
            if(__0!=null && __0.StartsWith("better-history-major:",StringComparison.Ordinal))
            {
                string id=__0.Substring("better-history-major:".Length);
                var exact=Load("better history "+id+" major"); if(exact!=null) { __result=exact; return; }
            }
            if(__result==null && __0!=null && __0.StartsWith("better-history-tier1:",StringComparison.Ordinal))
            {
                string key=HistoryRules.Normalize(__1);
                string file=key.Contains("eslproleague")||key.Contains("esleseaproleague")?"esl pro league":
                    key.Contains("cologne")?"iem cologne":key.Contains("katowice")?"iem krakow":
                    key.Contains("dallas")&&key.StartsWith("iem")?"iem dallas":key.Contains("iemrio")?"iem rio":
                    key.Contains("beijing")?"iem beijing":key.Contains("pglastana")?"pgl astana":
                    key.Contains("blastbounty")?"blast bounty":key.Contains("blastopen")?"blast open":
                    key.Contains("blastrivals")?"blast rivals":key.Contains("esportsworldcup")?"ewc":null;
                if(file!=null) __result=Load(file);
            }
            // Preserve existing EMSkin artwork. A neutral fallback prevents blank trophy cells.
            if(__result==null && (__2==0 || __2==2 || (__0?.StartsWith("better-history-tier1:",StringComparison.Ordinal)??false))) __result=Load(__2==2?"better generic major":"better generic tier1");
        }
        catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Art] "+e.Message); }
    }
}


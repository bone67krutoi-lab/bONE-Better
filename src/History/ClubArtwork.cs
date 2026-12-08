using System;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;
namespace IamgriBetter.History;
internal static class ClubArtwork
{
    private static readonly Harmony patches=new("local.iamgri.better.club-artwork");
    private static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge)
    {
        patches.UnpatchSelf(); ui=bridge;
        patches.Patch(AccessTools.Method(ui.Type("ClubPage"),"Placement"),postfix:new HarmonyMethod(typeof(ClubArtwork),nameof(Placement)));
        patches.Patch(AccessTools.Method(ui.Type("ClubPage"),"TourBadge"),postfix:new HarmonyMethod(typeof(ClubArtwork),nameof(Badge)));
    }
    private static void Placement(GameObject __0,int __4)
    {
        try
        {
            string file=__4 switch {1=>"better placement winner",2=>"better placement silver",3 or 4=>"better placement bronze",_=>null};
            if(file==null) return;
            var image=__0?.transform.Find("Place/Trophy")?.GetComponent<RawImage>();
            var sprite=ui.Call("Trophies","Load",file) as Sprite;
            if(image==null || sprite==null) return;
            image.texture=sprite.texture; image.color=Color.white; image.uvRect=new Rect(0,0,1,1);
            ui.Place(image.gameObject,6,3,16,16);
        }
        catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Club art] "+e.Message); }
    }
    private static void Badge(object __result,string __1,string __2)
    {
        try
        {
            var history=ProfileEnhancements.FindDisplayEvent(__1,__2);
            if(history==null && !(ui.Static("ClubPage","_tab") is int tab && tab==5)) return;
            int tier=history?.Tier??(HistoryRules.Normalize(__2).Contains("major")?2:0);
            if(history==null) try {
                var tournament=ChunkedStorage<DataTournaments,DataTournament>.Get(__1);
                if(tournament!=null) tier=(int)tournament.Tier;
            } catch { }
            var sprite=ui.Call("Trophies","For",__1,history?.Name??__2,tier) as Sprite;
            if(sprite==null) return;
            // SetSprite cancels the native image-loader queue for this synthetic ID.
            ui.CallOn(ui.Static("ClubPage","_logos"),"SetSprite",EmSkinUi.Field(__result,"Logo"),__1,sprite);
            // Display the cup itself; do not turn it back into an organizer badge on TickBadges.
            EmSkinUi.Set(__result,"From",sprite);
            ui.Call("Look","Made",__result,sprite);
        }
        catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Club art] "+e.Message); }
    }
}

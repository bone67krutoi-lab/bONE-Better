using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;
namespace IamgriBetter.History;

internal static class IconRecovery
{
    private static EmSkinUi ui;
    private static float nextCheckTime;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        patches.Patch(AccessTools.Method(ui.Type("LogoKit"),"Tick"),prefix:new HarmonyMethod(typeof(IconRecovery),nameof(BeforeTick)));
    }
    private static bool Missing(Sprite sprite)
    {
        try{return sprite==null || sprite.texture==null;}catch{return true;}
    }
    private static void BeforeTick(object __instance,bool __0)
    {
        if(!__0)return;
        float now = Time.unscaledTime;
        if(now < nextCheckTime) return;
        nextCheckTime = now + 1.0f;
        if(EmSkinUi.Field(__instance,"_all") is not IList slots)return;
        for(int i = slots.Count - 1; i >= 0; i--)
        {
            var slot = slots[i];
            if (slot == null) continue;
            try
            {
                if(!EmSkinUi.Field<bool>(slot,"Shown"))continue;
                string id=EmSkinUi.Field(slot,"For") as string;
                var image=EmSkinUi.Field<Image>(slot,"Img");
                if(string.IsNullOrEmpty(id) || image==null || !image.gameObject.activeInHierarchy || !Missing(image.sprite))continue;
                // Native Tick skips Shown slots whose Set sprite has been destroyed.
                // Re-enter its existing load queue instead of retaining a blank tile.
                string key=EmSkinUi.Field(slot,"ForKey") as string;
                if(key!=null && ui.Static("LogoKit","_cache") is IDictionary cache)cache.Remove(key);
                if(ui.Static("PhotoSwap","_sprites") is IDictionary portraits)
                    foreach(var k in portraits.Keys.Cast<object>().ToArray())
                        if(portraits[k] is Sprite sp && Missing(sp))portraits.Remove(k);
                EmSkinUi.Set(slot,"For",null);EmSkinUi.Set(slot,"ForKey",null);EmSkinUi.Set(slot,"Shown",false);EmSkinUi.Set(slot,"Set",null);
                var loader=EmSkinUi.Field<ImageLoader>(slot,"Loader");if(loader!=null)loader._lastId=null;
                ui.CallOn(__instance,"Set",slot,id);
            }
            catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Images] Icon reload: "+e.Message); }
        }
    }
}

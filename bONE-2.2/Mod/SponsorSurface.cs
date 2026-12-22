using HarmonyLib;
using UnityEngine;

namespace Bone22;

// Only bind the live window while it is actually open. Otherwise leave the
// stock scene search, ownership of the buttons and all payout logic intact.
internal static class SponsorSurface {
    static Action hideOriginal;
    static bool warned;
    internal static void Attach(){
        var type=Plugin.TypeOf("SponsorsPage");
        if(AccessTools.Field(type,"_win")?.FieldType!=typeof(SponsorsWindow)||
           AccessTools.Field(type,"_pageRoot")?.FieldType!=typeof(GameObject)||
           AccessTools.Field(type,"_wasUp")?.FieldType!=typeof(bool))throw new MissingFieldException("SponsorsPage");
        hideOriginal=AccessTools.Method(type,"HideGame").CreateDelegate<Action>();
        Plugin.Hooks.Patch(AccessTools.Method(type,"Tick"),
            prefix:new HarmonyMethod(typeof(SponsorSurface),nameof(Before)),
            postfix:new HarmonyMethod(typeof(SponsorSurface),nameof(After)));
    }
    static void Before(ref SponsorsWindow ____win,bool ____wasUp,GameObject ____pageRoot,out bool __state){
        __state=false;
        if(warned||____wasUp&&____pageRoot)return;
        try{
            if(!____win){
                var main=MainWindows.Instance;
                if(!main)return;
                var current=main._currentWindow;
                if(!current)return;
                var sponsor=current.TryCast<SponsorsWindow>();
                if(!sponsor||!sponsor.gameObject.activeInHierarchy||!sponsor._overview)return;
                ____win=sponsor;
            }
            __state=true;
        }catch(Exception e){Problem(e);}
    }
    static void After(bool __state,bool ____wasUp,GameObject ____pageRoot,SponsorsWindow ____win){
        if(!__state||!____wasUp||warned)return;
        try{
            if(!____pageRoot||!____win||!____pageRoot.activeInHierarchy||
               ____pageRoot.transform.parent!=____win.transform||!____pageRoot.transform.Find("EMSponsors"))return;
            // Do the skin's normal hide on the entry tick as well as its
            // periodic check. Do not mask input on the canvas or modal dialogs.
            hideOriginal();
        }catch(Exception e){Problem(e);}
    }
    static void Problem(Exception e){
        warned=true;
        Plugin.Warn("Sponsor page using original discovery: "+e.Message);
    }
}
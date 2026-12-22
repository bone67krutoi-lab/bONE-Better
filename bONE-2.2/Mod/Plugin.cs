using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Bone22;

[BepInPlugin("local.bone.classic22","bONE Better 2.2 • Classic","2.2.3")]
[BepInDependency("local.iamgri.better")]
public sealed class Plugin : BasePlugin {
    internal static readonly Harmony Hooks = new("local.bone.classic22");
    internal static Plugin Instance;
    internal static Type TypeOf(string fullName) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(a=>a.GetType(fullName,false)).FirstOrDefault(t=>t!=null);
    internal static void Info(string text)=>Instance.Log.LogInfo(text);
    internal static void Warn(string text)=>Instance.Log.LogWarning(text);
    static bool attached, jerseys;
    static int frame;
    static float next;
    public override bool Unload(){Bone.Faceit.Plugin.Stop(); Bone.Faceit.Page.ReleaseFonts(); Hooks.UnpatchSelf();return true;}
    public override void Load(){
        Instance=this;
        try{TesterRoster.Attach();}catch(Exception e){Warn("Tester roster: "+e);}
        jerseys=Config.Bind("Portraits","NativeKits",true,"Fit team shirts locally. Manual portraits take priority.").Value;
        Hooks.Patch(AccessTools.Method(typeof(EventSystem),"Update"),postfix:new HarmonyMethod(typeof(Plugin),nameof(Update)));
    }
    static void Update(){
        if(frame==Time.frameCount)return;
        frame=Time.frameCount;
        if(!attached){
            if(Time.unscaledTime<next)return;
            next=Time.unscaledTime+1;
            var pm=TypeOf("PostMatch");
            var pp=TypeOf("IamgriBetter.History.PlayerPortrait");
            if(pm==null || pp==null)return;
            attached=true;
            try{MatchView.Attach(pm);}catch(Exception e){Warn("Post-match hooks: "+e);}
            try{Seasons.Attach();}catch(Exception e){Warn("Season hooks: "+e);}
            try{Career.Attach();}catch(Exception e){Warn("Career hooks: "+e);}
            try{FontRefresh.Attach();}catch(Exception e){Warn("Font guard: "+e);}
            try{ScoutWork.Attach();Preparation.Attach();}catch(Exception e){Warn("Scout: "+e);}
            try{SponsorSurface.Attach();}catch(Exception e){Warn("Sponsor surface: "+e);}
            try{Ladder.Attach();}catch(Exception e){Warn("Ladder: "+e);}
            if(Instance.Config.Bind("FACEIT","Native",true,"Enable native FACEIT ranking, profiles and match stats").Value)
                try{Bone.Faceit.Plugin.Attach(pp.Assembly,pm.Assembly);}catch(Exception e){Warn("FACEIT: "+e);}
            if(jerseys)try{Kits.Attach(pp);}catch(Exception e){Warn("Jersey hooks: "+e);jerseys=false;}
        }
        if(jerseys)Kits.Tick();
        Seasons.Tick();
        Ladder.Tick();
        Bone.Faceit.Plugin.Tick();
        ScoutWork.Tick();
        Preparation.Tick();
    }
}
using System;
using System.IO;
using System.Reflection;
using System.Linq.Expressions;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
namespace IamgriBetter;

// Plain modules are not independently discovered by BepInEx.
public abstract class Module
{
    private ConfigFile config;
    public ManualLogSource Log => BetterPlugin.Instance.Log;
    public ConfigFile Config => config ??= new ConfigFile(Path.Combine(Paths.ConfigPath,
        GetType().Namespace switch {
            "IamgriGrandSlam" => "local.iamgri.grandslam.cfg",
            "IamgriThirdPlace" => "com.iamgri.thirdplace.cfg",
            "IamgriClassicOdds" => "com.iamgri.classicodds.cfg",
            _ => "local.iamgri.updatefeatures.cfg"
        }), true);
    public abstract void Load();
    public virtual bool Unload() => true;
}

[BepInPlugin("local.iamgri.better", "bONE Better", BetterPlugin.ReleaseVersion)]
[BepInDependency("com.gri.emskin", BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency("com.iamgri.thirdplace", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.iamgri.classicodds", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.iamgri.grandslam", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.iamgri.updatefeatures", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class BetterPlugin : BasePlugin
{
    internal const string ReleaseVersion = "2.0.3";
    internal static BetterPlugin Instance;
    private readonly Harmony bootstrap = new("local.iamgri.better.bootstrap");
    private static float next;
    private static int lastUiFrame = -1;
    public override void Load()
    {
        Instance = this;
        try
        {
            using var input=File.OpenRead(typeof(BetterPlugin).Assembly.Location);
            using var sha=System.Security.Cryptography.SHA256.Create();
            Log.LogInfo("[Better/Build] SHA256="+Convert.ToHexString(sha.ComputeHash(input)));
        }
        catch(Exception error){Log.LogWarning("[Better/Build] Cannot read assembly hash: "+error.Message);}
        History.DayPerformance.Initialize(Config);
        History.AiTransferSchedule.Initialize(Config);
        History.WinterSnowOverlay.Initialize(Config);
        History.CalendarFiles.Ensure();
        History.RealisticCareer.Initialize(bootstrap,Config);
        History.CareerOptions.Initialize(bootstrap,Config);
        History.DatabaseSquads.Initialize(bootstrap);
        History.FeatureAttachment.Run("Koll caster",()=>History.KollCaster.Attach(bootstrap),message=>Log.LogWarning(message));
        LoadModule(new IamgriThirdPlace.ThirdPlacePlugin());
        LoadModule(new IamgriGrandSlam.Plugin());
        LoadModule(new IamgriUpdateFeatures.Plugin());
        LoadModule(new IamgriClassicOdds.ClassicOddsPlugin());
        bootstrap.Patch(AccessTools.Method(typeof(EventSystem), "Update"), postfix: new HarmonyMethod(typeof(BetterPlugin), nameof(Tick)));
        Log.LogInfo($"[Better] {loaded}/4 modules initialized; legacy config paths preserved.");
    }
    private int loaded;
    private static bool thirdActive,oddsActive,grandSlamActive;
    private void LoadModule(Module module)
    {
        string token=module.GetType().Namespace switch {"IamgriThirdPlace"=>"thirdplace","IamgriGrandSlam"=>"grandslam","IamgriClassicOdds"=>"classicodds",_=>"updatefeatures"};
        if(IL2CPPChainloader.Instance.Plugins.Values.Any(p=>p.Metadata.GUID!="local.iamgri.better" && new string((p.Metadata.GUID+p.Metadata.Name).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant().Contains(token)))
        { Log.LogInfo("[Better] External module already present: "+token+"; bundled copy disabled."); return; }
        try { module.Load(); loaded++; if(token=="thirdplace")thirdActive=true; if(token=="classicodds")oddsActive=true; if(token=="grandslam")grandSlamActive=true; Log.LogInfo("[Better] Ready: "+module.GetType().Namespace); }
        catch(Exception e) { Log.LogError("[Better] Module failed: "+module.GetType().Namespace+" "+e); }
    }
    private static void Tick()
    {
        History.KollCaster.MixTick();
        int frame = Time.frameCount;
        if (frame == lastUiFrame) return;
        lastUiFrame = frame;
#if TESTER_BUILD
        if (!Licensing.TesterGate.Allow()) return;
#endif
        History.CareerPresentation.Animate();
        History.WinterSnowOverlay.Tick();
        History.ProfileEnhancements.AttachNext();
        History.CareerClicks.Pump();
        if (grandSlamActive) IamgriGrandSlam.Plugin.OnHostFrame();
        History.FaceitScouting.TickFrame();
        bool computingDay = History.BatchDayPace.Running || CalendarController.IsDayBeingComputed;
        if (!computingDay)
        {
            History.PlayerPortrait.Tick();
            History.VrsDatabaseRefresh.Tick();
            History.InventoryShop.Tick();
        }
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.5f;
        if (!computingDay) IamgriUpdateFeatures.Plugin.Instance?.Poll();
        try { if(thirdActive) IamgriThirdPlace.ThirdPlacePlugin.OnHostTick(); } catch(Exception e) { Instance.Log.LogError("[Better/ThirdPlace] "+e); }
        if(oddsActive) IamgriClassicOdds.ClassicOddsPlugin.OnHostTick();
        if (!computingDay)
            try { History.ProfileEnhancements.Tick(); History.FaceitScouting.TickImages(); } catch(Exception e) { Instance.Log.LogWarning("[Better/History] "+e); }
    }
    private static Func<Delegate> loaderTick;
    private static Delegate previousTick;
    private static Assembly liveCore;
    private static float nextDiscovery;
    internal static Assembly ActiveCore()
    {
        if(loaderTick!=null){
            var tick=loaderTick();
            if(tick!=null){
                if(!ReferenceEquals(tick,previousTick)){
                    liveCore=tick.Method.DeclaringType?.Assembly;
                    previousTick=tick;
                }
                return liveCore;
            }
        }
        if(Time.unscaledTime<nextDiscovery)return null;
        nextDiscovery=Time.unscaledTime+1;
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){
            var field=assembly.GetType("Loader")?.GetField("_tick",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            var candidate=(field?.GetValue(null) as Delegate)?.Method.DeclaringType?.Assembly;
            if(candidate?.GetType("PreMatch")==null)continue;
            loaderTick=Expression.Lambda<Func<Delegate>>(Expression.Convert(Expression.Field(null,field),typeof(Delegate))).Compile();
            previousTick=null;
            return liveCore=candidate;
        }
        return null;
    }
}




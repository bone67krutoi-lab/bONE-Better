using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;
using System.Reflection;
using Core=Bone22.Plugin;
namespace Bone.Faceit;

// The stock sidebar, calendar, settings and all non-FACEIT windows retain their original owners.
internal static class Plugin {
    static Career game;
    internal static Page Current;
    static Page.ViewState resume;
    static Page host;
    static GameObject backing;
    static Texture2D headerInk;
    static Sprite headerSprite;
    static void FillHeader(bool show){
        // A non-interactive first child behind the original arrows, date and
        // continue controls. Their hit areas, hotkeys and callbacks are untouched.
        if(show&&!backing){
            var top=MainWindows.Instance.transform.Find("TopMenu");
            if(!top)return;
            var kit=Core.TypeOf("UiKit");
            backing=(GameObject)AccessTools.Method(kit,"NewUI").Invoke(null,new object[]{"BoneFaceitBackground",top,true});
            var r=backing.transform.Cast<RectTransform>();
            r.SetAsFirstSibling();
            r.anchorMin=new Vector2(0,0);r.anchorMax=new Vector2(1,1);
            r.offsetMin=new Vector2(0,-12);r.offsetMax=new Vector2(0,4);
            // The dark uGUI vertex tint is quantised in linear colour space.
            // Sample the identical sRGB colour as the content instead.
            if(!headerInk){
                headerInk=new Texture2D(1,1,TextureFormat.RGBA32,false);
                headerInk.SetPixels32(new Color32[]{new Color32(16,17,25,255)});
                headerInk.Apply(false,true);
                headerSprite=Sprite.Create(headerInk,new Rect(0,0,1,1),new Vector2(.5f,.5f));
            }
            var image=(UnityEngine.UI.Image)AccessTools.Method(kit,"AddImage").Invoke(null,new object[]{backing,headerSprite,0xffffffffu});
            image.raycastTarget=false;
        }
        if(backing&&backing.activeSelf!=show)backing.SetActive(show);
    }
    static bool failed;
    static string path;
    static EventSystem registered;
    internal static bool Motion;
    internal static BepInEx.Configuration.ConfigEntry<int> Highlight;
    internal static bool OverlayBusy=>game.SettingsOpen||game.Read<GameObject>("matchWindow");
    internal static void Info(string text)=>Core.Info("FACEIT "+text);
    internal static void Attach(Assembly better,Assembly skin){
        path=Path.Combine(BepInEx.Paths.PluginPath,"Bone.Faceit");
        if(BepInEx.Paths.GameRootPath.EndsWith(".lab")&&Application.persistentDataPath.Replace('\\','/').EndsWith("/BoneTest3177/EsportsManager"))
            path=Environment.GetEnvironmentVariable("BONE22_ART")??path;
        foreach(var file in new[]{"Inter-Medium.ttf","Inter-SemiBold.ttf","Inter-Bold.ttf","Montserrat-Bold.ttf","faceit.fonts.Geist-Bold.ttf","faceit.bundle","faceit.png"})
            if(!File.Exists(Path.Combine(path,file)))throw new FileNotFoundException(file);
        Motion=!Core.Instance.Config.Bind("FACEIT","ReducedMotion",false,"Disable motion in the FACEIT page").Value;
        Highlight=Core.Instance.Config.Bind("FACEIT","Highlight",0,"0 gold, 1 ice, 2 mint, 3 coral");
        game=new Career(better,skin);
        Core.Hooks.Patch(game.RenderMethod,prefix:new HarmonyMethod(typeof(Plugin),nameof(Board)));
        Core.Hooks.Patch(game.OpenMethod,prefix:new HarmonyMethod(typeof(Plugin),nameof(Profile)));
        Core.Hooks.Patch(game.ParticipantMethod,prefix:new HarmonyMethod(typeof(Plugin),nameof(Participant)));
        Info("Classic page ready");
    }
    static bool Profile(object __0){
        if(Current==null||__0==null||failed||!game.Visible)return true;
        try{return !Current.EnterById(game.Prop<string>(__0,"Id"));}
        catch(Exception ex){Fail(ex);return true;}
    }
    static bool Participant(string __0){
        if(Current==null||failed||!game.Visible)return true;
        try{
            if(!Current.EnterById(__0))return true;
            game.Call("CloseMatch");return false;
        }catch(Exception ex){Fail(ex);return true;}
    }
    static bool Board(){
        if(failed||game==null||game.Read<object>("selected")!=null||!game.Read<Transform>("host")||
           !game.Read<GameObject>("sidebarRoot")||game.Board==null)return true;
        try{
            if(Current!=null){resume=Current.Remember();Release();}
            game.MakeHost();
            Show();
            return false;
        }catch(Exception e){Fail(e);return true;}
    }
    static void Release(){
        var view=Current;Current=null;view?.Dispose();
        if(host!=null)host.Display(false);
        FillHeader(false);
    }
    internal static void Stop(){
        Release();resume=null;
        if(backing)UnityEngine.Object.Destroy(backing);
        backing=null;
        if(headerSprite)UnityEngine.Object.Destroy(headerSprite);
        if(headerInk)UnityEngine.Object.Destroy(headerInk);
        headerSprite=null;headerInk=null;
        var old=host;host=null;old?.Dispose();
        if(registered&&UIElementsRuntimeUtility.activeEventSystem==registered)
            UIElementsRuntimeUtility.UnregisterEventSystem(registered);
        registered=null;
    }
    static void Fail(Exception ex){
        failed=true;Core.Warn("FACEIT fallback "+ex);
        Stop();
    }
    static void Show(){
        if(host!=null&&!host.MatchesCareer)Stop();
        var system=EventSystem.current;
        if(system&&system.isActiveAndEnabled&&UIElementsRuntimeUtility.activeEventSystem!=system){
            if(UIElementsRuntimeUtility.activeEventSystem)throw new InvalidOperationException("Another input owner");
            UIElementsRuntimeUtility.RegisterEventSystem(system);registered=system;
        }
        if(host==null){host=new Page(game,path);host.Prepare();}
        host.EndPriming();
        Current=new Page(game,path);
        Current.Mount(resume,host);resume=null;
        FillHeader(!OverlayBusy);host.Display(!OverlayBusy);
        Info("Native rows="+Current.Count);
    }
    internal static bool Prime(){
        if(game==null||failed||Current!=null||game.Visible)return false;
        if(host==null){
            host=new Page(game,path);
            try{host.Prepare();}
            catch{var broken=host;host=null;broken.Dispose();throw;}
            return true;
        }
        return host.MatchesCareer&&host.PrimeNext();
    }
    internal static void Tick(){
        if(failed||game==null||host==null)return;
        try{
            if(!MainWindows.Instance||!MainWindows.Instance.gameObject.activeInHierarchy||!host.SameSlot){Stop();return;}
            if(!host.MatchesCareer){
                bool reopen=Current!=null&&game.Visible;
                var state=reopen?Current.Remember():null;
                Stop();
                if(reopen){resume=state;Show();}
                return;
            }
            if(!game.Visible){
                if(Current!=null){Release();resume=null;}
                return;
            }
            if(Current!=null&&!Current.Valid){resume=Current.Remember();Release();}
            if(Current==null)Show();
            if(OverlayBusy){FillHeader(false);host.Display(false);Current.Cancel();return;}
            FillHeader(true);host.Display(true);host.Glow();Current.Tick();
        }catch(Exception e){
            Fail(e);
            try{if(game.Visible)game.Call("Render");}catch(Exception restore){Core.Warn("FACEIT restore "+restore);}
        }
    }
}
internal sealed partial class Page {
    static readonly System.Globalization.CultureInfo Ru=System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
    static void Visible(VisualElement el,bool value)=>el.style.display=value?DisplayStyle.Flex:DisplayStyle.None;
    internal bool SameSlot=>slot==SlotController.CurrentSlot&&owner;
    internal bool MatchesCareer=>SameSlot&&Screen.width==width&&Screen.height==height;
    internal static readonly Dictionary<string,UnityEngine.TextCore.Text.FontAsset> SharedFonts=new();
    static void PinFont(UnityEngine.TextCore.Text.FontAsset font){
        if(!font||!font.material)throw new InvalidDataException("Missing FACEIT font material");
        font.hideFlags|=HideFlags.DontUnloadUnusedAsset;
        font.material.hideFlags|=HideFlags.DontUnloadUnusedAsset;
        if(font.atlasTexture)font.atlasTexture.hideFlags|=HideFlags.DontUnloadUnusedAsset;
    }
    internal static void ReleaseFonts(){
        foreach(var f in SharedFonts.Values)if(f){
            if(f.material)f.material.hideFlags&=~HideFlags.DontUnloadUnusedAsset;
            if(f.atlasTexture)f.atlasTexture.hideFlags&=~HideFlags.DontUnloadUnusedAsset;
            UnityEngine.Object.Destroy(f);
        }
        SharedFonts.Clear();
    }
    bool showing=true;
    internal void Display(bool on){
        if(showing==on||root==null)return;
        showing=on;Visible(root,on);
    }
    internal void Cancel(){deferred=null;}
    internal void Prepare(){MountPanel();}
    int prime;
    VisualElement ghost;
    internal bool PrimeNext(){
        if(prime>=6)return false;
        if(prime==5){EndPriming();Display(false);return false;}
        if(ghost==null){
            ghost=Box(canvas,"glyph-cache",0,0,1800,40);
            // Keep the text in the layout pass without a visible overlay or any hit regions.
            ghost.style.opacity=.008f;
            Art(ghost,"faceit",0,0,24,18);
            var chip=Box(ghost,"frame",20,0,84,20,Panel,5);Outline(chip,Line);
        }
        T(ghost,"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ абвгдеёжзийклмнопрстуфхцчшщъыьэюя 0123456789 · +−/%",0,0,1790,35,16,Ink,prime++);
        Texture(new[]{"nav-tournaments","trend-up","star","nav-transfers","caret-right"}[prime-1]);
        return true;
    }
    internal void EndPriming(){prime=6;ghost?.RemoveFromHierarchy();ghost=null;}
    internal void Glow(){TickGlow();}
    void Backdrop(){
        Box(canvas,"page",218,84,1702,H-84,Bg,0,true);
        Box(canvas,"faceit-heading",352,0,1203,84,Bg,0,true);
    }
    readonly List<(Image dst,string id)> tracked=new();
    void Track(Image dst,string id){
        if(tracked.Count>=90)tracked.RemoveAll(x=>x.dst.panel==null);
        tracked.Add((dst,id));
    }
    void Untrack(bool keep){
        if(keep)tracked.RemoveAll(x=>!bodyView.Contains(x.dst));
        else tracked.Clear();
    }
    internal void RefreshKit(string id,Sprite sprite){
        if(!sprite)return;
        foreach(var pair in tracked)if(pair.id==id&&pair.dst.panel!=null){
            waiting.RemoveAll(x=>x.Item1==pair.dst);
            pair.dst.sprite=null;pair.dst.image=null;
            AssignPhoto(pair.dst,sprite);
        }
    }
}
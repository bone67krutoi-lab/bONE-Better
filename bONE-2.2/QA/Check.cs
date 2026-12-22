using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using System.Collections;
using System.Reflection;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.EventSystems;
using Obj=UnityEngine.Object;
namespace Bone22Checks;
[BepInPlugin("bone22.lab","bONE lab","2.2.0")]
public sealed partial class Check : BasePlugin {
    static readonly string Output=Environment.GetEnvironmentVariable("BONE22_QA");
    static readonly Stopwatch Clock=Stopwatch.StartNew();
    static int stage,last,entered;
    static double after;
    static Type photo,post;
    static void Note(string s)=>File.AppendAllText(Path.Combine(Output,"report.txt"),s+"\n");
    static Type Find(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name,false)).FirstOrDefault(t=>t!=null);
    static object Field(Type type,string field,object obj=null)=>AccessTools.Field(type,field).GetValue(obj);
    static object Call(Type t,string n,params object[] args)=>AccessTools.Method(t,n).Invoke(null,args);
    public override void Load(){
        if(string.IsNullOrEmpty(Output)||!Directory.Exists(Output))return;
        if(!Path.GetFullPath(Application.persistentDataPath).EndsWith(@"\BoneTest3177\EsportsManager",StringComparison.OrdinalIgnoreCase)){
            Log.LogError("Invalid isolation"); Application.Quit();return;
        }
        try{
            AudioListener.volume=0; AudioListener.pause=true;
            var h=new Harmony("bone22.lab");
            foreach(string n in new[]{"Available","Enabled","IsOn"})
                h.Patch(AccessTools.PropertyGetter(typeof(CloudSync),n),prefix:new HarmonyMethod(typeof(Check),nameof(Off)));
            foreach(string n in new[]{"Play","Prepare"})
                h.Patch(AccessTools.Method(typeof(UnityEngine.Video.VideoPlayer),n),prefix:new HarmonyMethod(typeof(Check),nameof(Mute)));
            h.Patch(AccessTools.Method(typeof(EventSystem),"Update"),postfix:new HarmonyMethod(typeof(Check),nameof(Tick)));
            Application.runInBackground=true;
            Note($"BOOT {Application.version} {Application.unityVersion} profile={Application.persistentDataPath}");
        }catch(Exception e){Note("FAIL startup "+e);Application.Quit();}
    }
    static void Mute(UnityEngine.Video.VideoPlayer __instance)=>__instance.audioOutputMode=UnityEngine.Video.VideoAudioOutputMode.None;
    static bool Off(ref bool __result){__result=false;return false;}
    static int checks,notReady;
    static void CheckEngine(){
        checks++;
        if(ContractEngine.Instance==null)notReady++;
    }
    static DataMatch match;
    static int photoFaults;
    static bool BrokenPhoto(object __0){
        if(photoFaults<4&&ReferenceEquals(__0,Field(post,"_mvpPhoto"))){
            photoFaults++;
            throw new InvalidOperationException("QA: missing live MVP portrait");
        }
        return true;
    }
    static DataPlayer subject;
    static void Inspect(){
        photo=Find("PhotoSwap");post=Find("PostMatch");
        Note("active "+GlobalValues.DataTeam.Nick+" photo ready="+Call(photo,"Ready"));
        var squad=GlobalValues.DataTeam.GetAllPlayers();
        for(int i=0;i<squad.Count;i++){
            var p=squad[i];
            if(p==null)continue;
            var history=DataBase<PlayerStatsDatabase,EntityStats>.Get(p.Id)?.OverAll?._matchHistory;
            var want=Call(photo,"Want",p);
            Note($"player {p.Nick} matches={history?.Count} kit={Call(photo,"KeyOf",want)}");
            if(p.Nick=="m0NESY")subject=p;
            if(match==null&&history!=null){
                for(int k=history.Count-1;k>=0;k--){
                    var m=ChunkedStorage<MatchStorage,DataMatch>.Get(history[k]);
                    if(m==null||!m.IsMatchOver||m.MapStatsIds==null||m.MapStatsIds.Count==0)continue;
                    match=m;
                    if(m.MapStatsIds.Count>1)break;
                }
            }
        }
        if(subject!=null && !Fix && Environment.GetEnvironmentVariable("BONE22_FAULT")!="yes")Export();
        if(Fix)Note("initial sprite "+Selected()?.name);
        if(match==null)throw new Exception("No completed game");
        Note($"MATCH {match.Team1.Nick} {match.Team1Score}:{match.Team2Score} {match.Team2.Nick} ids={match.MapStatsIds.Count} maps={match.MapStats?.Count} mvp={match.MVPId}");
        if(Environment.GetEnvironmentVariable("BONE22_FAULT")=="yes")
            new Harmony("bone22.fault").Patch(AccessTools.Method(Find("Look"),"SetPhoto"),prefix:new HarmonyMethod(typeof(Check),nameof(BrokenPhoto)));
        Call(post,"View",match);
    }
    static bool Fix=>Environment.GetEnvironmentVariable("BONE22_MODE")=="Fix";
    static Sprite Selected()=>(Sprite)Call(Find("IamgriBetter.History.PlayerPortrait"),"ResolveSelected",subject.Id);
    static void Export(){
        var choice=Call(photo,"Want",subject);
        if(choice==null)return;
        var tuple=(System.Runtime.CompilerServices.ITuple)choice;
        object[] args={tuple[0],tuple[1],tuple[2],0,0,0d};
        var bytes=(byte[])Call(photo,"Compose",args);
        int w=(int)args[3],h=(int)args[4];
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
        tex.LoadRawTextureData((byte[])Call(photo,"Flip",bytes,w,h));tex.Apply();
        File.WriteAllBytes(Path.Combine(Output,"shirt.png"),ImageConversion.EncodeToPNG(tex));
        Obj.Destroy(tex);
        Note($"rendered {w}x{h} {subject.Nick} {Call(photo,"KeyOf",choice)}");
    }
    static void Report(){
        var empty=(TMPro.TMP_Text)Field(post,"_statsEmpty");
        var name=(TMPro.TMP_Text)Field(post,"_mvpNick");
        Note($"DISPLAY open={Field(post,"_open")} maps={((IList)Field(post,"_maps")).Count} mvp={name?.text} empty={empty?.gameObject.activeSelf} errs={Field(post,"_errs")}");
    }
    static object Native=>Field(Find("Bone.Faceit.Plugin"),"Current")??throw new Exception("Native page missing");
    static object Prop(string key)=>Field(Native.GetType(),key,Native);
    static void NativeHit(string id){
        var page=Native;
        foreach(var item in (IEnumerable)Prop("clicks")){
            var tuple=(System.Runtime.CompilerServices.ITuple)item;
            string name=(string)tuple[0].GetType().GetProperty("name").GetValue(tuple[0]);
            if(name!=id)continue;
            ((Il2CppSystem.Action)tuple[1]).Invoke();
            Note("Hit "+id);return;
        }
        throw new Exception("No hit "+id);
    }
    static void Shot(string name)=>ScreenCapture.CaptureScreenshot(Path.Combine(Output,name+".png"));
    static void Next(double delay){stage++;entered=last;after=Clock.Elapsed.TotalSeconds+delay;}
    static void Tick(){
        if(stage<0||last==Time.frameCount)return;
        last=Time.frameCount;
        try{
            if(stage>=3&&Environment.GetEnvironmentVariable("BONE22_CATALOG")=="yes"){
                if(Clock.Elapsed.TotalSeconds>299)throw new TimeoutException("catalog");
                if(Clock.Elapsed.TotalSeconds>=after)Catalog();
                return;
            }
            if(Clock.Elapsed.TotalSeconds>190)throw new TimeoutException(stage.ToString());
            if(stage>=3&&Measuring){Benchmark();return;}
            if(stage==6&&arrival>0&&firstNativeFrame==0&&GameObject.Find("EMSponsorsPage/EMSponsors"))firstNativeFrame=last-arrival;
            if(Clock.Elapsed.TotalSeconds<after||last-entered<5)return;
            if(stage>=3&&Environment.GetEnvironmentVariable("BONE22_TABS")=="yes"){CheckTabs();return;}
            if(stage>=3&&Environment.GetEnvironmentVariable("BONE22_SPONSORS")=="yes"){SponsorCheck();return;}
            if(stage>=3&&Environment.GetEnvironmentVariable("BONE22_FUT")=="yes"){CheckFut();return;}
            switch(stage){
                case 0:
                    if(Clock.Elapsed.TotalSeconds<22||Obj.FindObjectOfType<MainMenuInitializer>()==null||Find("DatabaseKeeper")==null||!(bool)Call(Find("DatabaseKeeper"),"MenuIdle"))return;
                    Screen.SetResolution(1366,768,false);
                    Next(2);break;
                case 1:
                    if(Environment.GetEnvironmentVariable("BONE22_YEAR")=="yes"){YearTest();return;}
                    if(Environment.GetEnvironmentVariable("BONE22_FUT")=="yes")CheckPool();
                    if(Measuring)MeasureHooks();
                    if(CloudSync.Available||CloudSync.Enabled||CloudSync.IsOn)throw new Exception("cloud active");
                    if(Fix)new Harmony("bone22.checks").Patch(AccessTools.Method(Find("SquadMoves"),"Week"),prefix:new HarmonyMethod(typeof(Check),nameof(CheckEngine)));
                    Note("load");Obj.FindObjectOfType<MainMenuInitializer>().LoadSave("68881");Next(1);break;
                case 2:
                    if(SlotController.CurrentSlot!="68881"||MainWindows.Instance==null||!GameObject.Find("EMHome"))return;
                    Next(3);break;
                case 3:Inspect();Next(3);break;
                case 4:Report();ScreenCapture.CaptureScreenshot(Path.Combine(Output,"match.png"));Next(1);break;
                case 5:
                    if(Environment.GetEnvironmentVariable("BONE22_FAULT")=="yes"){
                        // The live panel refresh count depends on frame timing.
                        // Exercise the same MVP binding exactly four times, even on a slow boot.
                        if(photoFaults==0)throw new Exception("MVP error hook not reached");
                        while(photoFaults<4){
                            int before=photoFaults;
                            Call(post,"FillMvp");
                            if(photoFaults!=before+1)throw new Exception("MVP injection was not observed");
                        }
                        Report();
                    }
                    Note($"resolution={Screen.width}x{Screen.height} faults={photoFaults}");
                    if(!Fix){Finish();break;}
                    if(((TMPro.TMP_Text)Field(post,"_statsEmpty")).gameObject.activeSelf || string.IsNullOrEmpty(((TMPro.TMP_Text)Field(post,"_mvpNick")).text))
                        throw new Exception("Incomplete match");
                    var tabs=(IList)Field(post,"_maps");
                    var selection=AccessTools.Field(post,"_sel");
                    var visited=0;
                    for(int i=0;i<tabs.Count;i++){
                        if(!(bool)Field(tabs[i].GetType(),"Played",tabs[i]))continue;
                        selection.SetValue(null,i);
                        Call(post,"FillStats");
                        if(((TMPro.TMP_Text)Field(post,"_statsEmpty")).gameObject.activeSelf||(int)selection.GetValue(null)!=i)
                            throw new Exception("Could not switch to map "+i);
                        visited++;
                    }
                    selection.SetValue(null,-1);
                    Call(post,"FillStats");
                    Note("Map tabs visited "+visited);
                    Call(post,"Shut",false);
                    Next(1);break;
                case 6:
                    AccessTools.Method(Find("Nav"),"Player",new[]{typeof(DataPlayer)}).Invoke(null,new object[]{subject});
                    Next(3);break;
                case 7:
                    var target=Selected();
                    var img=(UnityEngine.UI.Image)Field(Find("PlayerMain"),"_photo");
                    if((target==null||!target.name.StartsWith("bONE22")||img?.sprite?.name!=target.name)&&Clock.Elapsed.TotalSeconds<92)return;
                    Note("portrait="+target?.name+" shown="+img?.sprite?.name);
                    ScreenCapture.CaptureScreenshot(Path.Combine(Output,"profile.png"));Next(1);break;
                case 8:
                    var displayed=(UnityEngine.UI.Image)Field(Find("PlayerMain"),"_photo");
                    if(displayed?.sprite==null||!displayed.sprite.name.StartsWith("bONE22"))throw new Exception("New shirt not shown");
                    Screen.SetResolution(1920,1080,false);Next(1);break;
                case 9:Next(.1);break;
                case 10:Next(.1);break;
                case 11:
                    CheckPriorities();
                    if(Environment.GetEnvironmentVariable("BONE22_FAULT")=="yes"){RankingDigest(true);Finish();break;}
                    MainWindows.Instance.SwitchWindows("inbox");Next(1);break;
                case 12:
                    Window("inbox");CheckInbox();MainWindows.Instance.SwitchWindows("scouting");Next(1);break;
                case 13:
                    Window("scouting");MainWindows.Instance.SwitchWindows("transfers");Next(1);break;
                case 14:
                    Window("transfers");MainWindows.Instance.SwitchWindows("bonefaceit");Next(3);break;
                case 15:
                    Window("bonefaceit");
                    var players=(Array)Field(Faceit,"leaderboard");
                    if(players.Length==0)throw new Exception("No ranking");
                    Shot("ranking");Next(.6);stage=101;break;
                case 101: NativeHit("mode1");Next(.4);break;
                case 102: NativeHit("mode2");Next(.4);break;
                case 103: NativeHit("mode0");Next(.4);break;
                case 104: NativeHit("profile0");Next(1.7);break;
                case 105:
                    Note("Native matches="+((Array)Prop("log")).Length+" "+Prop("error"));
                    if(Prop("detail")==null||((Array)Prop("log")).Length==0)throw new Exception("No profile games");
                    Shot("faceit-profile");Next(.4);break;
                case 106:NativeHit("mode1");Next(.5);break;
                case 107:Shot("dossier");Next(.35);break;
                case 108:NativeHit("mode0");Next(.6);break;
                case 109:NativeHit("report0");Next(.8);break;
                case 110:
                    if((int)Prop("scoreRows")!=10||(int)Prop("scoreRounds")<1)throw new Exception("Scoreboard empty");
                    Shot("faceit-stats");Next(.5);break;
                case 111:NativeHit("round-0");Next(.4);break;
                case 112:
                    if((int)Prop("scoreRound")!=1)throw new Exception("Round");
                    NativeHit("close-score");Next(.4);break;
                case 113:NativeHit("profileBack");Next(.5);break;
                case 114:
                    if(Prop("detail")!=null||Prop("scoreSheet")!=null)throw new Exception("Profile still open");
                    Note("Native ranking + profile + dossier + 10 players + rounds + return OK");
                    Next(.2);stage=16;break;
                case 16:
                    Note("profile selected="+(Field(Faceit,"selected")!=null)+" request="+(Field(Faceit,"periodRequest")!=null));
                    Call(Faceit,"BackToRanking");Next(.3);break;
                case 17:
                    if(Field(Faceit,"periodRequest")!=null || Field(Faceit,"requestedView")!=null || (bool)Field(Faceit,"periodNeedsRender"))
                        throw new Exception("stale period after Back");
                    Note("FACEIT Back released period");MainWindows.Instance.SwitchWindows("home");Next(1);break;
                case 18:if(Field(Find("Bone.Faceit.Plugin"),"Current")!=null)throw new Exception("Native not released");Window("home");MoreMatches();Next(1);break;
                case 19:MainWindows.Instance.SwitchWindows("organization");Next(2);break;
                case 20:
                    Window("organization");
                    ScreenCapture.CaptureScreenshot(Path.Combine(Output,"club.png"));Next(.5);break;
                case 21:
                    Press("Изменить форму");Next(1);break;
                case 22:
                    Press("Сезон 2025");Next(2);break;
                case 23:
                    VerifyPreview("Spirit","25",4);
                    Note("Club button input OK");
                    ScreenCapture.CaptureScreenshot(Path.Combine(Output,"retro.png"));Next(.6);break;
                case 24:
                    Press("Применить к клубу");Next(.6);break;
                case 25:
                    string actual=Selected()?.name;
                    Note("Retro applied "+actual);
                    if(actual?.EndsWith("|25")!=true)throw new Exception("Apply did not reach portrait");
                    Call(Find("Bone22.ClubKits"),"Open");
                    Call(Find("Bone22.ClubKits"),"Choose","auto");Next(1);break;
                case 26:Call(Find("Bone22.ClubKits"),"Apply");Next(.7);break;
                case 27:
                    if(Selected()?.name?.EndsWith("|auto")!=true||!File.ReadAllText(Path.Combine(Output,"report.txt")).Contains("|25"))throw new Exception("Uniform choice not restored");
                    Note("Club choice + reset OK");
                    Call(Find("Nav"),"Team","Vitality");Next(1.5);break;
                case 28:
                    Call(Find("Bone22.ClubKits"),"Open");
                    Call(Find("Bone22.ClubKits"),"Choose","26");Next(2);break;
                case 29:
                    VerifyPreview("Vitality","26",5);
                    ScreenCapture.CaptureScreenshot(Path.Combine(Output,"vitality.png"));Next(.5);break;
                case 30:Press("Отмена");Next(.5);break;
                case 31:
                    if(((GameObject)Field(Find("Bone22.ClubKits"),"modal")).activeSelf)throw new Exception("Cancel failed");
                    Finish();break;
            }
        }catch(Exception e){Note("FAIL "+stage+" "+e);stage=-1;Application.Quit();}
    }
    static void Finish(){
        if(Fix)Note($"SquadMoves weekly={checks} engineNull={notReady} availableAtEnd={ContractEngine.Instance!=null}");
        if(Fix && (notReady!=0 || checks==0))throw new Exception("Premature or skipped weekly check");
        Note("DONE");stage=-1;Application.Quit();
    }
    static void CheckPriorities(){
        var type=Find("IamgriBetter.History.PlayerPortrait");
        var kits=Find("Bone22.Kits");
        bool Delegated()=>(bool)Call(kits,"Resolve",subject.Id,null);
        if(Delegated())throw new Exception("Fitted sprite not available");
        void Override(string dict,string key,string value){
            var prefs=(Dictionary<string,string>)Call(type,dict);
            bool had=prefs.TryGetValue(key,out var old);
            try{
                prefs[key]=value;
                if(!Delegated())throw new Exception("Unexpected automatic jersey "+dict);
            }finally{if(had)prefs[key]=old;else prefs.Remove(key);}
        }
        Override("Preferences",subject.Id+"|"+subject.TeamId,"SpiritBlue__195");
        Override("Originals",subject.Id+":custom","temporary-priority-test");
        if(Delegated())throw new Exception("Lost standard kit");
        Note("Priority manual + custom + restore OK");
        var optimizer=Find("IamgriBetter.History.CareerSpeedOptimizer");
        if(!(bool)Field(optimizer,"disabledDataOffers")||(int)Field(optimizer,"verifyDataOffers")!=0)
            throw new Exception("Unexpected negotiation index enabled");
        Note("Native negotiation check OK");
        var recovered=(Il2CppSystem.Collections.Generic.List<MapOverallRecord>)Call(Find("Bone22.MatchView"),"Recover",match,null);
        if(recovered==null||recovered.Count!=match.MapStatsIds.Count)throw new Exception("Archive not recovered");
        for(int i=0;i<recovered.Count;i++)if(recovered[i].Id!=match.MapStatsIds[i])throw new Exception("Wrong map identity");
        Note("Missing live list recovered "+recovered.Count);
    }
    static Type Faceit=>Find("IamgriBetter.History.FaceitScouting");
    static void CheckInbox(){
        var inbox=Find("IamgriBetter.History.InboxTaskRecovery");
        var focus=AccessTools.Field(inbox,"pendingFocusEmail");
        var shown=AccessTools.Field(inbox,"surfacedThisVisit");
        var old=focus.GetValue(null);
        var prior=shown.GetValue(null);
        var list=DataEmails.Emails;
        int count=list.Count;
        try{
            focus.SetValue(null,list[0]);
            Call(Find("Bone22.Career"),"CheckFocus");
            if(focus.GetValue(null)==null)throw new Exception("Live email lost");
            focus.SetValue(null,new DataEmail());
            shown.SetValue(null,true);
            Call(Find("Bone22.Career"),"CheckFocus");
            if(focus.GetValue(null)!=null || (bool)shown.GetValue(null) || count!=list.Count)throw new Exception("Orphan mail focus");
            Note("Inbox live + stale focus OK count="+count);
        }finally{focus.SetValue(null,old);shown.SetValue(null,prior);}
    }
    static void Window(string name)=>Note(name+" -> "+MainWindows.Instance._currentWindow?.gameObject.name);
    static void MoreMatches(){
        var history=DataBase<PlayerStatsDatabase,EntityStats>.Get(subject.Id).OverAll._matchHistory;
        int checkedGames=0,maps=0;
        for(int k=history.Count-1;k>=0&&checkedGames<12;k--){
            var m=ChunkedStorage<MatchStorage,DataMatch>.Get(history[k]);
            if(m==null||!m.IsMatchOver||m.MapStatsIds==null||m.MapStatsIds.Count==0)continue;
            Call(post,"Load",m);
            int played=0;
            foreach(var map in (IList)Field(post,"_maps")){
                if(!(bool)Field(map.GetType(),"Played",map))continue;
                var sides=(Array)Field(map.GetType(),"Players",map);
                if(((IDictionary)sides.GetValue(0)).Count==0||((IDictionary)sides.GetValue(1)).Count==0)
                    throw new Exception("missing team on "+m.Id);
                played++;
            }
            if(played!=m.MapStatsIds.Count)throw new Exception("Missing maps "+m.Id);
            maps+=played;checkedGames++;
        }
        Note("Archive series="+checkedGames+" maps="+maps);
    }
}
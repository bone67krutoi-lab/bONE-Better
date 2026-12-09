using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IamgriBetter.History;
internal static class ProfileEnhancements
{
    private static readonly Harmony patches=new("local.iamgri.better.history");
    private static EmSkinUi ui;
    private static List<HistoricalMajor> events;
    private static Dictionary<string,string[]> identities;
    private static ILookup<string,HistoricalMajor> byPlayer,byTeam;
    private static Dictionary<string,HistoricalMajor> byEvent;
    private static ILookup<int,HistoricalMajor> byYear;
    private static HashSet<string> teamNames;

    private static float deferImport;
    private static int nextPlayer,nextTeam;
    private static IntPtr playerDb,teamDb;
    private static string career="";
    private static readonly Dictionary<string,(IntPtr Stats,string Slot,long Start,int Count)> importedPlayers=new();
    private static GameObject header,badges;
    private static TMP_Text winsText,mvpText;
    private static GameObject winBadge,mvpBadge;
    private static GameObject faceitBadge;
    private static string faceitPlayerId;
    internal static void Tick()
    {
        var core=BetterPlugin.ActiveCore(); if(core==null) return;
        if(ui==null || ui.Core!=core)
        {
            pendingUi.Clear();patches.UnpatchSelf(); ui=new(core); career="";
            try {
            LoadHistory();
            AttachFeature("development watch telemetry",()=>WatchTelemetryGuard.Attach(ui,patches));
            AttachFeature("market performance",()=>MarketPerformance.Attach(ui,patches));
            AttachFeature("daily AI pool",()=>DayPerformance.Attach(ui,patches));
            AttachFeature("AI transfer calculations",()=>TransferCalculationCache.Attach(ui,patches));
            AttachFeature("AI transfer scheduling",()=>AiTransferSchedule.Attach(patches));
            AttachFeature("batch day pacing",()=>BatchDayPace.Attach(ui,patches));
            AttachFeature("day hang diagnostics",()=>DayHangDiagnostics.Attach(ui,patches));
            AttachFeature("career speed optimization",()=>CareerSpeedOptimizer.Attach(ui,patches));
            AttachFeature("November VRS",()=>StartupRatings.Attach(ui,patches));
            AttachFeature("zero VRS recovery",()=>VrsZeroRecovery.Attach(ui,patches));
            AttachFeature("VRS database updater",()=>VrsDatabaseRefresh.Attach(ui,patches));
            AttachFeature("qualifier results",()=>QualifierResults.Attach(ui,patches));
            AttachFeature("qualifier scheduling",()=>QualifierSchedule.Attach(ui,patches));
            AttachFeature("Singapore invites",()=>SingaporeInvites.Attach(ui,patches));

            AttachFeature("sticker mail save recovery",()=>StickerSaveRecovery.Attach(ui,patches));
            AttachFeature("major bonus eligibility",()=>MajorBonusEligibility.Attach(ui,patches));
            AttachFeature("tournament roster",()=>TournamentRoster.Attach(patches));
            AttachFeature("tournament roster and transfer locks",()=>TournamentLocks.Attach(ui,patches));
            AttachFeature("tournament stand-in menu",()=>TournamentStandInMenu.Attach(ui,patches));
            AttachFeature("tournament bulletins",()=>TournamentBulletins.Attach(ui,patches));
            AttachFeature("invitation current-year calendar",()=>InvitationCalendarRecovery.Attach(ui,patches));
            AttachFeature("manager dialogs",()=>ManagerDialog.Attach(ui,patches));
            AttachFeature("manager portrait",()=>SkinLayout.AttachPortrait(ui,patches));
            AttachFeature("scouting filter strip",()=>SkinLayout.AttachScouting(ui,patches));
            AttachFeature("career click routing",()=>CareerClicks.Attach(ui,patches));
            AttachFeature("career control compatibility",()=>CareerControlCompatibility.Attach(ui,patches));
            AttachFeature("tournament tabs",()=>TournamentTabs.Attach(ui,patches));
            AttachFeature("bracket list recovery",()=>BracketListRecovery.Attach(ui,patches));
            AttachFeature("major playoffs",()=>MajorPlayoffIntegrity.Attach(ui,patches));
            AttachFeature("career settings",()=>RealisticCareer.Attach(ui,patches));
            AttachFeature("contract transfer period",()=>ContractTransferPeriod.Attach(ui,patches));
            AttachFeature("database squads",()=>DatabaseSquads.Attach(ui,patches));
            QueueUi("profile header",()=>{
                
                patches.Patch(AccessTools.Method(ui.Type("PlayerMain"),"FillHeader"),postfix:new HarmonyMethod(typeof(ProfileEnhancements),nameof(ProfileFilled)));
                patches.Patch(AccessTools.Method(ui.Type("PlayerMain"),"Layout"),postfix:new HarmonyMethod(typeof(ProfileEnhancements),nameof(LayoutBadges)));
            });
            QueueUi("profile recovery",()=>ProfileRecovery.Attach(ui));
            AttachFeature("inventory shop",()=>InventoryShop.Attach(ui,patches));
            AttachFeature("FACEIT scouting",()=>FaceitScouting.Attach(ui,patches));
            AttachFeature("player development",()=>PlayerDevelopmentFix.Attach(ui,patches));
            AttachFeature("empty player statistics",()=>EmptyStatisticsRecovery.Attach(ui,patches));
            QueueUi("scout memory safety",()=>ScoutMemorySafety.Attach(ui,patches));
            QueueUi("icon recovery",()=>IconRecovery.Attach(ui,patches));
            AttachFeature("flag recovery",()=>FlagRecovery.Attach(ui,patches));
            QueueUi("trophy artwork",()=>TrophyArtwork.Attach(ui));
            AttachFeature("major artwork",()=>MajorArtwork.Attach());
            QueueUi("historical display",()=>HistoricalDisplay.Attach(ui));
            AttachFeature("historical Top20",()=>HistoricalTop20.Attach(ui,patches));
            AttachFeature("deferred core buyout",()=>CoreBuyoutRecovery.Attach(ui,patches));
            AttachFeature("core invitation transfer",()=>CoreInvitationTransfer.Attach(ui,patches));
            QueueUi("club trophy strip",()=>ClubStripRecovery.Attach(ui,patches));
            AttachFeature("major MVP",()=>MajorMvp.Attach(ui,patches));
            AttachFeature("player tournament earnings",()=>TournamentEarnings.Attach(ui,patches));
            AttachFeature("role awards",()=>RoleAwards.Attach(ui,patches));
            AttachFeature("prospects",()=>TalentReports.Attach(ui,patches));
            AttachFeature("roster captain and club closures",()=>RosterStability.Attach(ui,patches));
            AttachFeature("safe autosave",()=>SaveCheckpoint.Attach(ui,patches));
            AttachFeature("retired staff portrait checks",()=>RetirementPhotoCheck.Attach(ui,patches));
            AttachFeature("AI transfers",()=>patches.Patch(AccessTools.Method(ui.Type("Ladder"),"CandStop"),postfix:new HarmonyMethod(typeof(ProfileEnhancements),nameof(TransferPolicy))));
            AttachFeature("hidden page discovery",()=>HiddenPages.Attach(ui,patches));
            QueueUi("player stickers",()=>PlayerStickers.Attach(ui,patches));
            AttachFeature("coach trophies",()=>CoachTrophies.Attach(ui,patches,events));
            AttachFeature("career presentation",()=>CareerPresentation.Attach(ui,patches));
            QueueUi("player portrait",()=>PlayerPortrait.Attach(ui,patches));
            AttachFeature("club identity",()=>ClubIdentity.Attach(ui,patches));
            AttachFeature("academy mail",()=>AcademyMail.Attach(ui,patches));
            QueueUi("tournament invitation mail",()=>TournamentInvitationMail.Attach(ui,patches));
            QueueUi("inbox task recovery",()=>InboxTaskRecovery.Attach(ui,patches));
            QueueUi("academy conversations",()=>AcademyReplies.Attach(patches));
            AttachFeature("GTA release leave",()=>GameReleaseLeave.Attach(patches));
            AttachFeature("tester player identity",()=>TesterPlayers.Attach(ui,patches));
            AttachFeature("academy staff",()=>AcademyStaff.Attach(ui,patches));
            AttachFeature("report and 2026 calendar consistency",()=>ReportConsistency.Attach(ui,patches));
            AttachFeature("season statistics recovery",()=>SeasonStatisticsRecovery.Attach(ui,patches));
            CalendarFiles.Report(ui);
            QueueUi("club artwork",()=>ClubArtwork.Attach(ui));
            QueueUi("historical navigation",()=>{
                patches.Patch(AccessTools.Method(ui.Type("Nav"),"Tournament",new[]{typeof(string)}),prefix:new HarmonyMethod(typeof(ProfileEnhancements),nameof(HistoricalNavigation)));
                patches.Patch(AccessTools.Method(ui.Type("Nav"),"Tournament",new[]{typeof(DataTournament)}),prefix:new HarmonyMethod(typeof(ProfileEnhancements),nameof(HistoricalMetadata)));
            });
            BetterPlugin.Instance.Log.LogInfo("[Better/History] Historical champions through 2026-11-17; 2026 awards limited to events before the career start.");
            } catch { patches.UnpatchSelf(); ui=null; throw; }
        }
        if(ui != null) TesterPlayers.Tick(ui);
        if(GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot) || GlobalValues.CurrentDate.Year<2026) return;
        BatchDayPace.FinishPresentation();
        // Background simulation owns the career data until the day completes.
        if(BatchDayPace.Running || CalendarController.IsDayBeingComputed || CalendarController.Instance?.IsDayInProgress==true)return;
        StartupRatings.Tick();
        CareerOptions.Tick(ui);
        bool viewingPlayer=string.Equals(MainWindows.Instance?._currentWindowName,"player",StringComparison.OrdinalIgnoreCase);
        TalentReports.Tick();
        AcademyReplies.Tick();
        GameReleaseLeave.Tick();
        ReportConsistency.Tick();
        CoreBuyoutRecovery.Tick();
        MajorArtwork.Tick();
        ProfileRecovery.Tick();
        if(viewingPlayer || Time.unscaledTime<deferImport)return;
        string current=SlotController.CurrentSlot+"|"+GlobalValues.TeamId;
        var players=DataBase<DataPlayers,DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
        var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        if(players==null || teams==null)return;
        if(career!=current || playerDb!=players.Pointer || teamDb!=teams.Pointer){
            importedPlayers.Clear();career=current;playerDb=players.Pointer;teamDb=teams.Pointer;nextPlayer=nextTeam=0;deferImport=Time.unscaledTime+4;
            return;
        }
        if(nextPlayer>=players.Count && nextTeam>=teams.Count){
            deferImport=Time.unscaledTime+4;
            return;
        }
        var budget=System.Diagnostics.Stopwatch.StartNew();
        int imported=0;
        for(int scanned=0;scanned<30 && imported<4 && nextPlayer<players.Count && budget.Elapsed.TotalMilliseconds<2;scanned++){
            var player=players[nextPlayer++];
            if(EligiblePlayer(player)){ImportEligible(player);imported++;}
        }
        if(nextTeam<teams.Count && (budget.Elapsed.TotalMilliseconds<2 || nextPlayer>=players.Count))ImportTeam(teams[nextTeam++]);
    }
    static void TransferPolicy(DataPlayer p,DataTeam from,DataTeam club,ref string __result){
        if(__result!=null || p==null || club==null || club.Id==GlobalValues.TeamId)return;
        if(from!=null && from.Id!=GlobalValues.TeamId && from.PrevRank>0 && from.PrevRank<=10 && club.PrevRank>from.PrevRank+15 && p.Rating>=16){
            var starters=from.GetMainSquadPlayers();
            string id=p.Id;
            for(int i=0,n=starters?.Count??0;i<n;i++)
                if(starters[i]?.Id==id){__result="established starter";return;}
        }
        if(club.PrevRank<=0 || club.PrevRank>10)return;
        var five=club.GetMainSquadPlayers();
        int count=five?.Count??0;
        if(count<5)return;
        var role=p.MainRole;
        var threshold=p.Rating+3;
        for(int i=0;i<count;i++){
            var starter=five[i];
            if(starter!=null && starter.MainRole==role && starter.Rating>=threshold){__result="role already covered";return;}
        }
    }
    static void LoadHistory(){
        if(identities!=null)return;
        events=HistoryRules.ParseEvents(Resource("historical_majors.csv"));
        events.AddRange(HistoryRules.ParseEvents(Resource("historical_tier1.csv"),0));
        events.AddRange(HistoryRules.ParseEvents(Resource("historical_notable.csv"),1));
        events.AddRange(HistoryRules.ParseEvents(Resource("historical_grandslams.csv"),0));
        byPlayer=events.Where(e=>HistoryRules.PlayerEventAllowed(e.Name))
            .SelectMany(e=>e.Players.Append(e.Mvp).Where(n=>!string.IsNullOrEmpty(n)).Distinct().Select(n=>(n,e)))
            .ToLookup(pair=>pair.n,pair=>pair.e);
        byTeam=events.Where(e=>!HistoryRules.IsRmr(e.Name)).ToLookup(e=>e.Team);
        teamNames=events.Select(e=>e.Team).ToHashSet(StringComparer.Ordinal);
        byYear=events.ToLookup(e=>e.Date.Year);
        byEvent=events.GroupBy(HistoryRules.Id).ToDictionary(g=>g.Key,g=>g.First());
        identities=HistoryRules.ParseIdentities(Resource("historical_identities.csv"));
    }
    private static readonly Queue<Action> pendingUi=new();
    private static void QueueUi(string name,Action attach)=>pendingUi.Enqueue(()=>AttachFeature(name,attach));
    internal static void AttachNext(){if(pendingUi.Count>0 && BetterPlugin.ActiveCore()==ui?.Core)pendingUi.Dequeue()();}
    private static void AttachFeature(string name,Action attach) => FeatureAttachment.Run(name,attach,message=>BetterPlugin.Instance.Log.LogWarning(message));
    private static bool HistoricalNavigation(string __0) => __0?.StartsWith("better-role:",StringComparison.Ordinal)!=true && !HistoryRules.IsHistorical(__0);
    private static bool HistoricalMetadata(DataTournament __0) => __0==null || !HistoryRules.IsHistorical(__0.Id);
    private static string Resource(string name)
    {
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("IamgriBetter."+name) ?? throw new InvalidDataException(name);
        using var reader=new StreamReader(stream); return reader.ReadToEnd();
    }
    private static bool EligiblePlayer(DataPlayer p) => p!=null && p.BirthDate.Year<=2009 && HistoryRules.MatchesIdentity(p.Nick,p.Surname,identities);
    internal static IEnumerable<HistoricalMajor> PastTeamWins(DataPlayer player,DateTime start)
    {
        if(!EligiblePlayer(player)) return Array.Empty<HistoricalMajor>();
        string nick=HistoryRules.Nick(player.Nick);
        return byPlayer[nick].Where(e=>e.Date<start && e.Team.Length>0 && e.Players.Contains(nick));
    }
    internal static void Import(DataPlayer p)
    {
        if(!EligiblePlayer(p) || GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot) || GlobalValues.CurrentDate.Year<2026) return;
        ImportEligible(p);
    }
    private static void ImportEligible(DataPlayer p)
    {
        var stats=DataBase<PlayerStatsDatabase,EntityStats>.Get(p.Id);
        if(stats==null) { stats=new EntityStats(p.Id); DataBase<PlayerStatsDatabase,EntityStats>.Add(stats); }
        var key=(stats.Pointer,SlotController.CurrentSlot,GlobalValues.StartGameDate.Ticks,stats._careerHonours?.Count??0);
        if(importedPlayers.TryGetValue(p.Id,out var prior) && prior==key)return;
        bool playerRemoved=false;
        if(stats._careerHonours!=null) for(int i=stats._careerHonours.Count-1;i>=0;i--)
        {
            var h=stats._careerHonours[i];
            if(h!=null && HistoryRules.IsHistorical(h.TournamentId) && !HistoryRules.PlayerEventAllowed(h.TournamentName)) { stats._careerHonours.RemoveAt(i); playerRemoved=true; }
        }
        if(playerRemoved) HistoricalDisplay.PlayerChanged(p.Id);
        string nick=HistoryRules.Nick(p.Nick); int added=0;
        var start=new DateTime(GlobalValues.StartGameDate.Ticks);var today=new DateTime(GlobalValues.CurrentDate.Ticks);
        var existingHonours=new HonourIndex(stats);
        foreach(var e in byPlayer[nick].Where(e=>HistoryRules.Available(e,start,today)))
        {
            var existing=existingHonours.Find(e);
            bool won=e.Players.Contains(nick);
            if(existing!=null) { if(won) existing.Place=1; if(e.Mvp==nick) existing.IsMvp=true; continue; }
            var metadata=new DataTournament{Id=HistoryRules.Id(e),Name=e.Name,LogoKey=e.Logo,Tier=(TournamentType)e.Tier,DateEnd=new Il2CppSystem.DateTime(e.Date.Ticks)};
            // All MVP recipients outside the winning roster in this catalog were runners-up.
            stats.RecordCareerHonour(metadata,won?1:2,e.Mvp==nick); existingHonours.Sync();added++;
        }

        importedPlayers[p.Id]=(key.Pointer,key.CurrentSlot,key.Ticks,stats._careerHonours?.Count??0);
        if(added>0) HistoricalDisplay.PlayerChanged(p.Id);
    }
    internal static void ImportTeam(DataTeam t)
    {
        if(t==null || GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot) || GlobalValues.CurrentDate.Year<2026) return;
        string key=HistoryRules.ResolveTeam(t.Id,t.Name,t.Nick,teamNames);
        var start=new DateTime(GlobalValues.StartGameDate.Ticks);var today=new DateTime(GlobalValues.CurrentDate.Ticks);
        var titles=byTeam[key].Where(e=>HistoryRules.Available(e,start,today)).ToArray(); if(titles.Length==0) return;
        var stats=DataBase<TeamStatsDatabase,EntityStats>.Get(t.Id);
        if(stats==null) { stats=new EntityStats(t.Id); DataBase<TeamStatsDatabase,EntityStats>.Add(stats); }
        int added=0;
        bool removed=false;
        if(stats._careerHonours!=null) for(int i=stats._careerHonours.Count-1;i>=0;i--)
        {
            var h=stats._careerHonours[i];
            if(h!=null && HistoryRules.IsHistorical(h.TournamentId) && HistoryRules.IsRmr(h.TournamentName)) { stats._careerHonours.RemoveAt(i); removed=true; }
        }
        var existingHonours=new HonourIndex(stats);
        foreach(var e in titles)
        {
            var existing=existingHonours.Find(e);
            if(existing!=null) { existing.Place=1; continue; }
            stats.RecordCareerHonour(new DataTournament{Id=HistoryRules.Id(e),Name=e.Name,LogoKey=e.Logo,Tier=(TournamentType)e.Tier,DateEnd=new Il2CppSystem.DateTime(e.Date.Ticks)},1,false); existingHonours.Sync();added++;
        }
        if(added>0) {
            BetterPlugin.Instance.Log.LogInfo("[Better/History] Team ["+t.Id+"] name='"+t.Name+"' nick='"+t.Nick+"' matched="+key+": imported "+added+" historical trophies.");
        }
        if(added>0 || removed) HistoricalDisplay.TeamChanged(t.Id);
    }
    internal static HistoricalMajor FindEvent(CareerHonour h)
    {
        var id=h.TournamentId;int tier=(int)h.Tier;
        var exact=FindEvent(id);if(exact!=null && exact.Tier==tier)return exact;
        int year=h.Year;var name=h.TournamentName;
        return byYear[year].FirstOrDefault(e=>e.Tier==tier && HistoryRules.SameEvent(e,id,name,year));
    }
    internal static HistoricalMajor FindEvent(string id) => id!=null && byEvent.TryGetValue(id,out var e)?e:null;
    internal static HistoricalMajor FindDisplayEvent(string id,string name,int eventYear=0)
    {
        var exact=FindEvent(id); if(exact!=null) return exact;
        var year=System.Text.RegularExpressions.Regex.Match(name??"",@"(?:19|20)\d{2}");
        int y=eventYear>0?eventYear:year.Success?int.Parse(year.Value):0;
        return y>0?byYear[y].FirstOrDefault(e=>HistoryRules.SameEvent(e,id,name,y)):null;
    }
    private static void BeforeCups(DataPlayer __0) { try { Import(__0); } catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/History] "+e.Message); } }
    private static void ProfileFilled(DataPlayer __0)
    {
        try
        {
            Import(__0); EnsureBadges(); if(badges==null || __0==null) return;
            var money=header.transform.Find("BetterPrizeMoney")?.GetComponent<TMP_Text>() ?? ui.Text(header,"BetterPrizeMoney","",12,false,ui.Colour("SoftText"),TextAlignmentOptions.MidlineRight);
            var hw=header.GetComponent<RectTransform>().rect.width;
            ui.Place(money,hw-230,203,210,22);money.text=ModLocale.Pick("Призовые: $","Prize money: $")+__0.CareerEarnings.ToString("N0",ModLocale.Culture);
            var stats=DataBase<PlayerStatsDatabase,EntityStats>.Get(__0.Id);
            var winners=new HashSet<string>(); var mvps=new HashSet<string>();
            if(stats?._careerHonours!=null) foreach(var h in stats._careerHonours)
            {
                if(h==null || (int)h.Tier!=2) continue;
                string key=h.TournamentId;
                var historical=FindEvent(h);
                if(historical!=null) key=historical.Id;
                if(string.IsNullOrEmpty(key)) key=h.Year+":"+HistoryRules.Normalize(h.TournamentName);
                if(h.Place==1) winners.Add(key);
                if(h.IsMvp) mvps.Add(key);
            }
            winBadge.SetActive(winners.Count>0); mvpBadge.SetActive(mvps.Count>0);
            faceitPlayerId = __0.Retired ? null : __0.Id;
            faceitBadge.SetActive(!string.IsNullOrEmpty(faceitPlayerId));
            ui.SetText(winsText,$"<b>{winners.Count}</b> × Major winner",uint.MaxValue);
            ui.SetText(mvpText,$"<b>{mvps.Count}</b> × Major MVP",uint.MaxValue);
            LayoutBadges();
        }
        catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/History] Profile: "+e.Message); }
    }
    private static void EnsureBadges()
    {
        var current=ui.Static("PlayerMain","_header") as GameObject;
        if(current==null) return;
        if(header!=null && header.Pointer==current.Pointer && badges!=null) return;
        if(badges!=null) UnityEngine.Object.Destroy(badges);
        header=current; badges=ui.New("BetterMajorHonours",header.transform);
        winBadge=Badge("MajorWinner",0xD9B15FFF,out winsText);
        mvpBadge=Badge("MajorMVP",0xACB8C8FF,out mvpText);
        faceitBadge = ui.New("PlayerFaceit", badges.transform);
        var fill = ui.Dress(faceitBadge, 0x402821F2u, 0xF57C4FA0u, 7f);
        fill.raycastTarget = true;
        var icon = ui.New("Logo", faceitBadge.transform).AddComponent<Image>();
        icon.sprite = FaceitScouting.BrandIcon();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        ui.Place(icon.gameObject, 9, 3, 18, 18);
        var label = ui.Text(faceitBadge, "Label", "FACEIT", 12, true, uint.MaxValue, TextAlignmentOptions.MidlineLeft);
        label.raycastTarget = false;
        ui.Inset(label.gameObject, 33, 6, 0, 0);
        var button = faceitBadge.AddComponent<Button>();
        button.targetGraphic = fill;
        button.onClick.AddListener(Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(
            (Action)(() => FaceitScouting.OpenPlayerProfile(faceitPlayerId))));
    }
    private static GameObject Badge(string name,uint colour,out TMP_Text label)
    {
        var go=ui.New(name,badges.transform);
        uint fill=name=="MajorWinner"?0x665026FFu:0x414B5AFFu;
        ui.Dress(go,fill,(colour & 0xFFFFFF00u)|0xA0u,7f).raycastTarget=false;
        var stripe=ui.New("Accent",go.transform); ui.Place(stripe,4,5,2,12); ui.Dress(stripe,colour,0u,1f).raycastTarget=false;
        label=ui.Text(go,"Label","",12f,false,uint.MaxValue,TextAlignmentOptions.MidlineLeft);
        label.enableWordWrapping=false; ui.Inset(label.gameObject,13,7,0,0); return go;
    }
    private static void LayoutBadges() { try { PlaceBadges(); } catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/History] Badge layout: "+e.Message); } }
    private static void PlaceBadges()
    {
        if(header==null || badges==null) return;
        float headerWidth=header.GetComponent<RectTransform>().rect.width;
        var layout=BadgeLayout.For(headerWidth);
        bool visible=winBadge.activeSelf || mvpBadge.activeSelf || faceitBadge.activeSelf;
        float nameWidth=visible?layout.NameWidth:Math.Max(200,headerWidth-210);
        foreach(string field in new[]{"_full","_name"})
        {
            var text=ui.Static("PlayerMain",field) as TMP_Text;
            if(text==null) continue;
            ui.Place(text,190,field=="_full"?16:34,nameWidth,field=="_full"?20:40);
            text.overflowMode=TextOverflowModes.Ellipsis;
        }
        ui.Place(badges,layout.X,18,layout.Width,54);
        ui.Place(winBadge,0,0,layout.Width,24);
        ui.Place(mvpBadge,0,winBadge.activeSelf?30:0,layout.Width,24);
        int honours = (winBadge.activeSelf ? 1 : 0) + (mvpBadge.activeSelf ? 1 : 0);
        ui.Place(faceitBadge,0,30*honours,layout.Width,24);
    }
}













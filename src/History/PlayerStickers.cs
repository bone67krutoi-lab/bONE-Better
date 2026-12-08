using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using Il2CppInterop.Runtime;
using Issue=IamgriBetter.History.PlayerAutographs.Issue;

namespace IamgriBetter.History;
internal static class PlayerStickers
{
    private static EmSkinUi ui;
    private static GameObject tabs, tab, line, panel, gallery, modal;
    private static RectTransform galleryViewport;
    private static RectTransform galleryContent;
    private static bool rangeDirty;
    private static int nextVisible, lastVisible = -1;
    private static readonly HashSet<int> builtEditions = new();
    private static float editionPitch, rowWidth, tileSide;
    private static int lastRowFrame = -1;
    private static TMP_Text label, title, subtitle, modalSales, modalCounter;
    private static StickerView large;
    private static readonly List<IntPtr> tabClicks=new(), galleryClicks=new(), modalClicks=new();
    private static readonly List<GameObject> hidden=new();
    private static (float X,float Y,float W,float H) tabLayout;
    private static string player, requested;
    private static bool layoutDirty, retained, pendingDetails;
    private sealed record EventInfo(string Logo,string[] Values,string WinnerId,bool CanOpen);
    private static readonly Dictionary<Issue,EventInfo> detailsCache=new();
    private static readonly string[] factNamesRu={"Где","Даты","Призовой фонд","Команды","Победитель","Место команды"};
    private static readonly string[] factNamesEn={"Location","Dates","Prize pool","Teams","Winner","Team finish"};
    private static string[] FactNames()=>ModLocale.Russian?factNamesRu:factNamesEn;
    private static readonly TMP_Text[] factValues=new TMP_Text[6];
    private static GameObject eventLogo;
    private static TMP_Text eventTitle;
    private static int edition, queuedInspect=-1;
    private static int previewEdition = -1, previewGrade = -1;
    private static (int Edition, int Grade)? queuedPreview;
    private static StickerDetails detail;
    private static StickerPortrait portrait;
    private static float nextPortraitCheck;
    private static List<Issue> issues;
    private static readonly Dictionary<string,List<Issue>> catalog=new(StringComparer.Ordinal);
    private static readonly Dictionary<string,string> knownClubs=new(StringComparer.Ordinal);
    private static (IntPtr Db,string Slot,long Day) catalogKey;
    private static bool catalogReady;
    private static IEnumerator<int> search;
    private static readonly string[] gradesRu={"Бумажная","Блестящая","Голо","Золотая"};
    private static readonly string[] gradesEn={"Paper","Glitter","Holo","Gold"};
    private static string[] Grades()=>ModLocale.Russian?gradesRu:gradesEn;
    private static System.Globalization.CultureInfo LocaleCulture=>ModLocale.Culture;

    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        ResetCatalog();
        HarmonyMethod Hook(string method)=>new(typeof(PlayerStickers),method);
        patches.Patch(AccessTools.Method(ui.Type("PlayerFrame"),"Paint"),postfix:Hook(nameof(Paint)));
        patches.Patch(AccessTools.Method(ui.Type("PlayerFrame"),"OnTab"),prefix:Hook(nameof(Close)));
        patches.Patch(AccessTools.Method(ui.Type("PlayerFrame"),"Teardown"),prefix:Hook(nameof(Clear)));
        patches.Patch(AccessTools.Method(typeof(MainWindows),"SwitchWindows",new[]{typeof(string)}),prefix:Hook(nameof(Close)));
    }
    internal static void Close()
    {
        if (InventoryShop.PlayerInventoryOpen) layoutDirty = true;
        InventoryShop.ClosePlayerInventory();
        if (inventoryLine != null) inventoryLine.SetActive(false);
        if(player!=null)layoutDirty=true;
        CloseModal();
        requested=player=null;
        queuedInspect=-1;
        queuedPreview=null;
        previewEdition=previewGrade=-1;
        detail?.ReleaseText();
        detail=null;
        portrait=null;
        if(line!=null)line.SetActive(false);
        foreach(var go in hidden)if(go!=null)go.SetActive(true);
        hidden.Clear();
        ui.Forget(galleryClicks);
        if(panel!=null){
            panel.SetActive(false);
            if(retained)StickerArt.Release(panel);
            UnityEngine.Object.Destroy(panel);
        }
        retained=false;panel=gallery=null;issues=null;detailsCache.Clear();
        galleryContent=galleryViewport=null;
        rangeDirty=false;
        lastVisible=-1;
        builtEditions.Clear();
    }
    private static void Clear(){
        Close();ui.Forget(tabClicks);
        if(tab!=null)UnityEngine.Object.Destroy(tab);
        if(inventoryTab!=null)UnityEngine.Object.Destroy(inventoryTab);
        inventoryTab=inventoryLine=null;
        inventoryLabel=null;
        InventoryShop.ClosePlayerInventory();
        tabs=tab=line=null;label=null;
    }
    private static void ResetCatalog(){
        search?.Dispose();search=null;catalog.Clear();knownClubs.Clear();catalogReady=false;catalogKey=default;
    }
    private static void Paint(GameObject ____tabs,int ____frame)
    {
        try{PaintFrame(____tabs,____frame);}
        catch(Exception ex){
            Close();
            BetterPlugin.Instance.Log.LogWarning("[Better/Stickers] "+ex);
        }
    }
    private static GameObject inventoryTab, inventoryLine;
    private static TMP_Text inventoryLabel;
    private static float inventoryTabWidth;
    private static void PaintFrame(GameObject host,int frame)
    {
        if(host==null)return;
        bool fresh=tabs!=host || tab==null;
        if(fresh){
            Clear();tabLayout=default;tabs=host;tab=ui.New("PlayerStickerTab",tabs.transform);
            ui.Call("UiKit","AddImage",tab,null,0u);
            label=(TMP_Text)ui.Call("UiKit","AddText",ui.New("T",tab.transform),ModLocale.Pick("Наклейки","Stickers"),16f,true,TextAlignmentOptions.Left,uint.MaxValue);
            ui.Call("Fonts","ExemptSize",label,true);
            ui.Inset(label.gameObject,0,0,0,0);
            line=ui.New("Line",tab.transform);
            ((Image)ui.Call("UiKit","AddImage",line,null,ui.Accent)).raycastTarget=false;
            line.SetActive(false);
            var btn=tab.AddComponent<Button>();btn.transition=Selectable.Transition.None;
            Action open=()=>{
                var id=(ui.Call("PlayerMain","Player") as DataPlayer)?.Id;
                Close();
                requested=id;
            };
            ui.Call("UiClicks","OnClick",btn,open);CareerClicks.Bind(btn,open);tabClicks.Add(btn.Pointer);
            inventoryTab=ui.New("PlayerInventoryTab",host.transform);
            ui.Call("UiKit","AddImage",inventoryTab,null,0u);
            inventoryLabel=ui.Text(inventoryTab,"T",TournamentBulletins.Russian ? "Инвентарь" : "Inventory",16,false,ui.Colour("SoftText"));
            ui.Call("Fonts","ExemptSize",inventoryLabel,true);
            inventoryLabel.raycastTarget=false;
            ui.Inset(inventoryLabel.gameObject,0,0,0,0);
            inventoryLine=ui.New("Line",inventoryTab.transform);
            ((Image)ui.Call("UiKit","AddImage",inventoryLine,null,ui.Accent)).raycastTarget=false;
            inventoryLine.SetActive(false);
            var inventoryButton=inventoryTab.AddComponent<Button>();
            Action openInventory=()=>{
                Close();
                var p=ui.Call("PlayerMain","Player") as DataPlayer;
                var page=(Transform)ui.Static("PlayerFrame","_page");
                if(p==null || page==null)return;
                HideProfileContent(page);
                var strip=host.GetComponent<RectTransform>();
                InventoryShop.OpenPlayerInventory(p,page,-strip.anchoredPosition.y+strip.sizeDelta.y+10);
                layoutDirty=true;
                host.transform.SetAsLastSibling();
            };
            ui.Call("UiClicks","OnClick",inventoryButton,openInventory);
            CareerClicks.Bind(inventoryButton,openInventory);
            tabClicks.Add(inventoryButton.Pointer);
        }
        if(InventoryShop.PlayerInventoryOpen)
        {
            foreach(var nativeLine in (GameObject[])ui.Static("PlayerFrame","_line"))
                if(nativeLine!=null && nativeLine.activeSelf)nativeLine.SetActive(false);
            if(!inventoryLine.activeSelf)inventoryLine.SetActive(true);
        }
        bool checkLayout=fresh || layoutDirty || frame%30==0;
        if(!checkLayout && requested==null && queuedInspect<0 && queuedPreview==null &&
            !pendingDetails && (player==null || issues!=null))
        {
            PollPortrait();
            DrawVisibleEdition();
            return;
        }
        if (InventoryShop.PlayerInventoryOpen)
            InventoryShop.SyncPlayerInventory(ui.Call("PlayerMain","Player") as DataPlayer);
        bool verifyPlayer=player!=null || requested!=null;
        var framePlayer=verifyPlayer?ui.Call("PlayerMain","Player") as DataPlayer:null;
        if(player!=null && framePlayer?.Id!=player){Close();}
        if(requested!=null){
            bool valid=requested==framePlayer?.Id && requested!=player;
            requested=null;
            if(valid)Open(framePlayer);
        }
        if(checkLayout || layoutDirty){
            layoutDirty=false;
            var texts=(TMP_Text[])ui.Static("PlayerFrame","_txt");
            var reference=texts[2];
            var font=player==null?texts.FirstOrDefault(t=>t!=null && t.fontStyle==FontStyles.Normal)??reference:reference;
            if(label.font!=font.font)label.font=font.font;
            if(label.fontSharedMaterial!=font.fontSharedMaterial)label.fontSharedMaterial=font.fontSharedMaterial;
            if(label.fontSize!=reference.fontSize)label.fontSize=reference.fontSize;
            if(label.alignment!=reference.alignment)label.alignment=reference.alignment;
            if(label.margin!=reference.margin)label.margin=reference.margin;
            var style=player==null?FontStyles.Normal:FontStyles.Bold;
            if(label.fontStyle!=style)label.fontStyle=style;
            var tint=player==null?font.color:Color.white;
            if(label.color!=tint)label.color=tint;
            var buttons=(GameObject[])ui.Static("PlayerFrame","_go");
            var last=buttons.Last(g=>g!=null && g.activeSelf).GetComponent<RectTransform>();
            var rect=reference.rectTransform;
            var lr=label.rectTransform;
            if(lr.anchorMin!=rect.anchorMin)lr.anchorMin=rect.anchorMin;
            if(lr.anchorMax!=rect.anchorMax)lr.anchorMax=rect.anchorMax;
            if(lr.pivot!=rect.pivot)lr.pivot=rect.pivot;
            if(lr.offsetMin!=rect.offsetMin)lr.offsetMin=rect.offsetMin;
            if(lr.offsetMax!=rect.offsetMax)lr.offsetMax=rect.offsetMax;
            bool inventoryActive=InventoryShop.PlayerInventoryOpen;
            var inventoryFont=inventoryActive?reference:font;
            if(inventoryLabel.font!=inventoryFont.font)inventoryLabel.font=inventoryFont.font;
            if(inventoryLabel.fontSharedMaterial!=inventoryFont.fontSharedMaterial)inventoryLabel.fontSharedMaterial=inventoryFont.fontSharedMaterial;
            if(inventoryLabel.fontSize!=reference.fontSize)inventoryLabel.fontSize=reference.fontSize;
            if(inventoryLabel.alignment!=reference.alignment)inventoryLabel.alignment=reference.alignment;
            if(inventoryLabel.margin!=reference.margin)inventoryLabel.margin=reference.margin;
            var inventoryStyle=inventoryActive?FontStyles.Bold:FontStyles.Normal;
            if(inventoryLabel.fontStyle!=inventoryStyle)inventoryLabel.fontStyle=inventoryStyle;
            var inventoryTint=inventoryActive?Color.white:font.color;
            if(inventoryLabel.color!=inventoryTint)inventoryLabel.color=inventoryTint;
            var inventoryRect=inventoryLabel.rectTransform;
            if(inventoryRect.anchorMin!=rect.anchorMin)inventoryRect.anchorMin=rect.anchorMin;
            if(inventoryRect.anchorMax!=rect.anchorMax)inventoryRect.anchorMax=rect.anchorMax;
            if(inventoryRect.pivot!=rect.pivot)inventoryRect.pivot=rect.pivot;
            if(inventoryRect.offsetMin!=rect.offsetMin)inventoryRect.offsetMin=rect.offsetMin;
            if(inventoryRect.offsetMax!=rect.offsetMax)inventoryRect.offsetMax=rect.offsetMax;
            float w=label.preferredWidth,h=last.sizeDelta.y;
            var geometry=(last.anchoredPosition.x+last.sizeDelta.x+32,-last.anchoredPosition.y,w+4,h);
            float inventoryWidth=inventoryLabel.preferredWidth;
            if(geometry!=tabLayout || inventoryWidth!=inventoryTabWidth){
                ui.Place(tab,geometry.Item1,geometry.Item2,geometry.Item3,h);
                ui.Place(line,0,h-2,w,2);tabLayout=geometry;
                inventoryTabWidth=inventoryWidth;
                ui.Place(inventoryTab,geometry.Item1+geometry.Item3+24,geometry.Item2,inventoryWidth+4,h);
                ui.Place(inventoryLine,0,h-2,inventoryWidth,2);
            }
        }
        if(player==null)return;
        if (queuedPreview is { } selection)
        {
            queuedPreview = null;
            ShowPreview(selection.Edition, selection.Grade);
        }
        PollPortrait();
        if(pendingDetails && modal!=null){
            pendingDetails=false;
            var issue=issues[edition];
            if (GetDetails(issue) is { } info) ShowFacts(info);
        }
        if(queuedInspect>=0){
            int selected=queuedInspect;queuedInspect=-1;
            Inspect(selected);
        }
        if(issues==null && lastCollectFrame!=Time.frameCount){lastCollectFrame=Time.frameCount;Collect();}
        DrawVisibleEdition();
    }
    private static void HideProfileContent(Transform page)
    {
        if(ui.Static("TrainingTab","IsOpen") is true)ui.Call("TrainingTab","Close",false);
        if(ui.Static("ScoutReportTab","IsOpen") is true)ui.Call("ScoutReportTab","Close",false);
        foreach(var name in new[]{"Attributes","Contract","Transfer","Statistic"}){
            foreach(var path in new[]{name,"Top Menu/"+name+"/bg"}){
                var go=page.Find(path)?.gameObject;
                if(go!=null && go.activeSelf){hidden.Add(go);go.SetActive(false);}
            }
        }
    }
    private static void Open(DataPlayer p)
    {
        var page=(Transform)ui.Static("PlayerFrame","_page");
        if(page==null)return;
        HideProfileContent(page);
        player=p.Id;layoutDirty=true;line.SetActive(true);
        panel=ui.New("EMPlayerStickers",page);ui.Dress(panel,ui.Colour("PanelBg"));
        title=ui.Text(panel,"Title",ModLocale.Pick("Наклейки","Stickers"),17,true,uint.MaxValue);
        subtitle=ui.Text(panel,"Detail",ModLocale.Pick("Загрузка выпусков…","Loading releases…"),13,false,ui.Colour("SoftText"));
        ui.Place(title,16,9,380,24);ui.Place(subtitle,16,35,420,22);
        PositionPanel(66);
        tabs.transform.SetAsLastSibling();
        edition=0;
    }

    private static float PositionPanel(float height, float maxWidth = 1000f)
    {
        var strip=tabs.GetComponent<RectTransform>();
        var page=panel.transform.parent.GetComponent<RectTransform>().rect;
        float width=Math.Min(maxWidth, Math.Max(280f,page.width-32));
        ui.Place(panel,16,-strip.anchoredPosition.y+strip.sizeDelta.y+10,width,height);
        return width;
    }

    private static int lastCollectFrame=-1;
    private static void Collect()
    {
        var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        var key=(teams?.Pointer ?? IntPtr.Zero,SlotController.CurrentSlot,GlobalValues.CurrentDate.Ticks);
        if(catalogKey!=key){ResetCatalog();catalogKey=key;}
        if(teams!=null && !catalogReady){
            search??=PlayerAutographs.IndexShares(teams,catalog,knownClubs).GetEnumerator();
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            do {
                if(!search.MoveNext()){
                    search.Dispose();search=null;catalogReady=true;break;
                }
            }while(System.Diagnostics.Stopwatch.GetTimestamp()-start<System.Diagnostics.Stopwatch.Frequency/1000);
            if(!catalogReady)return;
        }
        issues=PlayerAutographs.Editions(catalog,player);
        var profile = DataBase<DataPlayers,DataPlayer>.Get(player);
        if (profile != null && !GlobalValues.IsDefaultDB)
        {
            var start = new DateTime(GlobalValues.StartGameDate.Ticks);
            issues.AddRange(HistoricalAutographs.ForPlayer(profile.Nick, start)
                .Select(entry => new Issue(entry.Event, ClubId(entry.Club) ?? entry.Club, entry.Nick,
                    entry.Date, entry.Id, null, entry.Club)));
            issues.Sort((left, right) => right.Date.CompareTo(left.Date));
        }
        if(issues.Count==0){subtitle.text=ModLocale.Pick("Для этого игрока пока нет автографов.","No autographs for this player yet.");return;}
        StickerArt.Retain(panel);
        retained=true;
        BuildGallery();
    }

    private static void BindClick(GameObject target,Action action,List<IntPtr> handles)
    {
        var button=target.AddComponent<Button>();
        button.transition=Selectable.Transition.None;
        ui.Call("UiClicks","OnClick",button,action);
        CareerClicks.Bind(button,action);
        handles.Add(button.Pointer);
    }

    private static void Button(GameObject parent,string caption,float x,float y,float w,float h,Action click,List<IntPtr> handles)
    {
        var button=ui.Call("GearKit","Button",parent.transform,"Control"+caption,caption,16f,false,click,handles);
        ui.Call("GearKit","PlaceButton",button,x,y,w,h);
    }

    private static TMP_Text Center(GameObject parent,string name,string text,float y,float w,float h,float size,bool bold,uint colour)
    {
        var result=ui.Text(parent,name,text,size,bold,colour,TextAlignmentOptions.Center);
        result.raycastTarget=false;
        ui.Place(result,0,y,w,h);
        return result;
    }

    private static string ClubId(string club) => knownClubs.GetValueOrDefault(HistoryRules.TeamKey(club));

    private static void BuildGallery()
    {
        var strip = tabs.GetComponent<RectTransform>();
        float panelTop = -strip.anchoredPosition.y + strip.sizeDelta.y + 10f;
        float pageHeight = panel.transform.parent.GetComponent<RectTransform>().rect.height;
        float height = Math.Max(270f, pageHeight - panelTop - 16f);
        float width = PositionPanel(height, float.PositiveInfinity);
        bool sideBySide = width >= 660f;
        float detailWidth = sideBySide ? Math.Min(width - 354f, width * .52f) : width - 32f;
        float galleryWidth = sideBySide ? width - detailWidth - 16f : width;
        float detailHeight = sideBySide ? height - 28f : Math.Min(386f, height * .57f);
        float viewportHeight = sideBySide ? height - 64f : height - detailHeight - 72f;
        rowWidth = galleryWidth - 48f;
        tileSide = Math.Min(154f, (rowWidth - 64f) / 4f - 10f);
        editionPitch = tileSide + 110f;
        float contentHeight = Math.Max(viewportHeight, issues.Count * editionPitch);

        title.text = ModLocale.Pick("Наклейки", "Stickers");
        subtitle.text = ModLocale.Pick("Выпуски: ", "Releases: ") + issues.Count;
        var viewport = ui.New("AutographViewport", panel.transform);
        ui.Place(viewport, 16f, 52f, rowWidth, viewportHeight);
        ((Image)ui.Call("UiKit", "AddImage", viewport, null, 0u)).raycastTarget = true;
        viewport.AddComponent<RectMask2D>();
        galleryViewport = viewport.GetComponent<RectTransform>();
        gallery = ui.New("Autographs", viewport.transform);
        ui.Place(gallery, 0f, 0f, rowWidth, contentHeight);

        var scroll = viewport.AddComponent<ScrollRect>();
        scroll.viewport = galleryViewport;
        galleryContent=gallery.GetComponent<RectTransform>();
        scroll.content = galleryContent;
        scroll.onValueChanged.AddListener(DelegateSupport.ConvertDelegate<UnityAction<Vector2>>(
            (Action<Vector2>)(_ => rangeDirty=true)));
        rangeDirty=true;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 42f;
        if (contentHeight > viewportHeight)
        {
            var track = ui.New("Scrollbar", panel.transform);
            ui.Place(track, galleryWidth - 24f, 52f, 7f, viewportHeight);
            ui.Dress(track, ui.Colour("Well"), 0u, 3f);
            var handle = ui.New("Handle", track.transform);
            ui.Inset(handle, 0f, 0f, 0f, 0f);
            var handleImage = ui.Dress(handle, ui.Colour("SoftText"), 0u, 3f);
            handleImage.raycastTarget = true;
            var scrollbar = track.AddComponent<Scrollbar>();
            scrollbar.targetGraphic = handleImage;
            scrollbar.handleRect = handle.GetComponent<RectTransform>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
        }
        detail = new StickerDetails(ui, panel, galleryClicks,
            sideBySide ? width - detailWidth - 16f : 16f,
            sideBySide ? 14f : 62f + viewportHeight,
            detailWidth, detailHeight,
            () =>
            {
                if (previewEdition < 0) return;
                edition = previewEdition;
                queuedInspect = previewGrade;
            }, OpenPreviewTournament);
        queuedPreview = (0, 0);
    }

    private static void DrawVisibleEdition()
    {
        if ((!rangeDirty && nextVisible>lastVisible) || issues==null || galleryContent==null ||
            lastRowFrame == Time.frameCount)
            return;

        lastRowFrame = Time.frameCount;
        if(rangeDirty){
            rangeDirty=false;
            float offset=Math.Max(0f,galleryContent.anchoredPosition.y);
            nextVisible=(int)(offset/editionPitch);
            lastVisible=Math.Min(issues.Count-1,(int)((offset+galleryViewport.rect.height)/editionPitch)+1);
        }
        while(nextVisible<=lastVisible)
        {
            int i=nextVisible++;
            if (builtEditions.Contains(i))
                continue;
            AddEdition(i);
            builtEditions.Add(i);
            break;
        }
    }

    private static void AddEdition(int issueIndex)
    {
        var grades = Grades();
        var issue = issues[issueIndex];
        var row = ui.New("Edition" + issueIndex, gallery.transform);
        ui.Place(row, 0f, editionPitch * issueIndex, rowWidth, editionPitch - 10f);
        ui.Dress(row, ui.Colour("Well")).raycastTarget = false;
        var heading = ui.Text(row, "Tournament", issue.Event, 17, true, uint.MaxValue);
        ui.Place(heading, 12f, 7f, rowWidth - 24f, 25f);
        string club = ClubName(issue);
        var detail = ui.Text(row, "ClubDate", club+" · "+issue.Date.ToString("MMMM yyyy",LocaleCulture),
            13, false, ui.Colour("SoftText"));
        ui.Place(detail, 12f, 32f, rowWidth - 24f, 20f);
        float cell = (rowWidth - 48f) / 4f;
        for(int i=0;i<grades.Length;i++){
            int selected=i;
            var tile=ui.New("Autograph"+i,row.transform);
            ui.Place(tile,12+i*(cell+8),56,cell,tileSide+38);
            ui.Dress(tile,ui.Colour("PanelBg")).raycastTarget=true;
            var art=StickerView.Create(tile.transform,tileSide);
            ui.Place(art.gameObject,(cell-tileSide)/2,4,tileSide,tileSide);
            art.ShowAutograph(issue.Nick,issue.Club,(StickerRarity)i,label.font);
            Center(tile,"Finish",grades[i],tileSide+4,cell,26,13,true,uint.MaxValue);
            var hit=ui.New("SelectSticker",tile.transform);
            ui.Inset(hit,0,0,0,0);
            ((Image)ui.Call("UiKit","AddImage",hit,null,0u)).raycastTarget=true;
            BindClick(hit,()=>queuedPreview=(issueIndex,selected),galleryClicks);
        }
    }

    private static string ClubName(Issue issue) =>
        issue.HistoricalClub ?? DataBase<DataTeams,DataTeam>.Get(issue.Club)?.Name ?? issue.Club;

    private static void ShowPreview(int issueIndex, int grade)
    {
        if (detail == null || (previewEdition == issueIndex && previewGrade == grade)) return;
        var issue = issues[issueIndex];
        string club = ClubName(issue);
        bool changedEdition = previewEdition != issueIndex;
        previewEdition = issueIndex;
        previewGrade = grade;
        var info = GetDetails(issue);
        detail.Show(issue, club, grade, Grades()[grade], label.font,
            info?.Values[1] ?? issue.Date.ToString("d MMMM yyyy", LocaleCulture),
            info?.Logo, info?.WinnerId, info?.Values[4], info?.CanOpen == true, changedEdition);
        if (!changedEdition) return;
        var profile = DataBase<DataPlayers, DataPlayer>.Get(player);
        portrait = StickerPortrait.Request(ui, profile, issue, club);
        detail.SetPortrait(portrait?.Sprite ?? CurrentPortrait());
        nextPortraitCheck = Time.unscaledTime + .15f;
    }

    private static Sprite CurrentPortrait()
    {
        var shown = (ui.Static("PlayerMain", "_photo") as Image)?.sprite;
        // The profile widget may contain a small Smooth thumbnail. A historical
        // club without a jersey must reuse its source, not enlarge that thumbnail.
        return shown == null ? null : ui.Call("Smooth", "Src", shown) as Sprite ?? shown;
    }

    private static void OpenPreviewTournament()
    {
        if (previewEdition < 0 || issues == null) return;
        var issue = issues[previewEdition];
        if (GetDetails(issue)?.CanOpen != true) return;
        ui.Call("Nav", "Tournament", issue.TournamentId);
    }

    private static void PollPortrait()
    {
        if (portrait?.IsPending != true || detail == null || Time.unscaledTime < nextPortraitCheck) return;
        nextPortraitCheck = Time.unscaledTime + .15f;
        portrait.Poll();
        if (!portrait.IsPending) detail.SetPortrait(portrait.Sprite ?? CurrentPortrait());
    }

    private static EventInfo GetDetails(Issue issue)
    {
        if (detailsCache.TryGetValue(issue, out var info)) return info;
        try { info = Details(issue); }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Stickers] Tournament facts: " + ex.Message);
        }
        detailsCache[issue] = info;
        return info;
    }

    private static void Inspect(int index)
    {
        var grades = Grades();
        if(panel==null || issues==null || issues.Count==0 || index<0 || index>=grades.Length)return;
        var issue=issues[edition];
        if(modal==null){
            var canvas=panel.GetComponentInParent<Canvas>()?.rootCanvas;
            if(canvas==null)return;
            modal=ui.New("PlayerAutographBackdrop",canvas.transform);
            ui.Inset(modal,0,0,0,0);
            ((Image)ui.Call("UiKit","AddImage",modal,null,0x000000A8u)).raycastTarget=true;
            var outside=ui.New("Dismiss",modal.transform);
            ui.Inset(outside,0,0,0,0);
            ((Image)ui.Call("UiKit","AddImage",outside,null,0u)).raycastTarget=true;
            BindClick(outside,CloseModal,modalClicks);
            var card=ui.New("AutographDetails",modal.transform);
            const float width=724, height=860, side=462;
            var rt=card.GetComponent<RectTransform>();
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
            rt.anchoredPosition=Vector2.zero;
            rt.sizeDelta=new Vector2(width,height);
            var screen=canvas.GetComponent<RectTransform>().rect;
            float scale=Math.Min(1f,Math.Min((screen.width-24)/width,(screen.height-24)/height));
            rt.localScale=Vector3.one*Math.Max(.1f,scale);
            ui.Dress(card,0x171D24FFu,0x515A67FFu,5).raycastTarget=true;
            var stage=ui.New("Perspective",card.transform);
            ui.Place(stage,80,30,width-160,485);
            large=StickerView.Create(stage.transform,side,true);
            large.BakeSide=512;
            ui.Place(large.gameObject,(width-160-side)/2,13,side,side);
            large.PointerArea=stage.GetComponent<RectTransform>();
            if(large._turnedFace!=null)large._turnedFace.raycastTarget=true;
            Center(card,"Player",issue.Nick,516,width,38,24,true,0x46B8FFFF);
            modalSales=Center(card,"Sales","",558,width,30,15,false,uint.MaxValue);
            var divider=ui.New("Divider",card.transform);
            ui.Place(divider,0,602,width,1);
            ui.Call("UiKit","AddImage",divider,null,0x626D805Fu);
            eventTitle=Center(card,"Tournament",issue.Event,613,width,35,18,true,0x46B8FFFF);
            eventLogo=ui.New("TournamentLogo",card.transform,false);
            var factNames = FactNames();
            for(int i=0;i<factValues.Length;i++){
                float x=28+i%2*340,y=660+(i/2)*48;
                ui.Place(ui.Text(card,"Label"+i,factNames[i],11,false,ui.Colour("SoftText")),x,y,310,17);
                var value=ui.Text(card,"Value"+i,"—",14,true,uint.MaxValue);
                ui.Place(value,x,y+16,310,22);
                factValues[i]=value;
            }
            pendingDetails=!detailsCache.TryGetValue(issue,out var info);
            if(info!=null)ShowFacts(info);
            modalCounter=Center(card,"Position","",823,width,24,13,false,ui.Colour("SoftText"));
            Button(card,"×",width-51,12,36,32,CloseModal,modalClicks);
            Button(card,"‹",20,252,42,42,()=>queuedInspect=(displayed+3)%4,modalClicks);
            Button(card,"›",width-62,252,42,42,()=>queuedInspect=(displayed+1)%4,modalClicks);
            modal.transform.SetAsLastSibling();
        }
        displayed=index;
        if (issue.Amounts is { } amounts)
        {
            int amount = amounts[index];
            modalSales.text = grades[index] + "  ·  $" + amount.ToString("N0",LocaleCulture) + ModLocale.Pick("  ·  Продано ","  ·  Sold ")
                + StickerMoney.CapsulesSold(amount).ToString("N0",LocaleCulture);
        }
        else
        {
            modalSales.text = grades[index] + "  ·  " + issue.HistoricalClub + ModLocale.Pick("  ·  Архивный автограф","  ·  Historical autograph");
        }
        modalCounter.text=(index+1)+" / "+grades.Length;
        large.ShowAutograph(issue.Nick,issue.Club,(StickerRarity)index,label.font);
    }
    private static int displayed;
    private static EventInfo Details(Issue issue)
    {
        var factNames = FactNames();
        var culture = LocaleCulture;
        if (issue.HistoricalClub != null)
        {
            var historical = ProfileEnhancements.FindEvent(issue.TournamentId);
            string winnerId = historical == null ? null : ClubId(historical.Team);
            var facts = new string[factNames.Length];
            facts[1] = issue.Date.ToString("d MMMM yyyy", culture);
            if (historical != null)
                facts[4] = (winnerId == null ? null : DataBase<DataTeams, DataTeam>.Get(winnerId)?.Name) ?? historical.Team;
            return new EventInfo(historical?.Logo, facts, winnerId, false);
        }
        var tournament=IamgriUpdateFeatures.FastTournamentArchive.ReadOne(issue.TournamentId);
        var club=DataBase<DataTeams,DataTeam>.Get(issue.Club);
        var payouts=club?.StickerPayouts;
        var values=new string[6];
        string winnerTeamId = null;
        if (tournament != null)
        {
            var end = new DateTime(tournament.DateEnd.Ticks);
            var start = new DateTime(tournament.DateStart.Ticks);
            values[1] = start.Year > 1 && start.Date != end.Date && start <= end
                ? start.ToString(start.Year == end.Year ? "d MMMM" : "d MMMM yyyy", culture) + " — " + end.ToString("d MMMM yyyy", culture)
                : end.ToString("d MMMM yyyy", culture);
            if (tournament.PrizeFund > 0) values[2] = "$" + tournament.PrizeFund.ToString("N0", culture);
            var standings = tournament.FinalList;
            if (standings != null)
            {
                for (int i = 0; i < standings.Count; i++)
                {
                    var result = standings[i];
                    if (result == null) continue;
                    if (result.TeamId == issue.Club) values[5] = "#" + result.Place;
                    if (result.Place != 1) continue;
                    winnerTeamId = result.TeamId;
                    values[4] = result.Team?.Name ?? result.TeamId;
                }
            }
        }
        if(tournament!=null && payouts!=null)for(int i=0;i<payouts.Count;i++){
            var payout=payouts[i];
            if(payout==null || payout.TournamentId!=issue.TournamentId)continue;
            var facts=OrganizationStickersSection.Facts(payout,tournament,CreatorDataEmails.Emails,Il2CppSystem.Globalization.CultureInfo.CurrentCulture);
            if(facts!=null){
                values[0]=string.Join(", ",new[]{facts.Venue,facts.Country}.Where(x=>!string.IsNullOrWhiteSpace(x)));
                values[1]??=facts.Dates;values[2]??=facts.PrizeFund;values[3]=facts.Teams;
                values[4]??=facts.WinnerName;
                values[5]??=facts.OurPlace>0?"#"+facts.OurPlace:null;
            }
            break;
        }
        return new EventInfo(tournament?.LogoKey,values,winnerTeamId ?? ClubId(values[4]),
            tournament != null && tournament.State == TournamentState.Finished);
    }

    private static void ShowFacts(EventInfo info)
    {
        for(int i=0;i<factValues.Length;i++)factValues[i].text=string.IsNullOrWhiteSpace(info.Values[i])?"—":info.Values[i];
        if(string.IsNullOrEmpty(info.Logo))return;
        float x=Math.Max(18,(724-Math.Min(eventTitle.preferredWidth,600)-38)/2);
        ui.Place(eventLogo,x,616,26,26);
        ui.Place(eventTitle,x+34,613,724-x-48,35);
        eventTitle.alignment=TextAlignmentOptions.MidlineLeft;
        var image=(Image)ui.Call("UiKit","AddImage",eventLogo,null,uint.MaxValue);
        image.preserveAspect=true;image.raycastTarget=false;
        if(OrganizerArtwork.For(info.Logo) is Sprite supplied)
        {
            image.sprite=supplied;
            eventLogo.SetActive(true);
            return;
        }
        var loader=eventLogo.AddComponent<ImageLoader>();
        loader._logo=image;loader._type=ImageLoaderType.TOURNAMENT;
        eventLogo.SetActive(true);loader.InitTournamentByLogoKey(info.Logo);
    }

    private static void CloseModal()
    {
        queuedInspect=-1;
        ui.Forget(modalClicks);
        if(modal!=null){modal.SetActive(false);UnityEngine.Object.Destroy(modal);}
        pendingDetails=false;modal=eventLogo=null;large=null;modalSales=eventTitle=modalCounter=null;
        Array.Clear(factValues,0,factValues.Length);
    }
}


using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bone22Checks;
public sealed partial class Check {
    static SponsorQuest sponsorQuest,itemQuest;
    static string deviceId;
    static int deviceBefore;
    static int Owned(){
        var values=DataShopItems.Owned;
        int n=0;
        for(int i=0;values!=null&&i<values.Count;i++)if(values[i]!=null&&values[i].Id==deviceId)n++;
        Note($"Device {deviceId} owned={n} total={values?.Count}");
        return n;
    }
    static void CheckNav(string when){
        var sponsor=GameObject.Find("Nav-sponsors");
        if(!sponsor)throw new Exception("No sponsor navigation");
        var nav=sponsor.transform.parent.gameObject;
        var target=sponsor.GetComponent<Button>()??sponsor.GetComponentInChildren<Button>();
        if(!target||!CheckHit(target,.5f,.5f,false,true))throw new Exception("Navigation blocked "+when);
        AuditButtons(nav,"sidebar-"+when);
    }
    static DataSponsor pickedSponsor;
    static MoneyReward payout;
    static int[] before;
    static int expected,arrival,firstNativeFrame;
    static readonly string[] pages={"home","inbox","scouting","transfers","organization","sponsors"};
    static Button claimButton;
    static T Member<T>(object instance,string key)=>(T)Field(instance.GetType(),key,instance);
    static string Trail(Transform t){
        string path=t.name;
        for(int i=0;i<5&&t.parent;i++){t=t.parent;path=t.name+"/"+path;}
        return path;
    }
    static bool CheckHit(Button button,float x,float y,bool press=false,bool trace=false){
        var r=button.GetComponent<RectTransform>();
        var p=r.TransformPoint(new Vector3(r.rect.xMin+r.rect.width*x,r.rect.yMin+r.rect.height*y,0));
        var data=new PointerEventData(EventSystem.current){position=new Vector2(p.x,p.y),button=PointerEventData.InputButton.Left};
        var hits=new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(data,hits);
        var actual=hits.Count==0?null:hits[0].gameObject.GetComponentInParent<Button>();
        if(trace||actual!=button){
            string names="";
            for(int i=0;i<Math.Min(3,hits.Count);i++)names+=" | "+Trail(hits[i].gameObject.transform);
            Note((actual==button?"HIT ":"BLOCKED ")+Trail(button.transform)+$" at {p.x:F0},{p.y:F0}"+names);
        }
        if(actual!=button||!button.IsInteractable())return false;
        if(press)actual.OnPointerClick(data);
        return true;
    }
    static void AuditButtons(GameObject root,string area,bool screen=false){
        if(!root)throw new Exception("Missing "+area);
        int n=0,ok=0;
        foreach(var b in screen?UnityEngine.Object.FindObjectsOfType<Button>():root.GetComponentsInChildren<Button>(false)){
            if(screen&&b.transform.IsChildOf(menu.transform))continue;
            if(!b.isActiveAndEnabled||!b.IsInteractable())continue;
            // Some static captions have a disabled link with no hit graphic.
            var graphic=b.GetComponent<Graphic>();
            if(graphic&&!graphic.raycastTarget&&!b.GetComponentsInChildren<Graphic>(false).Any(g=>g.raycastTarget))continue;
            bool passive=false;
            for(var parent=b.transform;parent;parent=parent.parent){
                var canvas=parent.GetComponent<Canvas>();
                if(canvas&&!canvas.enabled){passive=true;break;}
                var group=parent.GetComponent<CanvasGroup>();
                if(!group)continue;
                if(group.alpha<.01f||!group.blocksRaycasts||!group.interactable){passive=true;break;}
                if(group.ignoreParentGroups)break;
            }
            if(passive)continue;
            var r=b.GetComponent<RectTransform>();
            if(r.rect.width<4||r.rect.height<4)continue;
            var point=r.TransformPoint(r.rect.center);
            if(point.x<=0||point.x>=Screen.width||point.y<=0||point.y>=Screen.height)continue;
            for(var parent=b.transform.parent;parent;parent=parent.parent){
                var mask=parent.GetComponent<RectMask2D>();
                if(!mask||!mask.isActiveAndEnabled)continue;
                var frame=parent.GetComponent<RectTransform>();
                if(!frame.rect.Contains((Vector2)frame.InverseTransformPoint(point))){passive=true;break;}
            }
            if(!passive){n++;if(CheckHit(b,.5f,.5f))ok++;}
        }
        Note($"Centers {area} {ok}/{n}");
    }
    static int[] Funds(){
        return new[]{DataFinances.OperationalBudget,DataFinances.TransferBudget,DataFinances.WageBudget,DataFinances.MarketingBudget,DataFinances.UnlocatedBudget,DataFinances.TotalBudget};
    }
    static void ChooseQuest(){
        if(SlotController.CurrentSlot!="68881"||CloudSync.IsOn||!Application.persistentDataPath.Replace('\\','/').EndsWith("/BoneTest3177/EsportsManager"))throw new Exception("Invalid isolation");
        var page=Find("SponsorsPage");
        int owned=0,possible=0;
        var available=((IEnumerable)Call(page,"All")).Cast<object>().ToArray();
        if(!available.Any(r=>Member<bool>(r,"Mine"))){
            var team=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);
            var candidate=available.Select(r=>Member<DataSponsor>(r,"S")).First(v=>(int)v.Status==0);
            candidate.Status=SponsorStatus.ContractSigned;
            candidate.AddTeamToContract(team.Id);
            if(!team.SponsorList.Contains(candidate.Id))team.SponsorList.Add(candidate.Id);
            if(candidate.SponsorQuests==null||candidate.SponsorQuests.Count==0)candidate.GenerateNewQuests();
            Note($"Lab-only sponsor fixture {candidate.Name} objectives={candidate.SponsorQuests?.Count}");
        }
        foreach(var sp in (IEnumerable)Call(page,"All")){
            if(!Member<bool>(sp,"Mine"))continue;
            var s=Member<DataSponsor>(sp,"S");
            owned++;
            var list=s.SponsorQuests;
            if(list!=null&&list.Count>0&&!Enumerable.Range(0,list.Count).Any(i=>!list[i].IsClaimed&&list[i].Reward?.TryCast<MoneyReward>()!=null)){
                list[0]=new SponsorQuest(list[0].Quest,new MoneyReward(12923,BudgetType.OPERATIONAL));
                Note("Lab cash objective fixture");
            }
            for(int i=0;list!=null&&i<list.Count;i++){
                var quest=list[i];
                var reward=quest?.Reward?.TryCast<MoneyReward>();
                if(quest==null||quest.IsClaimed||reward==null)continue;
                possible++;
                if(sponsorQuest==null||(!sponsorQuest.IsCompleted&&quest.IsCompleted)){
                    sponsorQuest=quest;pickedSponsor=s;payout=reward;
                }
            }
        }
        Note($"Signed sponsors={owned} outstanding cash objectives={possible}");
        if(sponsorQuest==null)throw new Exception("No cash objective");
        expected=payout.GetFinalAmount();
        Note($"Reward {pickedSponsor.Name} {payout.BudgetType} amount={expected} completed={sponsorQuest.IsCompleted}");
        // Isolated fixture only. Do not trigger progress, achievements or saves.
        if(!sponsorQuest.IsCompleted){
            sponsorQuest._IsCompleted_k__BackingField=true;
            Note("Fixture: set completion on one unclaimed objective in lab memory only");
        }
        var items=pickedSponsor.SponsorQuests;
        for(int i=items.Count-1;i>=0;i--){
            var item=items[i]?.Reward?.TryCast<ItemReward>();
            if(item==null||items[i].IsClaimed)continue;
            deviceId=item.DeviceId;
            if(string.IsNullOrEmpty(deviceId)||Owned()!=0)continue;
            itemQuest=items[i];
            itemQuest._IsCompleted_k__BackingField=true;
            Note("Lab item objective "+i);
            break;
        }
        CheckNav("FACEIT");
        MainWindows.Instance.SwitchWindows("sponsors");
    }
    static Button Claim(SponsorQuest goal){
        foreach(var q in (IEnumerable)Field(Find("SponsorInfo"),"_qs")){
            var view=Member<SponsorQuestView>(q,"View");
            if(!view||view._quest?.Pointer!=goal.Pointer)continue;
            return Member<GameObject>(Member<object>(q,"Btn"),"Go").GetComponent<Button>();
        }
        return null;
    }
    static void SponsorCheck(){
        var page=Find("SponsorsPage");
        if(stage>=14&&stage<=19){
            var root=MainWindows.Instance._currentWindow.gameObject;
            AuditButtons(root,pages[stage-14]+"-"+Screen.width);
            CheckNav(pages[stage-14]);
        }
        switch(stage){
        case 3: Screen.SetResolution(1920,1080,false);Next(1);break;
        case 4: MainWindows.Instance.SwitchWindows("bonefaceit");Next(3);break;
        case 5: Window("bonefaceit");ChooseQuest();arrival=last;Next(0);break;
        case 6:
            if(!(GameObject)Field(page,"_root")&&last-entered<700)return;
            Note($"Sponsor page visible at +{firstNativeFrame} frames. Page frame="+Field(page,"_frame"));
            if(firstNativeFrame==0||firstNativeFrame>4)throw new Exception("Delayed sponsor page");
            if(MainWindows.Instance._currentWindow.transform.Find("Overview")?.gameObject.activeInHierarchy==true)throw new Exception("Stock overview still active");
            Window("sponsors");Shot("sponsors");
            if(Field(Find("Bone.Faceit.Plugin"),"Current")!=null||GameObject.Find("BoneFaceitBackground"))throw new Exception("FACEIT left active");
            AuditButtons((GameObject)Field(page,"_root"),"sponsors");
            bool found=false;
            foreach(var row in (IEnumerable)Field(page,"_rows")){
                var sp=Member<object>(row,"Sp");
                if(sp==null||Member<DataSponsor>(sp,"S").Pointer!=pickedSponsor.Pointer)continue;
                var go=Member<GameObject>(Member<object>(row,"L"),"Go");
                var b=go.GetComponentInChildren<Button>();
                if(!b||!CheckHit(b,.5f,.5f,true,true))throw new Exception("Blocked sponsor row");
                found=true;break;
            }
            if(!found)throw new Exception("Missing sponsor row");
            Next(1);break;
        case 7:
            AuditButtons((GameObject)Field(Find("SponsorInfo"),"_root"),"details");
            Shot("reward");Next(.4);break;
        case 8:
            claimButton=Claim(sponsorQuest);
            if(!claimButton||!claimButton.gameObject.activeInHierarchy)throw new Exception("No visible reward");
            int ok=0;
            foreach(var x in new[]{.12f,.5f,.88f})foreach(var y in new[]{.23f,.5f,.77f})if(CheckHit(claimButton,x,y))ok++;
            Note("Reward hit area "+ok+"/9");
            before=Funds();Note("Before "+string.Join(",",before));
            if(!CheckHit(claimButton,.5f,.5f,true,true))throw new Exception("Reward intercepted");
            Next(1);break;
        case 9:
            Shot("claimed");
            var cash=Funds();Note($"Claimed={sponsorQuest.IsClaimed} button={claimButton.gameObject.activeInHierarchy} after="+string.Join(",",cash));
            if(!sponsorQuest.IsClaimed||expected<=0||!cash.Where((v,i)=>v-before[i]==expected).Any())throw new Exception("Cash not granted exactly once");
            if(claimButton.gameObject.activeInHierarchy)throw new Exception("Button remained visible");
            before=cash;
            if(itemQuest==null)throw new Exception("Item fixture unavailable");
            deviceBefore=Owned();
            claimButton=Claim(itemQuest);
            if(!claimButton||!claimButton.gameObject.activeInHierarchy)throw new Exception("No item claim button");
            int itemHits=0;
            foreach(var x in new[]{.12f,.5f,.88f})foreach(var y in new[]{.23f,.5f,.77f})if(CheckHit(claimButton,x,y))itemHits++;
            Note("Item hit area "+itemHits+"/9");
            if(itemHits!=9||!CheckHit(claimButton,.5f,.5f,true,true))throw new Exception("Item claim intercepted");
            Next(1);stage=70;break;
        case 70:
            Shot("item-claimed");
            Note($"Item claimed={itemQuest.IsClaimed} button={claimButton.gameObject.activeInHierarchy}");
            if(!itemQuest.IsClaimed||claimButton.gameObject.activeInHierarchy||Owned()!=deviceBefore+1)throw new Exception("Missing or repeated device");
            CheckNav("after-claim");
            MainWindows.Instance.SwitchWindows("home");Next(1);stage=10;break;
        case 10: MainWindows.Instance.SwitchWindows("sponsors");Next(1);break;
        case 11:
            if(!sponsorQuest.IsClaimed||!before.SequenceEqual(Funds()))throw new Exception("Claim changed on return");
            Note("Sponsor cash credited once + return OK");
            if(!itemQuest.IsClaimed||Owned()!=deviceBefore+1)throw new Exception("Item changed on return");
            Note("Sponsor item granted once + return OK");
            Next(.3);break;
        case 12: Screen.SetResolution(1920,1200,false);Next(.9);break;
        case 13: case 14: case 15: case 16: case 17: case 18:
            MainWindows.Instance.SwitchWindows(pages[stage-13]);Next(1.2);break;
        case 19: Screen.SetResolution(1366,768,false);Next(1.5);break;
        case 20:
            CheckNav("small");
            AuditButtons((GameObject)Field(page,"_pageRoot"),"sponsors-"+Screen.width);
            Finish();break;
        }
    }
}
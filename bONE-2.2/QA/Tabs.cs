using UnityEngine;
using UnityEngine.UI;

namespace Bone22Checks;
public sealed partial class Check {
    static readonly string[] tabs={"home","inbox","talk","squad","staffsquad","training","tactic","scouting","transfers","tournaments","statistic","EMCstv","EMClub","basecamp","shop","sponsors","finances","bonefaceit","boneinventory","settings"};
    static int tabIndex,visits;
    static GameObject menu;
    static int resize;
    static readonly (int w,int h)[] sizes={(1920,1200),(1366,768),(1920,1080),(1920,1200)};
    static void NativeCenters(){
        int ok=0,n=0;
        var rects=new List<UnityEngine.UIElements.VisualElement>();
        foreach(var item in (System.Collections.IEnumerable)Prop("clicks")){
            var tuple=(System.Runtime.CompilerServices.ITuple)item;
            var b=(UnityEngine.UIElements.VisualElement)tuple[0];
            if(b.panel==null||!b.enabledInHierarchy||b.worldBound.width<4||b.worldBound.height<4)continue;
            rects.Add(b);
        }
        foreach(var b in rects){
            n++;
            // The last sibling is drawn on top. Verify the three distinct
            // bindings per row in stacking order, not as disjoint boxes.
            var other=rects.FindLast(x=>x.worldBound.Contains(b.worldBound.center));
            if(other?.Pointer==b.Pointer)other=null;
            if(other==null)ok++;
            else Note("Native overlap "+b.name+" and "+other.name);
        }
        Note($"Bounds bonefaceit {ok}/{n}");
        if(n==0||ok!=n)throw new Exception("Ambiguous native button coordinates");
    }
    static void CheckTabs(){
        if(!menu){
            var nav=GameObject.Find("Nav-sponsors");
            if(!nav)return; // late sidebar creation on slower loads
            menu=nav.transform.parent.gameObject;
            Note("Nav "+string.Join(" ",menu.GetComponentsInChildren<Button>(false).Select(x=>x.name)));
        }
        if(stage==3){
            Screen.SetResolution(1920,1200,false);Next(1);return;
        }
        if(stage==5){
            string area=tabs[tabIndex];
            if(area=="bonefaceit"){
                var expected=sizes[resize];
                if(Screen.width!=expected.w||Screen.height!=expected.h)throw new Exception("Resize not applied");
                var fonts=(System.Collections.IDictionary)Field(Find("Bone.Faceit.Page"),"SharedFonts");
                if(fonts.Count!=5)throw new Exception("FACEIT font count "+fonts.Count);
                foreach(UnityEngine.Object font in fonts.Values)if(!font)throw new Exception("Missing typeface");
                int active=((System.Collections.ICollection)Prop("clicks")).Count;
                if(active<10)throw new Exception("Missing FACEIT controls after resize");
                Note($"Resize {Screen.width}x{Screen.height} fonts={fonts.Count} controls={active}");
                if(++resize<sizes.Length){
                    var next=sizes[resize];
                    Screen.SetResolution(next.w,next.h,false);
                    stage=4;Next(1.75);return;
                }
                Note("FACEIT resize 4/4");
            }
            var main=MainWindows.Instance;
            var w=main._currentWindow;
            Note("Page "+area+" => "+w?.gameObject.name);
            if(area=="settings"){
                var panel=GameObject.Find("EMSettings");
                if(panel)AuditButtons(panel,area);else Note("Settings roots "+string.Join(" ",UnityEngine.Object.FindObjectsOfType<Canvas>().Select(x=>x.name).Take(24)));
            }else{
                if(area=="bonefaceit")NativeCenters();
                else if(area=="home"||area=="EMCstv")AuditButtons(main.gameObject,area,true);
                else AuditButtons(w.gameObject,area);
                AuditButtons(menu,"sidebar-"+area);
                if(area=="bonefaceit")Note("Native count "+((Array)Field(Faceit,"leaderboard"))?.Length);
            }
            visits++;tabIndex++;stage=4;
        }
        if(stage!=4)return;
        if(tabIndex>=tabs.Length){
            Note("Tab visits "+visits+"/"+tabs.Length);
            Finish();return;
        }
        var key=tabs[tabIndex];
        var target=menu.GetComponentsInChildren<Button>(false).FirstOrDefault(b=>b.name=="Nav-"+key);
        if(!target||!CheckHit(target,.5f,.5f,true,true)){
            Note("Unable to navigate "+key);tabIndex++;return;
        }
        Next(key=="scouting"||key=="bonefaceit"?2.8:1.15);
    }
}
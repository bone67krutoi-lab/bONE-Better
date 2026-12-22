using HarmonyLib;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace Bone22;

// Reuse the classic club screen's button factory, including its click routing.
internal static class ClubKits {
    static Type club,ui;
    static FieldInfo rootField,teamField;
    static GameObject root,openButton,modal,box;
    static DataTeam team;
    static string id,style;
    static TMP_Text title,details;
    static readonly List<(GameObject go,string kind,TMP_Text label,string text)> buttons=new();
    static readonly List<DataPlayer> roster=new();
    static readonly (GameObject go,Image photo,TMP_Text nick,TMP_Text status)[] cards=new (GameObject,Image,TMP_Text,TMP_Text)[5];
    static GameObject older,newer,save;
    static int start;
    static bool dirty,broken;
    static float next;
    static object Field(object obj,string name)=>AccessTools.Field(obj.GetType(),name).GetValue(obj);
    static object Call(Type t,string name,params object[] args)=>AccessTools.Method(t,name).Invoke(null,args);
    static GameObject New(Transform parent,string name,float x,float y,float w,float h){
        var go=(GameObject)Call(ui,"NewUI",name,parent,true);
        Call(ui,"Place",go.transform.Cast<RectTransform>(),x,y,w,h);
        return go;
    }
    static TMP_Text Text(GameObject parent,string name,float x,float y,float w,float h,float size,bool bold=false,uint color=0xf0f1f5ff,bool center=false){
        var t=(TMP_Text)Call(ui,"AddText",New(parent.transform,"Text",x,y,w,h),name,size,bold,
            center?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft,color);
        t.raycastTarget=false;
        t.overflowMode=TextOverflowModes.Ellipsis;
        t.richText=false;
        return t;
    }
    static Image Art(GameObject go,uint tint,bool hit=false){
        var img=(Image)Call(ui,"AddImage",go,null,tint);
        img.raycastTarget=hit;
        return img;
    }
    static GameObject Button(GameObject parent,string label,float x,float y,float w,Action action,bool primary=false,string key=null){
        var b=Call(club,"NewBtn",parent.transform,"Kit_"+label,label,primary,(Action)(()=>Guard(action)));
        Call(club,"PlaceBtn",b,x,y,w,40f);
        var go=(GameObject)Field(b,"Go");
        if(key!=null)buttons.Add((go,key,(TMP_Text)Field(b,"Label"),label));
        return go;
    }
    static void Guard(Action fn){
        if(broken)return;
        try{fn();}
        catch(Exception ex){
            broken=true;
            if(modal!=null)modal.SetActive(false);
            if(openButton!=null)openButton.SetActive(false);
            Plugin.Warn("Club kits: "+ex);
        }
    }
    internal static void Attach(){
        club=Plugin.TypeOf("ClubPage");
        ui=Plugin.TypeOf("UiKit");
        rootField=AccessTools.Field(club,"_root");teamField=AccessTools.Field(club,"_team");
        Plugin.Hooks.Patch(AccessTools.Method(club,"Tick"),postfix:new HarmonyMethod(typeof(ClubKits),nameof(After)));
    }
    static void After(){
        if(broken||Time.unscaledTime<next)return;
        next=Time.unscaledTime+(dirty?.04f:.15f);
        Guard(Update);
    }
    static void Update(){
        var page=(GameObject)rootField.GetValue(null);
        if(page==null||!page.activeInHierarchy){
            if(modal!=null&&modal.activeSelf)Close();
            return;
        }
        var current=(DataTeam)teamField.GetValue(null);
        if(current==null)return;
        if(root!=page||openButton==null){
            root=page;
            modal=null;buttons.Clear();roster.Clear();dirty=false;
            var w=(float)AccessTools.Field(club,"_w").GetValue(null);
            openButton=Button(root,"Изменить форму",w-573,188,174,Open,true);
            id=null;
        }
        if(id!=current.Id){
            Close();team=current;id=current.Id;
            float left=(float)AccessTools.Field(club,"_w").GetValue(null)-20;
            foreach(var button in (Array)AccessTools.Field(club,"_btns").GetValue(null)){
                if(button!=null&&Field(button,"Go") is GameObject go&&go!=null&&go.activeSelf&&Field(button,"X") is float x&&x>0)
                    left=Math.Min(x,left);
            }
            Call(ui,"Place",openButton.transform.Cast<RectTransform>(),left-186,188f,174f,40f);
            openButton.SetActive(Kits.Available(Kits.Team(team),"club"));
        }
        if(dirty&&modal!=null&&modal.activeSelf)Preview();
    }
    static void Build(){
        float w=(float)AccessTools.Field(club,"_w").GetValue(null),h=(float)AccessTools.Field(club,"_h").GetValue(null);
        modal=New(root.transform,"ClubKitSelection",0,0,w,h);
        Art(modal,0x080a12d9,true);
        box=New(modal.transform,"FittingRoom",(w-1240)/2,(h-574)/2,1240,574);
        Call(Plugin.TypeOf("Cards"),"Dress",box,0x22262fffu,0x525864ffu,16f);
        title=Text(box,"",32,18,1060,46,26,true);
        Button(box,"×",1160,22,48,Close);
        Button(box,"Авто",32,86,124,()=>Choose("auto"),false,"auto");
        Button(box,"Клубная",168,86,180,()=>Choose("club"),false,"club");
        Button(box,"Сезон 2025",360,86,168,()=>Choose("25"),false,"25");
        Button(box,"Сезон 2026",540,86,168,()=>Choose("26"),false,"26");
        Button(box,"Тёмная",720,86,152,()=>Choose("dark"),false,"dark");
        Button(box,"Светлая",884,86,152,()=>Choose("light"),false,"light");
        older=Button(box,"‹",1096,86,50,()=>{start=Math.Max(0,start-5);Choose(style);});
        newer=Button(box,"›",1158,86,50,()=>{if(start+5<roster.Count)start+=5;Choose(style);});
        for(int i=0;i<5;i++){
            var go=New(box.transform,"Player",32+i*238,150,224,320);
            Call(Plugin.TypeOf("Cards"),"Dress",go,0x171b23ffu,0x3c414dffu,10f);
            var img=Art(New(go.transform,"Shirt",0,6,224,234),0xffffffff);
            img.preserveAspect=true;
            cards[i]=(go,img,Text(go,"",6,246,212,32,19,true,0xffffffff,true),Text(go,"",6,276,212,28,14,false,0xb7bfcdff,true));
        }
        details=Text(box,"",32,492,766,58,16,false,0xbbc5d0ff);
        Button(box,"Отмена",834,504,132,Close);
        save=Button(box,"Применить к клубу",982,504,226,Apply,true);
    }
    static void Close(){
        if(modal!=null)modal.SetActive(false);
        roster.Clear();dirty=false;
    }
    static void Open(){
        if(team==null||root==null||!root.activeInHierarchy||((DataTeam)teamField.GetValue(null))?.Id!=id)return;
        if(modal==null)Build();
        roster.Clear();start=0;
        var list=(List<DataPlayer>)Call(club,"Players",team,false);
        for(int i=0;i<list.Count;i++)if(list[i]!=null&&list[i].TeamId==id)roster.Add(list[i]);
        title.text="Изменить форму  ·  "+team.Name;
        modal.transform.SetAsLastSibling();modal.SetActive(true);
        Choose(Kits.Style(id));
    }
    static void Choose(string key){
        style=key;
        string clubName=Kits.Team(team);
        float x=32;
        foreach(var b in buttons){
            bool show=Kits.Available(clubName,b.kind);
            b.go.SetActive(show);
            if(!show)continue;
            var rect=b.go.transform.Cast<RectTransform>();
            float width=roster.Count>5?165:178;
            Call(ui,"Place",rect,x,86f,width,40f);
            x+=width+11;
            b.label.text=b.kind=="club"&&clubName=="Spirit"?"Голубая bONE":b.kind=="club"&&clubName=="FUT"?"Красная FUT":b.text;
            b.label.color=b.kind==key?new Color(.49f,.87f,.75f):Color.white;
        }
        Preview();
    }
    static Sprite Existing(string key){
        foreach(var pl in (Array)AccessTools.Field(club,"_pls").GetValue(null)){
            if(pl==null||(string)Field(pl,"Id")!=key)continue;
            var slot=Field(pl,"Photo");
            if(slot!=null&&Field(slot,"Img") is Image img&&img!=null)return img.sprite;
        }
        return null;
    }
    static void Preview(){
        dirty=false;
        int n=Math.Min(5,roster.Count-start),ready=0;
        older.SetActive(start>0);newer.SetActive(start+5<roster.Count);
        for(int i=0;i<5;i++){
            var card=cards[i];card.go.SetActive(i<n);
            if(i>=n)continue;
            var p=roster[start+i];
            Call(ui,"Place",card.go.transform.Cast<RectTransform>(),32+(5-n)*119+i*238f,150f,224f,320f);
            card.nick.text=p.Nick;
            var sprite=Kits.Request(p,style,out var wait);
            dirty|=wait;
            if(sprite!=null)ready++;
            string role=p.IsIGL?"Капитан":p.MainRole.ToString()=="AWPer"?"Снайпер":"Рифлер";
            card.status.text=wait?"Подбор формы…":sprite!=null?role:style=="auto"?"Авто":"Без замены";
            card.photo.sprite=sprite??Existing(p.Id);
            card.photo.enabled=card.photo.sprite!=null;
        }
        save.SetActive(!dirty&&(style=="auto"||ready>0||roster.Count>5));
        details.text=dirty?"Подбираем форму…":style=="auto"?"Вернуть автоматический выбор формы при переходе в клуб.":
            "«Авто» вернёт личный выбор. Загруженные вручную фото сохранятся.";
    }
    static void Apply(){
        if(team==null||dirty||!save.activeSelf||((DataTeam)teamField.GetValue(null))?.Id!=id)return;
        if(Kits.Set(team,style))Close();
        else details.text="Не удалось сохранить выбор формы.";
    }
}
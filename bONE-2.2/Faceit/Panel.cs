using UnityEngine;
using UnityEngine.UIElements;
using Il2CppInterop.Runtime;
using Obj=UnityEngine.Object;
using UiButton=UnityEngine.UIElements.Button;
using TextFont=UnityEngine.TextCore.Text.FontAsset;
using UImage=UnityEngine.UI.Image;
namespace Bone.Faceit;

internal sealed partial class Page:IDisposable {
    readonly Career game;
    readonly string path,fixturePath;
    readonly GameObject rank;
    readonly object board;
    internal bool Valid=>rank&&rank==game.Ranking&&board==game.Board&&width==Screen.width&&height==Screen.height;
    internal bool Fixture=>game==null;
    readonly int width=Screen.width,height=Screen.height;
    readonly int H,perPage;
    readonly float scale;
    GameObject owner,images;
    PanelSettings settings;
    UIDocument document;
    AssetBundle bundle;
    VisualElement root,canvas;
    Dictionary<string,TextFont> fonts=SharedFonts;
    Dictionary<string,Texture2D> art=new();
    int scope;
    readonly List<(UiButton button,Il2CppSystem.Action handler,int scope)> clicks=new();
    readonly Dictionary<IntPtr,Action> menuCommands=new();
    readonly Dictionary<(ImageLoaderType,string),UImage> sources=new();
    readonly List<(Image,UImage,bool player)> waiting=new();
    readonly List<(VisualElement node,float at,float left,float dx,float duration)> animations=new();
    Action deferred;
    float nextScroll;
    public Page(Career g,string location,string fixture=null){
        game=g;path=location;fixturePath=fixture;rank=g?.Ranking;board=g?.Board;
        H=(int)Math.Round(Math.Clamp(1920d*height/width,1080d,1440d));
        scale=Math.Min(width/1920f,(float)height/H);
        perPage=Math.Min(16,12+(H-1080)/56);
    }
    Page shared;
    internal void Mount(ViewState state=null,Page chrome=null){
        if(chrome==null)MountPanel();
        else{
            shared=chrome;fonts=chrome.fonts;art=chrome.art;
            canvas=Box(chrome.canvas,"native-page",0,0,1920,H);
        }
        if(Fixture)LoadSample();else{
            options=game.Options();
            images=new GameObject("BoneFaceitMedia");
            images.transform.SetParent(rank.transform,false);
        }
        Restore(state);Render();
    }
    void MountPanel(){
        bundle=AssetBundle.LoadFromFileAsync(Path.Combine(path,"faceit.bundle")).assetBundle;
        if(!bundle)throw new InvalidDataException("Missing style bundle");
        T Asset<T>(string ext) where T:Obj=>bundle.LoadAsset("assets/faceit."+ext,Il2CppType.Of<T>()).Cast<T>();
        settings=ScriptableObject.CreateInstance<PanelSettings>();
        settings.name="BoneFaceit";settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=scale;
        settings.sortingOrder=Fixture?32766:29500;
        settings.themeStyleSheet=Asset<ThemeStyleSheet>("tss");
        owner=new GameObject("BoneFaceitNative");owner.SetActive(false);
        document=owner.AddComponent<UIDocument>();document.panelSettings=settings;owner.SetActive(true);
        root=document.rootVisualElement;
        root.pickingMode=PickingMode.Ignore;
        root.style.unityTextGenerator=TextGeneratorType.Standard;
        root.styleSheets.Add(Asset<StyleSheet>("uss"));
        canvas=Box(root,"canvas",(width/scale-1920)/2,(height/scale-H)/2,1920,H);
        canvas.AddToClassList("bone-faceit");
    }
    const string Ink="f4f6fb",Dim="b3bcca",Panel="1b1f29",Bg="101219",Line="303642",Raised="252b37",Mint="80d2ad",Gold="efd080",Accent="9cdaed",Black="12151d";
    static string HighlightInk(int i)=>i switch{1=>"90d5ed",2=>"82d9b7",3=>"fa9e89",_=>"efd080"};
    static Color C(string code){
        if(code==Gold&&Plugin.Highlight!=null)code=HighlightInk(Plugin.Highlight.Value);
        uint v=Convert.ToUInt32(code,16);
        if(code.Length==6)v=(v<<8)|255;
        return new Color32((byte)(v>>24),(byte)(v>>16),(byte)(v>>8),(byte)v);
    }
    static void Place(VisualElement el,float x,float y,float w,float h){
        var s=el.style;s.position=Position.Absolute;s.left=x;s.top=y;s.width=w;s.height=h;
        el.pickingMode=PickingMode.Ignore;
    }
    static void Round(VisualElement el,float r){
        var s=el.style;
        s.borderTopLeftRadius=r;s.borderTopRightRadius=r;s.borderBottomLeftRadius=r;s.borderBottomRightRadius=r;
        s.overflow=Overflow.Hidden;
    }
    static void Outline(VisualElement el,string color){
        var s=el.style;
        s.borderLeftWidth=1;s.borderRightWidth=1;s.borderBottomWidth=1;s.borderTopWidth=1;
        s.borderLeftColor=C(color);s.borderRightColor=C(color);s.borderTopColor=C(color);s.borderBottomColor=C(color);
    }
    static VisualElement Box(VisualElement parent,string name,float x,float y,float w,float h,string color=null,int radius=0,bool block=false){
        var e=new VisualElement{name=name};Place(e,x,y,w,h);
        if(color!=null)e.style.backgroundColor=C(color);
        if(radius>0)Round(e,radius);
        if(block)e.pickingMode=PickingMode.Position;
        parent.Add(e);return e;
    }
    static VisualElement Card(VisualElement parent,string name,float x,float y,float w,float h){
        var e=Box(parent,name,x,y,w,h);e.AddToClassList("bone-card");
        // Draw the outline over the panel so the CSS border does not shift absolute children.
        var border=Box(e,"outline",0,0,w,h,null,8);Outline(border,Line);
        return e;
    }
    TextFont Font(int weight){
        string key=weight switch{1=>"Inter-SemiBold",2=>"Inter-Bold",3=>"Montserrat-Bold",4=>"faceit.fonts.Geist-Bold",_=>"Inter-Medium"};
        if(!fonts.TryGetValue(key,out var f)||!f||!f.material){
            f=TextFont.CreateFontAsset(Path.Combine(path,key+".ttf"),0,64,8,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024);
            if(!f)throw new InvalidDataException(key);
            PinFont(f);fonts[key]=f;
        }
        return f;
    }
    Label T(VisualElement parent,string text,float x,float y,float w,float h,int size=16,string color=Ink,int weight=0,int align=0,string name=null){
        var el=new Label(text??""){name=name??"text"};
        Place(el,x,y,w,h);
        var s=el.style;
        s.unityTextGenerator=TextGeneratorType.Standard;s.unityFontDefinition=new StyleFontDefinition(Font(weight));
        s.fontSize=size;s.color=C(color);s.whiteSpace=WhiteSpace.NoWrap;s.overflow=Overflow.Hidden;s.textOverflow=TextOverflow.Ellipsis;
        if(weight==3)s.letterSpacing=-.4f;
        if(weight==4)s.letterSpacing=size switch{33=>-1.35f,30=>-.7f,35=>-.85f,21=>-.45f,17=>-.2f,_=>0f};
        s.unityTextAlign=align==0?TextAnchor.MiddleLeft:align==1?TextAnchor.MiddleCenter:TextAnchor.MiddleRight;
        parent.Add(el);return el;
    }
    UiButton Hit(VisualElement parent,string name,float x,float y,float w,float h,Action action,bool enabled=true){
        var button=new UiButton{name=name};
        Place(button,x,y,w,h);button.pickingMode=PickingMode.Position;button.AddToClassList("bone-button");
        if(enabled){
            
            Il2CppSystem.Action listener=(Action)(()=>{
                if(Plugin.OverlayBusy)return;
                Acknowledge(button);
                if(deferred==null)deferred=action;
            });
            button.add_clicked(listener);clicks.Add((button,listener,scope));
        }else button.SetEnabled(false);
        parent.Add(button);return button;
    }
    void Link(VisualElement p,string id,string text,float x,float y,float w,float h,Action a,string bg=Raised,string color=Ink,int size=16,bool enabled=true){
        var b=Box(p,id+"-bg",x,y,w,h,bg,5);
        if(bg==Raised)Outline(b,"39404e");
        T(p,text,x+4,y,w-8,h,size,enabled?color:Dim,2,1);
        Hit(p,id,x,y,w,h,a,enabled);
    }
    Texture2D Texture(string key,bool sample=false){
        if(art.TryGetValue(key,out var tex)&&tex)return tex;
        var source=Path.Combine(sample?fixturePath:path,key+(key is "knit" or "cluj-napoca" or "krakow"?".jpg":".png"));
        if(!File.Exists(source))return null;
        tex=new Texture2D(2,2);
        tex.hideFlags|=HideFlags.DontUnloadUnusedAsset;art[key]=tex;
        if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(source),true))throw new InvalidDataException(key);
        return tex;
    }
    void Art(VisualElement p,string key,float x,float y,float w,float h,string color=null,bool sample=false){
        var tex=Texture(key,sample);if(!tex)return;
        var e=Box(p,key,x,y,w,h);e.style.backgroundImage=new StyleBackground(Background.FromTexture2D(tex));
        if(color!=null)e.style.unityBackgroundImageTintColor=C(color);
    }
    void Media(VisualElement p,Row row,ImageLoaderType kind,float x,float y,float w,float h,float opacity=1){
        if(row==null)return;
        string key=kind==ImageLoaderType.PLAYER?row.Id:kind==ImageLoaderType.FLAG?row.Country:Fixture?row.Club:game.Lookup(row.Id)?.TeamId;
        if(string.IsNullOrEmpty(key))return;
        var img=new Image{name=kind.ToString(),scaleMode=kind==ImageLoaderType.FLAG?ScaleMode.StretchToFill:ScaleMode.ScaleToFit};
        Place(img,x,y,w,h);img.style.opacity=opacity;
        if(Fixture){
            if(kind==ImageLoaderType.FLAG){
                if(row.Code=="RU"){
                    Box(p,"flag",x,y,w,h,Ink);Box(p,"blue",x,y+h/3,w,h/3,"0039a6");Box(p,"red",x,y+2*h/3,w,h/3,"d52b1e");
                }else if(row.Code=="FR"){
                    Box(p,"flag",x,y,w,h,Ink);Box(p,"blue",x,y,w/3,h,"002654");Box(p,"red",x+2*w/3,y,w/3,h,"ed2939");
                }
                return;
            }
            img.image=Texture(kind==ImageLoaderType.PLAYER?"p"+key:key,true);
        }else{
            BindSprite(img,kind,key);
        }
        p.Add(img);
    }
    // Never synchronously ask ImageSlot for an entire set of player kits from an input callback.
    // A generation is owned by this page. Drawer changes and disposal release pending targets.
    readonly List<(Image dst,ImageLoaderType type,string key)> portraits=new();
    void BindSprite(Image img,ImageLoaderType kind,string key){ if(kind==ImageLoaderType.PLAYER)Track(img,key);
        if(kind==ImageLoaderType.PLAYER&&!Fixture){portraits.Add((img,kind,key));return;
        }
        ResolveSprite(img,kind,key);
    }
    void LoadPortraits(){
        if(portraits.Count==0)return;
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        for(int i=0;i<4&&portraits.Count>0;i++){
            int last=portraits.Count-1;
            var (img,kind,key)=portraits[last];portraits.RemoveAt(last);
            if(img.panel!=null||bodyView!=null&&img.parent!=null&&bodyView.Contains(img))ResolveSprite(img,kind,key);
            if(System.Diagnostics.Stopwatch.GetTimestamp()-start>=System.Diagnostics.Stopwatch.Frequency/500)break;
        }
    }
    void ResolveSprite(Image img,ImageLoaderType kind,string key){
        if(!sources.TryGetValue((kind,key),out var src)||!src){
            var pic=kind==ImageLoaderType.PLAYER?Bone22.Kits.Current(key):null; if(!pic)pic=game.CachedSprite(kind,key);
            if(pic){if(kind==ImageLoaderType.PLAYER)AssignPhoto(img,pic);else img.sprite=pic;return;}
            sources[(kind,key)]=src=game.Request(images,kind,key);
        }
        if(src.sprite){if(kind==ImageLoaderType.PLAYER)AssignPhoto(img,src.sprite);else img.sprite=src.sprite;}
        else waiting.Add((img,src,kind==ImageLoaderType.PLAYER));
    }
    void Portrait(VisualElement p,Row row,float x,float y,int d){
        var frame=Box(p,"portrait",x,y,d,d,"333b46",d/2);
        Media(frame,row,ImageLoaderType.PLAYER,-d*.205f,0,d*1.41f,d*1.47f);
    }
    static void MoveVisual(VisualElement e,float x,float y=0){
        e.style.translate=new StyleTranslate(new Translate(new Vector3(x,y,0)));
    }
    void Appear(VisualElement e,float x,float dx,float duration=.186f){
        if(!Plugin.Motion)return;
        animations.Add((e,0,x,dx,duration));
        if(duration<=.22f)e.style.opacity=.55f;
        if(dx!=0)MoveVisual(e,dx);
    }
    static float MotionStep=>Plugin.Motion?Math.Clamp(Time.unscaledDeltaTime,0f,.0333f):1f;
    void StopMotion(){
        // canvas is reused across renders. Interrupting a transition must not
        // leave its children shifted or translucent on the next tab.
        if(animations.Count==0)return;
        if(canvas!=null){MoveVisual(canvas,0);canvas.style.opacity=1;}
        animations.Clear();
    }
    void RemoveScope(int id,VisualElement node){
        for(int i=clicks.Count-1;i>=0;i--){
            var binding=clicks[i];if(binding.scope!=id)continue;
            binding.button.remove_clicked(binding.handler);clicks.RemoveAt(i);
        }
        node?.RemoveFromHierarchy();
    }
    void Reset(bool keepRankingRows=false){
        
        
        deferred=null;scope=0;points.Clear();hovered=-1;pointLabel=null;changeLabel=null;
        if(keepRankingRows)portraits.RemoveAll(x=>!bodyView.Contains(x.dst));
        else portraits.Clear();
        if(keepRankingRows){
            // Scopes 1..16 belong only to the current page of ranking rows.
            // Keep those handlers on the detached rows. No hidden hit targets.
            if(bodyView.parent!=null)bodyView.RemoveFromHierarchy();
            // The profile can open before the last portrait arrives. Only the
            // detached table may continue waiting for images after this render.
            waiting.RemoveAll(pair=>pair.Item1.panel!=null);
            for(int i=clicks.Count-1;i>=0;i--){
                var pair=clicks[i];
                if(pair.scope>=1&&pair.scope<=perPage)continue;
                pair.button.remove_clicked(pair.handler);
                clicks.RemoveAt(i);
            }
        }else{
            foreach(var pair in clicks)pair.button.remove_clicked(pair.handler);
            clicks.Clear();waiting.Clear();
            if(bodyView!=null){
                bodyView=null;boundRows=null;boundFocus=null;boundQueue=default;Array.Clear(cells);
            }
        }
        StopMotion();canvas?.Clear();Untrack(keepRankingRows);
        // At a full page boundary no retained row references the previous
        // downsampled faces. Leave enough headroom for the new team or list.
        if(!keepRankingRows&&(filtered.Count>=65||filteredPixels>FilterLimit*2/3))ReleasePhotos();
        if(sources.Count>110&&waiting.Count==0){
            foreach(var src in sources.Values)if(src)Obj.Destroy(src.gameObject);
            sources.Clear();
        }
    }
    public void Dispose(){
        StopHistory();if(curve)Obj.Destroy(curve);Reset();sources.Clear();ReleasePhotos();
        if(images)Obj.Destroy(images);
        if(shared!=null){canvas?.RemoveFromHierarchy();return;}
        if(owner){owner.SetActive(false);Obj.Destroy(owner);}
        if(settings){if(settings.isInitialized)settings.DisposePanel();Obj.Destroy(settings);}
        foreach(var tex in art.Values)if(tex)Obj.Destroy(tex);
        
        art.Clear();if(bundle)bundle.Unload(true);
    }
    static float Bezier(float x,float a,float b,float c){
        float lo=0,hi=1;
        for(int i=0;i<12;i++){
            float u=(lo+hi)/2,v=1-u;
            if(3*v*v*u*a+3*v*u*u*c+u*u*u<x)lo=u;else hi=u;
        }
        return 3*(1-lo)*(1-lo)*lo*b+3*(1-lo)*lo*lo+lo*lo*lo;
    }
    internal void Tick(){
        TickGlow();
        if(deferred!=null){var action=deferred;deferred=null;action();return;}
        var dt=animations.Count>0?MotionStep:0;
        for(int i=animations.Count-1;i>=0;i--){
            var (el,elapsed,left,dx,duration)=animations[i];
            elapsed+=dt;animations[i]=(el,elapsed,left,dx,duration);
            float t=Math.Min(1,elapsed/duration);
            bool slot=duration>.22f;
            float k=t>=1?0:1-Bezier(t,slot?.22f:0,slot?.74f:0,slot?.36f:.58f);
            if(!slot)el.style.opacity=1-.45f*k;
            if(dx!=0)MoveVisual(el,dx*k);
            if(t>=1)animations.RemoveAt(i);
        }
        LoadPortraits();
        if(waiting.Count>0&&Time.frameCount%2==0)
            for(int i=waiting.Count-1;i>=0;i--){
                var (target,source,player)=waiting[i];
                var sprite=source?source.sprite:null;
                if(source&&!sprite)continue;
                if(sprite){
                    if(player)AssignPhoto(target,sprite);
                    else target.sprite=sprite;
                }
                waiting.RemoveAt(i);
            }
        if(!Fixture){PollHistory();InspectPoint();Keys();}
    }
}
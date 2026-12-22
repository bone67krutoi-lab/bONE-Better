using UnityEngine;
using UnityEngine.UIElements;
namespace Bone.Faceit;

// CSS stops use sRGB. Small fields are cached by semantic key, never by player or item id.
internal sealed partial class Page {
    // Linear compositing needs a steeper alpha to match the browser's sRGB mask.
    static float InkMask(float t)=>1-MathF.Pow(1-Unit(t),2.15f);
    static float Unit(float x)=>Math.Clamp(x,0f,1f);
    static float RadiusAt(float x,float y,float a,float b,float w,float h){
        float u=(x-a)/w,v=(y-b)/h;
        return MathF.Sqrt(u*u+v*v);
    }
    static Color BlendInk(Color a,Color b,float t){
        t=Unit(t);
        return new Color(a.r+(b.r-a.r)*t,a.g+(b.g-a.g)*t,a.b+(b.b-a.b)*t,a.a+(b.a-a.a)*t);
    }
    static Color AlphaInk(Color a,float opacity)=>new(a.r,a.g,a.b,Unit(opacity));
    VisualElement Shade(VisualElement parent,string key,float x,float y,float w,float h,Func<float,float,Color> paint,int sx=64,int sy=64,int radius=0){
        var layer=Box(parent,"paint-"+key,x,y,w,h,null,radius);
        BackgroundFill(layer,sx,sy,paint);
        return layer;
    }
    void Silk(VisualElement parent,string key,float x,float y,float w,float h,string from,string to,bool vertical=false,int radius=0){
        Color a=C(from),b=C(to);
        Shade(parent,key,x,y,w,h,(u,v)=>BlendInk(a,b,vertical?v:u),vertical?1:96,vertical?96:1,radius);
    }
    void BackgroundFill(VisualElement target,float w,float h,Func<float,float,Color> paint){
        var id=target.name;
        // Exact one-dimensional gradients require a single strip, not a
        // full canvas of repeated colour conversions on the UI thread.
        bool vertical=id is "#rail" or "career-surface" or "feed" or "shirt-fade" or "face-shade" or "shadow" or "scout-fade" or "annual-fade";
        bool horizontal=id is "#head" or "event-shade" or "active" or "club-shade" or "roster-shade" or "mail-shade" or "hero" or "poster-glow" or "podium-ink" or "cloth-mask" or "case-glow";
        int ww=vertical?1:Math.Min(218,(int)w),hh=horizontal?1:(int)h;
        string key="@"+(id=="feed"?"career-surface":id)+":"+ww+":"+hh;
        if(!art.TryGetValue(key,out var tex)){
            var pixels=new Color32[ww*hh];
            for(int j=0;j<hh;j++)for(int i=0;i<ww;i++)pixels[(hh-1-j)*ww+i]=paint((float)i/ww,(float)j/hh);
            tex=new Texture2D(ww,hh,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;tex.SetPixels32(pixels);tex.Apply(false,true);art[key]=tex;
        }
        target.style.backgroundImage=new StyleBackground(Background.FromTexture2D(tex));
    }
}
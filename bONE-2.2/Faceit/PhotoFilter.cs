using UnityEngine;
using UnityEngine.UIElements;
using Obj=UnityEngine.Object;
namespace Bone.Faceit;
internal sealed partial class Page {
    bool surfaceUnavailable;
    readonly Dictionary<(int sprite,int texture,int w,int h),RenderTexture> filtered=new();
    int filteredPixels;
    const int FilterLimit=3*1024*1024;
    static void ReleaseTexture(RenderTexture rt){
        if(!rt)return;
        rt.Release();Obj.Destroy(rt);
    }
    void ReleasePhotos(){
        foreach(var p in filtered.Values)ReleaseTexture(p);
        filtered.Clear();filteredPixels=0;
    }
    static RenderTexture Target(int w,int h)=>new RenderTexture(w,h,0,RenderTextureFormat.ARGB32){
        filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,useMipMap=false,autoGenerateMips=false
    };
    // Bilinear steps capped at 2:1 suppress high frequencies while preserving
    // the original game texture and its shared import settings.
    static void FilterPhoto(Texture tex,RenderTexture destination){
        var old=RenderTexture.active;
        RenderTexture last=null;
        try{
            int w=tex.width,h=tex.height;
            while(w>2*destination.width&&h>2*destination.height){
                w=(w+1)/2;h=(h+1)/2;
                var tmp=RenderTexture.GetTemporary(w,h,0);
                tmp.filterMode=FilterMode.Bilinear;
                try{Graphics.Blit(tex,tmp);}
                catch{RenderTexture.ReleaseTemporary(tmp);throw;}
                if(last)RenderTexture.ReleaseTemporary(last);
                last=tmp;tex=tmp;
            }
            Graphics.Blit(tex,destination);
        }finally{
            RenderTexture.active=old;
            if(last)RenderTexture.ReleaseTemporary(last);
        }
    }
    void AssignPhoto(Image img,Sprite sprite){
        if(!sprite||!sprite.texture||surfaceUnavailable){img.sprite=sprite;return;}
        var r=sprite.rect;
        float factor=scale*Math.Min(img.style.width.value.value/r.width,img.style.height.value.value/r.height);
        if(factor>=.84f||factor<=0||r.width!=sprite.texture.width||r.height!=sprite.texture.height){img.sprite=sprite;return;}
        int w=Math.Max(2,(int)Math.Round(factor*r.width)),h=Math.Max(2,(int)Math.Round(factor*r.height));
        var key=(sprite.GetInstanceID(),sprite.texture.GetInstanceID(),w,h);
        if(filtered.TryGetValue(key,out var hit)&&hit&&hit.IsCreated()){img.image=hit;return;}
        // Never free a texture while another row in this page might still use it.
        if(filteredPixels+w*h>FilterLimit||filtered.Count>=100){img.sprite=sprite;return;}
        RenderTexture rt=null;
        try{
            rt=Target(w,h);
            FilterPhoto(sprite.texture,rt);
            img.image=rt;
            if(hit){ReleaseTexture(hit);filteredPixels-=w*h;}
            filtered[key]=rt;filteredPixels+=w*h;
        }catch(Exception e){
            ReleaseTexture(rt);surfaceUnavailable=true;img.sprite=sprite;
            Plugin.Info("Portrait filter unavailable "+e.GetBaseException().Message);
        }
    }
}
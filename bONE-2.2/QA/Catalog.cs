using HarmonyLib;
using System.Collections;
using System.Reflection;
using UnityEngine;
using Obj=UnityEngine.Object;
namespace Bone22Checks;
public sealed partial class Check {
    static object mannequin,done;
    static MethodInfo warm,submit,dequeue;
    static ConstructorInfo dress;
    static string[] ids;
    static int queued,received,ok,extras;
    static readonly string[] variants={"kyousuke","b1t","PR"};
    static readonly string[] kits={"bONE_Falcons__m0NESY_2026","NAVI__w0nderful","SpiritBlue__222"};
    static void CheckPixels(string id,byte[] pixels,int w,int h){
        var file=Path.Combine(BepInEx.Paths.BepInExRootPath,"emskin","photos",id+".png");
        var data=new object[]{File.ReadAllBytes(file),0,0};
        var source=(byte[])AccessTools.Method(Find("Png"),"Decode").Invoke(null,data);
        int right=0;
        if(source.Length!=pixels.Length||w!=400||h!=417)throw new Exception("Photo size");
        int chin=id=="kyousuke"?184:id=="b1t"?167:159;
        int cx=id=="b1t"?200:198;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int i=4*(y*w+x),j=4*((h-1-y)*w+x);
            if(source[i+3]!=pixels[j+3])throw new Exception("Alpha change "+id);
            bool same=source[i]==pixels[j]&&source[i+1]==pixels[j+1]&&source[i+2]==pixels[j+2];
            if(!same&&(y<124||y<=chin&&Math.Abs(x-cx)<12))throw new Exception("Face changed "+id+" "+x+" "+y);
            if(y>215&&Math.Abs(x-200)<62&&!same)right++;
        }
        if(right<10500)throw new Exception("Shirt not updated "+id);
        Note("Face + neck + alpha preserved "+id);
    }
    static readonly string[] samples={"kyousuke","PR","b1t","1962","18yM","910","HeavyGod","0zMAS","AJ","jL","alex666","1NVISIBLEE","4sh0t","Feral","910uo","HighKitty","nesto","Kunana","nkl","Oath","abiraju","ztk","John_Sweezy","Defaulter","Meldola","rakon","Crazy_Gamer","keni","Lambdacore","chjna4Q","BEASTT","S1lly","wipeout","Ag1l","HUGHMUNGUS","juliano","Kame","Kat","KQLY","sf","Terryyy","m0NESY"};
    const int thumbW=90,thumbH=94,columns=16,rows=12;
    static readonly byte[] sheet=new byte[thumbW*thumbH*3*columns*rows];
    static void Contact(string id,byte[] image,int width,int height){
        int count=columns*rows;
        int tile=received%count;
        if(tile==0)Array.Fill(sheet,(byte)24);
        int x0=(tile%columns)*thumbW,y0=(rows-1-tile/columns)*thumbH;
        int warm=0,ink=0,arm=0,background=0;
        for(int y=height*4/5;y<height;y++)for(int x=0;x<width;x++)if((x<width/4||x>width*3/4)&&image[4*(y*width+x)+3]>120)background++;
        for(int y=0;y<height*.58;y++)
        for(int x=0;x<width;x++){
            int i=4*(y*width+x);
            if(image[i+3]<120)continue;
            int r=image[i],g=image[i+1],b=image[i+2];
            if(b>r+11&&b>=g)ink++;
            if(Math.Abs(x-width*.5)<width*.16)continue;
            if(y>height*.41&&r>g+18&&g>b+6)warm++;
            if(r>g*1.72+22&&r>b+22||g>r+39||r>b+46&&g>b+37&&Math.Abs(r-g)<63)arm++;
        }
        File.AppendAllText(Path.Combine(Output,"edges.tsv"),$"{received+1}\t{id}\t{arm}\t{warm}\t{ink}\t{background}\n");
        for(int y=0;y<thumbH-1;y++)for(int x=0;x<thumbW-1;x++){
            int j=3*((y0+y)*columns*thumbW+x0+x);
            int i=4*((int)((y+.5)*height/thumbH)*width+(int)((x+.5)*width/thumbW));
            float alpha=image[i+3]/255f;
            for(int k=0;k<3;k++)sheet[j+k]=(byte)(image[i+k]*alpha+(1-alpha)*(41+k*7));
        }
        if(tile!=count-1&&received!=ids.Length-1)return;
        var tex=new Texture2D(columns*thumbW,rows*thumbH,TextureFormat.RGB24,false);
        tex.LoadRawTextureData(sheet);tex.Apply(false,false);
        File.WriteAllBytes(Path.Combine(Output,$"contact-{received/count:D2}.jpg"),ImageConversion.EncodeToJPG(tex,90));
        Obj.Destroy(tex);
    }
    static void Catalog(){
        if(mannequin==null){
            if(!(bool)Call(Find("PhotoSwap"),"Ready"))return;
            var t=Find("Bone22.Wardrobe");
            mannequin=Activator.CreateInstance(t,BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{Faceit.Assembly},null);
            done=Field(t,"Complete",mannequin);
            warm=AccessTools.Method(t,"Warm");
            submit=AccessTools.Method(t,"Submit");
            dequeue=AccessTools.Method(done.GetType(),"TryDequeue");
            dress=Find("Bone22.Wardrobe+Outfit").GetConstructors()[0];
            return;
        }
        var type=mannequin.GetType();
        if(!(bool)Field(type,"Ready",mannequin))return;
        if(ids==null){
            var dict=(IDictionary)Field(type,"Home",mannequin);
            ids=dict.Keys.Cast<string>().OrderBy(x=>Array.FindIndex(samples,v=>v.Equals(x,StringComparison.OrdinalIgnoreCase))<0?1:0).ToArray();
            Note("Catalog size="+ids.Length);
            File.WriteAllText(Path.Combine(Output,"catalog.tsv"),"Name\tMethod\tW\tH\n");
        }
        warm.Invoke(mannequin,null);
        var logs=(System.Collections.Concurrent.ConcurrentQueue<string>)Field(type,"Log",mannequin);
        while(logs.TryDequeue(out var note))Note(note);
        while(queued<ids.Length&&queued-received<6){
            var id=ids[queued];
            var ticket=dress.Invoke(new object[]{id,id,"Spirit","Spirit","club",null});
            if(!(bool)submit.Invoke(mannequin,new[]{ticket}))break;
            queued++;
        }
        object[] args={null};
        while((bool)dequeue.Invoke(done,args)){
            var res=args[0];
            T Read<T>(string key)=>(T)res.GetType().GetProperty(key).GetValue(res);
            var result=Read<byte[]>("Bytes");
            var job=Read<object>("Outfit");
            var id=(string)job.GetType().GetProperty("Id").GetValue(job);
            var w=Read<int>("W");var h=Read<int>("H");
            var kind=Read<string>("Method");
            File.AppendAllText(Path.Combine(Output,"catalog.tsv"),$"{id}\t{kind}\t{w}\t{h}\n");
            if(result!=null&&w*h*4==result.Length){
                if(variants.Contains(id))CheckPixels(id,result,w,h);
                if(extras==0)Contact(id,result,w,h);
                ok++;
                if(samples.Contains(id,StringComparer.OrdinalIgnoreCase)){
                    var texture=new Texture2D(w,h,TextureFormat.RGBA32,false);
                    texture.LoadRawTextureData(result);texture.Apply(false,false);
                    File.WriteAllBytes(Path.Combine(Output,(extras>0?"manual-":"fit-")+id+".png"),ImageConversion.EncodeToPNG(texture));
                    Obj.Destroy(texture);
                }
            }
            if(++received%500==0)Note($"Catalog {ok}/{received}");
        }
        if(received>=ids.Length&&received==queued){
            if(extras==0)Note($"Catalog success {ok}/{received}");
            if(extras<variants.Length){
                string id=variants[extras];
                var style=(string)AccessTools.Method(type,"Variant").Invoke(mannequin,new object[]{kits[extras]});
                if(style==null)throw new Exception("Unsupported donor "+kits[extras]);
                var ticket=dress.Invoke(new object[]{id,id,"Spirit","Spirit",style,null});
                if(!(bool)submit.Invoke(mannequin,new[]{ticket}))throw new Exception("Manual enqueue");
                queued++;extras++;return;
            }
            Note($"With manual variants {ok}/{received}");
            Note("DONE");stage=-1;Application.Quit();
        }
    }
}
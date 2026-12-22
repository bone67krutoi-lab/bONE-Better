using HarmonyLib;
using UnityEngine;
using System.Collections;
using Obj=UnityEngine.Object;
namespace Bone22Checks;
public sealed partial class Check {
    static readonly string[] withdrawn={"bone-tester-koch","bone-tester-sanya_dolbaeb"};
    static void CheckPool(){
        var type=Find("IamgriBetter.History.TesterPlayers");
        var roster=(Array)Field(type,"Roster");
        Note("Roster count "+roster.Length);
        if(roster.Length!=53)throw new Exception("Unexpected tester count");
        foreach(var entry in roster){
            var id=(string)AccessTools.PropertyGetter(entry.GetType(),"Id").Invoke(entry,null);
            if(withdrawn.Contains(id))throw new Exception("Tester still enabled "+id);
        }
        foreach(var id in withdrawn)
            if(DataBase<DataPlayers,DataPlayer>.Get(id)!=null)throw new Exception("Tester in starting pool "+id);
        Note("Pool OK");
    }
    static void FutCheckPixels(Sprite sprite,string id){
        var source=sprite.texture;
        var dest=RenderTexture.GetTemporary(source.width,source.height,0);
        var prior=RenderTexture.active;
        var copy=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
        try{
            Graphics.Blit(source,dest); RenderTexture.active=dest;
            copy.ReadPixels(new Rect(0,0,source.width,source.height),0,0);copy.Apply();
            File.WriteAllBytes(Path.Combine(Output,"FUT-"+id+".png"),ImageConversion.EncodeToPNG(copy));
            var pixels=copy.GetPixels32();
            int red=0;
            for(int i=0;i<source.width*source.height/2;i++){var p=pixels[i];if(p.a>180&&p.r>100&&p.r>2*p.b&&p.r>2*p.g)red++;}
            Note($"FUT {id} red={red} sprite={sprite.name}");
            if(!id.StartsWith("fit-")&&red<source.width*source.height/20)throw new Exception("Not red "+id);
        }finally{RenderTexture.active=prior;RenderTexture.ReleaseTemporary(dest);Obj.Destroy(copy);}
    }
    static string former;
    static void CheckFut(){
        var pp=Find("IamgriBetter.History.PlayerPortrait");
        var kt=Find("Bone22.Kits");
        var club=DataBase<DataTeams,DataTeam>.Get("FUT");
        if(club==null)throw new Exception("FUT ID missing");
        if(stage==3){
            foreach(var id in withdrawn){
                var p=DataBase<DataPlayers,DataPlayer>.Get(id);
                Note($"Old pool {id} = {p?.Nick} {p?.TeamId} retired={p?.Retired}");
                if(p!=null&&(!p.Retired||!string.IsNullOrEmpty(p.TeamId)))throw new Exception("Active tester "+id);
            }
            Note("FUT club "+Call(kt,"Team",club));
            foreach(string id in new[]{"dem0n","dziugss","xfl0ud","SunPayus","Krabeni","m0NESY"}){
                var p=DataBase<DataPlayers,DataPlayer>.Get(id)??throw new Exception(id+" missing");
                var before=p.TeamId;
                try{
                    p.TeamId=club.Id;
                    var red=(Sprite)Call(pp,"ResolveSelected",id);
                    Note($"Chosen {id} = {Call(pp,"ChosenKit",p,id+"|FUT")}");
                    if(id=="m0NESY"){former=before;continue;}
                    if(red==null)throw new Exception("No sprite "+id);
                    FutCheckPixels(red,id);
                    if(id=="dem0n"){
                        object[] args={p,"club",false};
                        var preview=(Sprite)Call(kt,"Request",args);
                        var prefs=(Dictionary<string,string>)Call(pp,"Preferences");
                        bool had=prefs.TryGetValue("dem0n|FUT",out var old);
                        try{
                            prefs["dem0n|FUT"]="fut:black";
                            Note($"Manual preference {Call(pp,"ChosenKit",p,id+"|FUT")}");
                            var black=(Sprite)Call(pp,"ResolveSelected",id);
                            if(black==null||black.Pointer==red.Pointer)throw new Exception("Explicit black failed");
                            prefs["dem0n|FUT"]="fut:red";
                            if(((Sprite)Call(pp,"ResolveSelected",id))?.Pointer!=red.Pointer)throw new Exception("Explicit red failed");
                            Note("Manual black and red OK");
                        }finally{if(had)prefs["dem0n|FUT"]=old;else prefs.Remove("dem0n|FUT");}
                        var original=(Dictionary<string,string>)Call(pp,"Originals");
                        var orig=id+":custom";
                        bool has=original.TryGetValue(orig,out var value);
                        try{
                            original[orig]="custom";
                            if(Call(kt,"Current",id)!=null)throw new Exception("Custom portrait replaced!");
                        }finally{if(has)original[orig]=value;else original.Remove(orig);}
                        if(preview==null||preview.Pointer!=red.Pointer)throw new Exception("preview");
                    }
                }finally{if(id!="m0NESY")p.TeamId=before;}
            }
            Next(2);return;
        }
        var pick=DataBase<DataPlayers,DataPlayer>.Get("m0NESY");
        var from=former;
        try{
            pick.TeamId=club.Id;
            var transferred=(Sprite)Call(pp,"ResolveSelected",pick.Id);
            if(transferred==null||!transferred.name.StartsWith("bONE22"))throw new Exception("Transfer sprite missing");
            FutCheckPixels(transferred,"transfer");
        }finally{pick.TeamId=from;}
        Finish();
    }
}
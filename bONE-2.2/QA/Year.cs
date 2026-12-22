using UnityEngine;
namespace Bone22Checks;
public sealed partial class Check {
 static string fitSlot;
 static HashSet<string> seenFits=new();
 static string transferFrom;
 static bool VerifyFits(){
    var kits=Find("Bone22.Kits");
    bool done=true;
    foreach(var key in new[]{"The MongolZ","Nemiga Gaming","PARIVISION","Falcons","Vitality"}){
       var club=DataBase<DataTeams,DataTeam>.Get(key);
       if(club==null)throw new Exception(key);
       if(key is "Falcons" or "Vitality"){
          if(seenFits.Add(key)){
            Sprite badge=null;
            bool ok=CustomAssetOverride.TryLoadFile(Path.Combine(CustomAssetOverride.Root,"Teams"),club.LogoKey,out badge);
            Note("logo "+key+" "+ok+" "+badge?.texture.width);
            if(!ok||badge==null)throw new Exception("missing badge "+key);
          }
          continue;
       }
       var members=club.GetAllPlayers();
       for(int n=0;n<members.Count;n++){
          var player=members[n];
          if(seenFits.Contains(player.Id))continue;
          object[] args={player,null,false};
          var sprite=(Sprite)Call(kits,"Request",args);
          if(sprite==null&&(bool)args[2]){done=false;continue;}
          Note("fit "+player.Id+" "+(sprite==null?"missing":sprite.name));
          if(sprite==null)throw new Exception("missing "+player.Id);
           seenFits.Add(player.Id);
          if(sprite!=null&&player.Id is "Sowalio" or "1eeR" or "riskyb0b" or "BELCHONOKK" or "Senzu" or "Techno4K")
            FutCheckPixels(sprite,"fit-"+player.Id);
       }
    }
    if(done&&!seenFits.Contains("transfer")){
        var player=DataBase<DataPlayers,DataPlayer>.Get("m0NESY");
        transferFrom??=player.TeamId;
        try{
            player.TeamId="The MongolZ";
            object[] args={player,null,false};
            var sprite=(Sprite)Call(kits,"Request",args);
            if(sprite==null&&(bool)args[2])return false;
            if(sprite==null||!sprite.name.Contains("|The MongolZ|"))throw new Exception("transfer failed");
            FutCheckPixels(sprite,"fit-transfer");
            seenFits.Add("transfer");
        }catch{player.TeamId=transferFrom;throw;}
        player.TeamId=transferFrom;
    }
    return done;
 }
 static int step;
 static double due;
 static void YearTest(){
   if(Clock.Elapsed.TotalSeconds<due)return;
   var menu=Find("MainMenuPage");var seasons=Find("Bone22.Seasons");var cal=Find("Calendar");
   if(fitSlot==null&&(!(bool)Call(Find("DatabaseKeeper"),"MenuIdle")||!(bool)Call(Find("DatabaseKeeper"),"get_InUse")))return;
   if(step==0){
      Call(menu,"Press","NewGameS");due=Clock.Elapsed.TotalSeconds+3;step++;return;
   }
   if(step==1){
     var panel=(GameObject)Field(seasons,"panel");
     Note("panel="+(bool)panel+" current="+EmdbCsvOverride.CurrentPath);
     if(!panel){Call(menu,"Press","NewGameB");due=Clock.Elapsed.TotalSeconds+3;}
     else {ScreenCapture.CaptureScreenshot(Path.Combine(Output,"years.png"));step++;due=Clock.Elapsed.TotalSeconds+1;}
     return;
   }
   if(step==2||step==4){
      var panel=(GameObject)Field(seasons,"panel");
      var button=panel.transform.Find("Start/Bone"+(step==2?"2026":"2027")).GetComponent<UnityEngine.UI.Button>();
      if(!(bool)Call(Find("UiClicks"),"Click",button.Pointer))throw new Exception("click");step++;due=Clock.Elapsed.TotalSeconds+3;return;
   }
   if((bool)Field(seasons,"waiting"))return;
   int year=step==3?2026:2027;
   if(year==2026){
      if(fitSlot==null){
        fitSlot="fits"+Guid.NewGuid().ToString("N").Substring(0,8);
        SlotController._CurrentSlot_k__BackingField=fitSlot;
        due=Clock.Elapsed.TotalSeconds+.6;
        return;
      }
      if(!VerifyFits())return;
      SlotController._CurrentSlot_k__BackingField=null;
   }
   Note("loaded "+EmdbCsvOverride.CurrentPath);
   if(EmdbCsvOverride.CurrentPath.Contains("Season2026")!=(year==2026))throw new Exception("wrong season");
   Note("Teams="+Call(Find("DatabaseKeeper"),"TeamCount"));
   var all=DataBase<DataTeams,DataTeam>.List.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
   var lines=new List<string>();
   for(int j=0;j<all.Count;j++){
      var t=all[j];var nick=(string)Call(Find("Bone22.Kits"),"Team",t);
      lines.Add(t.Id+"\t"+nick+"\t"+t.Name+"\t"+t.LogoKey);
      if(!System.Text.RegularExpressions.Regex.IsMatch(nick,"(?i)nemiga|mongol|falcon|vitality|pariv|^pari$"))continue;
      var ps=t.GetAllPlayers();
      for(int k=0;k<ps.Count;k++){var x=ps[k];lines.Add("P\t"+x.Id+"\t"+x.Nick+"\t"+x.PhotoKey+"\t"+x.IsCustomPhoto+"\t"+x.TeamId);}
   }
   File.WriteAllLines(Path.Combine(Output,"clubs"+year+".tsv"),lines);
   CareerStartYear.Apply(2026,null);
   Note("start "+new DateTime(GlobalValues.StartGameDate.Ticks));
   if(GlobalValues.StartGameDate.Year!=year)throw new Exception("wrong year");
   var previous=SlotController.CurrentSlot;
   if(!string.IsNullOrEmpty(previous))throw new Exception("not isolated menu");
   var testSlot="qa"+Guid.NewGuid().ToString("N").Substring(0,10);
   SlotController._CurrentSlot_k__BackingField=testSlot;
   Note("QA slot "+SlotController.GetCurrentSlotPath());
   try{
   Call(cal,"SchedPre");
   int expected=((System.Collections.IList)Field(cal,"_pending")).Count;Note("pending "+expected);
   Call(cal,"SchedPost");
   Note("created "+((System.Collections.IList)Field(cal,"_log")).Count);
   if(expected<100||((System.Collections.IList)Field(cal,"_log")).Count!=expected)throw new Exception("incomplete calendar");
   Note(year+" "+Call(cal,"Preview",year));
   }finally{SlotController._CurrentSlot_k__BackingField=previous;}
   ScreenCapture.CaptureScreenshot(Path.Combine(Output,"after"+year+".png"));
   if(step++==3){due=Clock.Elapsed.TotalSeconds+2;return;}
   Note("DONE");stage=-1; UnityEngine.Application.Quit();
 }
}
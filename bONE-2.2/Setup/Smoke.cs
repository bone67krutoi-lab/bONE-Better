using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
class Smoke {
 static void Need(bool b,string msg){if(!b)throw new Exception(msg);}
 static void Quiet(int percent,string label){}
 static void Capture(App form,string root,string name){
    Application.DoEvents();
    using(var b=new Bitmap(form.Width,form.Height)){
        form.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));
        b.Save(Path.Combine(root,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }
 }
 static void Wizard(string root,bool dark,string exe){
   string work=Path.Combine(root,"ui-"+Guid.NewGuid().ToString("N"));
   string game=Path.Combine(work,"Esports Manager 2026");
   string[] files={"EsportsManager.exe",@"EsportsManager_Data\globalgamemanagers",@"BepInEx\core\BepInEx.Unity.IL2CPP.dll",@"BepInEx\core\BepInEx.Core.dll","winhttp.dll","doorstop_config.ini",@"dotnet\coreclr.dll",@".bone-better-22\changes.tsv"};
   var dlls=new[]{"BepInEx/plugins/EMSkin.dll","BepInEx/emskin/EMSkinCore.dll"};
   string tag=dark?"":"-light";
   try{
    using(var form=new App(dark)){
       form.ShowInTaskbar=false;
       form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-16000,-16000);
       form.Opacity=0;form.Show();Capture(form,root,"window"+tag);
       form.next.PerformClick();form.path.Text=game;
       Need(form.page==1&&!form.next.Enabled,"invalid directory");
       for(int i=0;i<files.Length;i++){
           var f=Path.Combine(game,files[i]);Directory.CreateDirectory(Path.GetDirectoryName(f));File.WriteAllText(f,"test");
           if(i==1){
              form.path.Text="";form.path.Text=game;
              Need(form.next.Enabled&&!form.undo.Visible,"clean game");
              form.next.PerformClick();Need(form.page==2&&form.kit.Checked&&form.iam.Checked,"clean kit");
              Capture(form,root,"components"+tag);
              form.next.PerformClick();Need(form.page==3,"confirmation");
              form.back.PerformClick();form.back.PerformClick();Need(form.page==1,"back");
           }
       }
       form.path.Text="";form.path.Text=game;
       if(exe!="--preview"){
         using(var archive=System.IO.Compression.ZipFile.OpenRead(exe))
         foreach(var dll in dlls){
           var target=Path.Combine(game,dll);
           Directory.CreateDirectory(Path.GetDirectoryName(target));
           using(var input=archive.GetEntry("iam/"+dll).Open())
           using(var output=File.Create(target))input.CopyTo(output);
         }
         form.path.Text="";form.path.Text=game;
         Need(!form.iam.Checked,"IAMGRI installed");
       }
       Need(form.undo.Visible,"undo");
       form.next.PerformClick();Need(form.page==2&&!form.kit.Checked,"preserve");
       if(exe!="--preview"&&dark)Capture(form,root,"installed");
       form.kit.Checked=true;form.next.PerformClick();form.back.PerformClick();
       Need(form.page==2&&form.kit.Checked,"remember choice");
       form.kit.Checked=false;form.next.PerformClick();
       Need(form.page==3,"ready");
       form.ShowPage(4);Need(form.AcceptButton==null&&!form.next.Visible,"progress");
       form.Complete(false,"Мастер установил bONE Better 2.2 на ваш компьютер.");
       Need(form.page==5&&!form.back.Visible,"finish");
       form.next.PerformClick();Need(form.IsDisposed,"closed");
    }
   }finally{
     if(Directory.Exists(game)){
       foreach(var name in files.Concat(dlls))File.Delete(Path.Combine(game,name));
       foreach(var folder in Directory.GetDirectories(game,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))Directory.Delete(folder,false);
       Directory.Delete(game,false);Directory.Delete(work,false);
     }
   }
   Console.WriteLine("PASS wizard "+tag+" clean, existing loader, back, confirm, finish");
 }
 [STAThread] static void Main(string[] args){
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    Wizard(args[1],true,args[0]);Wizard(args[1],false,args[0]);
    if(args[0]=="--preview")return;
    if(args.Length==3&&args[2]=="--verify"){
       using(var pack=new Package(args[0],Quiet)){
          using(var archive=System.IO.Compression.ZipFile.OpenRead(args[0]))
          using(var reader=new StreamReader(archive.GetEntry("contents.sha256").Open()))
          using(var sha=System.Security.Cryptography.SHA256.Create()){
             string line;int n=0;
             while((line=reader.ReadLine())!=null){
               var fields=line.Split('\t');
               using(var item=archive.GetEntry(fields[1]).Open())
                 Need(BitConverter.ToString(sha.ComputeHash(item)).Replace("-","")==fields[0],fields[1]);
               n++;
             }
             Need(n==pack.Count,"manifest");Console.WriteLine("PASS EXE checksum and all "+n+" files");
          }
       }
       return;
    }
    var dir=Path.Combine(args[1],"roundtrip-"+Guid.NewGuid().ToString("N"));
    var data=Path.Combine(dir,"EsportsManager_Data");
    Directory.CreateDirectory(data);
    var marker=Path.Combine(dir,"EsportsManager.exe");var gam=Path.Combine(data,"globalgamemanagers");
    File.WriteAllText(marker,"temp");File.WriteAllText(gam,"temp");
    var old=Path.Combine(dir,Package.plugin);
    Directory.CreateDirectory(Path.GetDirectoryName(old));File.WriteAllText(old,"previous");
    var cfg=Path.Combine(dir,@"BepInEx\config\BepInEx.cfg");
    Directory.CreateDirectory(Path.GetDirectoryName(cfg));File.WriteAllText(cfg,"user");
    Console.WriteLine(dir);
    using(var pack=new Package(args[0],Quiet)){
        Console.WriteLine("Package checked "+pack.Count);
        bool refused=false;
        try{pack.Install(dir,false,false,Quiet);}catch(IOException e){refused=e.Message.Contains("ModKit");}
        Need(refused,"ModKit required");
        refused=false;
        try{pack.Install(dir,true,false,Quiet);}catch(IOException e){refused=e.Message.Contains("IAMGRI");}
        Need(refused,"IAMGRI required");
        int count=pack.Install(dir,true,true,Quiet); Console.WriteLine("Full "+count);
        Need(Package.HasKit(dir)&&File.ReadAllText(cfg)=="user","kit/config");
        Need(Package.Hash(old)=="604F206DFE466C48C19DCE590CA856E5C827BA9DDC04F421B15B05FA5C2F5590","plugin");
        Need(File.Exists(Path.Combine(dir,@"BepInEx\emskin\swap\jerseys.zip"))&&File.Exists(Path.Combine(dir,@"BepInEx\plugins\Bone.Faceit\faceit.bundle")),"art");
        Need(!Directory.GetFiles(dir,"*Check*.dll",SearchOption.AllDirectories).Any(x=>x.EndsWith("Bone22.Check.dll")),"QA");
        Need(Package.HasIam(dir),"IAMGRI detection");
        var custom=Path.Combine(dir,@"BepInEx\emskin\version.txt");
        var bytes=File.ReadAllBytes(custom);File.WriteAllText(custom,"custom");
        Need(pack.Install(dir,false,false,Quiet)==0&&File.ReadAllText(custom)=="custom","keep IAMGRI");
        File.WriteAllBytes(custom,bytes);
        Need(pack.Install(dir,false,false,Quiet)==0,"mod-only idempotent");
        Console.WriteLine("Mod only OK");
        Need(pack.Restore(dir,Quiet)==count,"rollback");
        Need(File.ReadAllText(old)=="previous"&&!Package.HasKit(dir)&&File.ReadAllText(cfg)=="user","restore original");
        Need(Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Length==4,"files after undo");
    }
    foreach(var f in new[]{old,cfg,marker,gam})File.Delete(f);
    foreach(var folder in Directory.GetDirectories(dir,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))Directory.Delete(folder,false);
    Directory.Delete(dir,false);
    Console.WriteLine("PASS full, mod only, missing kit, config, no changes on repeat, rollback");
 }
}
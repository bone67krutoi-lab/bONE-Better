using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;

internal sealed class Package : IDisposable {
 readonly FileStream binary;
 readonly ZipArchive zip;
 readonly Dictionary<string,string> ids=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,ZipArchiveEntry> entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> iamFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> loader=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 internal const string Title="bONE Better 2.2";
 internal const string plugin=@"BepInEx\plugins\IamgriBetter\Bone22.dll";
 const string store=".bone-better-22";
 internal int Count{get{return ids.Count;}}
 internal static string Hash(string path){
   using(var sha=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
 }
 static string At(string root,string relative){
   if(Path.IsPathRooted(relative)||relative.IndexOfAny(new[]{':','\t','\n','\r'})>=0||relative.Split('\\','/').Any(p=>String.IsNullOrEmpty(p)||p=="."||p==".."||p.EndsWith(".")||p.EndsWith(" ")))throw new InvalidDataException(relative);
   var pth=Path.GetFullPath(Path.Combine(root,relative));
   if(!pth.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(relative);
   for(string name=pth;name!=null;name=Path.GetDirectoryName(name)){
     if((File.Exists(name)||Directory.Exists(name))&&(File.GetAttributes(name)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка в пути установки. Выберите физическую папку игры.\n"+name);
   }
   return pth;
 }
 public Package(string path,Action<int,string> progress){
   binary=File.OpenRead(path);
   try{
     var buf=new byte[1024*1024];long n=binary.Length-32;
     using(var sha=SHA256.Create()){
       while(binary.Position<n){
         int r=binary.Read(buf,0,(int)Math.Min(buf.Length,n-binary.Position));
         if(r==0)throw new EndOfStreamException();
         sha.TransformBlock(buf,0,r,buf,0);
         progress((int)(10*binary.Position/n),"Проверка дистрибутива");
       }
       sha.TransformFinalBlock(buf,0,0);
       var end=new byte[32];
       if(binary.Read(end,0,end.Length)!=32||!sha.Hash.SequenceEqual(end))throw new InvalidDataException("Установщик повреждён. Скачайте его повторно.");
     }
     binary.Position=0;zip=new ZipArchive(binary,ZipArchiveMode.Read,false,Encoding.UTF8);
     using(var r=new StreamReader(zip.GetEntry("contents.sha256").Open())){
       string line;
       while((line=r.ReadLine())!=null){
         var fields=line.Split('\t');
         if(fields.Length!=2||fields[0].Length!=64)throw new InvalidDataException();
         var entry=zip.GetEntry(fields[1]);
         string relative=fields[1].Substring(4).Replace('/','\\');
         if(fields[1].StartsWith("kit/"))loader.Add(relative);
         else if(fields[1].StartsWith("iam/BepInEx/"))iamFiles.Add(relative);
         else if(!fields[1].StartsWith("mod/BepInEx/"))throw new InvalidDataException();
         entries.Add(relative,entry);ids.Add(relative,fields[0]);
       }
     }
     if(!iamFiles.Contains(core)||!iamFiles.Contains(skin)||!ids.ContainsKey(plugin)||!loader.Contains("winhttp.dll")||entries.Count+1!=zip.Entries.Count)throw new InvalidDataException();
   }catch{binary.Dispose();throw;}
 }
 public void Dispose(){zip.Dispose();binary.Dispose();}
 public static bool HasKit(string root){
   return new[]{@"BepInEx\core\BepInEx.Unity.IL2CPP.dll",@"BepInEx\core\BepInEx.Core.dll","winhttp.dll","doorstop_config.ini",@"dotnet\coreclr.dll"}.All(p=>File.Exists(Path.Combine(root,p)));
 }
 const string core=@"BepInEx\emskin\EMSkinCore.dll",skin=@"BepInEx\plugins\EMSkin.dll";
 internal static bool HasIam(string root){
   try{
      return File.Exists(Path.Combine(root,skin))&&File.Exists(Path.Combine(root,core))
        &&Hash(Path.Combine(root,skin))=="66DB5D46C96D52F2EC5AD5427CB3ACBE013C57639BE304FD82BDD663AD526AA9"
        &&Hash(Path.Combine(root,core))=="AE1AE597D1D0A6DBEE4C55391C90AE214731C9905D38B0E2F645734869BB3373";
   }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static void Closed(){
    if(Process.GetProcessesByName("EsportsManager").Length!=0)throw new IOException("Закройте Esports Manager 2026 перед продолжением.");
 }
 static string Root(string dir){
    var root=Path.GetFullPath(dir.Trim().Trim('"')).TrimEnd('\\');
    if(root.Length<4||!File.Exists(At(root,"EsportsManager.exe"))||!File.Exists(At(root,@"EsportsManager_Data\globalgamemanagers")))throw new IOException("Выберите папку Esports Manager 2026 с файлом EsportsManager.exe.");
    Closed();return root;
 }
 static void Conflicts(string root){
    string dir=At(root,@"BepInEx\plugins");
    if(!Directory.Exists(dir))return;
    var dirs=new Stack<string>();dirs.Push(dir);
    while(dirs.Count!=0){
      string sub=dirs.Pop();
      foreach(var d in Directory.EnumerateDirectories(sub)){
        if((File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)throw new IOException("В папке плагинов есть ссылка. "+d);
        dirs.Push(d);
      }
      foreach(var f in Directory.EnumerateFiles(sub,"*.dll")){
        string name=Path.GetFileName(f).ToLowerInvariant();
        if(name.Contains("reloaded")||name=="em26.history.dll"||name=="bone.faceit.dll"||name=="bone.surface.dll"||name=="bone22.check.dll"||
           (name=="bone22.dll"&&!f.Equals(Path.Combine(root,plugin),StringComparison.OrdinalIgnoreCase))||
           (name=="iamgribetter.dll"&&!f.Equals(Path.Combine(root,@"BepInEx\plugins\IamgriBetter\IamgriBetter.dll"),StringComparison.OrdinalIgnoreCase)))
          throw new IOException("Сначала отключите другой интерфейс или дубликат плагина.\n"+f);
      }
    }
 }
 internal static bool CanRestore(string root){return File.Exists(Path.Combine(root,store,"changes.tsv"));}
 internal int Install(string dir,bool kit,bool iam,Action<int,string> say){
   var root=Root(dir);Conflicts(root);
   if(!kit&&!HasKit(root))throw new IOException("Включите компонент EM26 ModKit + BepInEx.");
   if(!iam&&!HasIam(root))throw new IOException("Включите компонент IAMGRI 4.1.1.");
   var todo=new List<string>();long required=0;
   int done=0;
   foreach(var kv in ids){
      if((!kit&&loader.Contains(kv.Key))||(!iam&&iamFiles.Contains(kv.Key)))continue;
      var file=At(root,kv.Key);
      if(++done%240==0)say(10+done*18/ids.Count,"Проверка файлов игры");
      if(File.Exists(file)&&(file.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase)||Hash(file)==kv.Value))continue;
      if(Directory.Exists(file))throw new IOException("Путь к файлу занят папкой\n"+file);
      required+=entries[kv.Key].Length;
      todo.Add(kv.Key);
   }
   if(todo.Count==0)return 0;
   string backup=At(root,store);
   if(Directory.Exists(backup))throw new IOException("Есть резервная копия установки 2.2. Сначала выполните откат через этот установщик.");
   if(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace<required+128*1024*1024)throw new IOException("Недостаточно места на диске.");
   Closed();Directory.CreateDirectory(backup);
   string journal=At(backup,"changes.tsv");
   string tmp=At(backup,"writing.part");
   try{
     using(var w=new StreamWriter(new FileStream(journal,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(false))){
       for(int i=0;i<todo.Count;i++){
         var name=todo[i];var target=At(root,name);
         if(i%100==0||i==todo.Count-1)say(28+i*70/todo.Count,loader.Contains(name)?"EM26 ModKit и BepInEx":iamFiles.Contains(name)?"Установка IAMGRI 4.1.1":"Установка bONE Better 2.2");
         Directory.CreateDirectory(Path.GetDirectoryName(target));
         using(var input=entries[name].Open())using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))input.CopyTo(file);
         if(Hash(tmp)!=ids[name])throw new IOException("Ошибка контрольной суммы\n"+name);
         bool exists=File.Exists(target);
         string prev=exists?Hash(target):"-";
         w.WriteLine(i+"\t"+prev+"\t"+name);w.Flush();
         if(exists)File.Replace(tmp,target,At(backup,i+".old"));else File.Move(tmp,target);
       }
     }
     say(100,"Готово");return todo.Count;
   }catch{
     if(File.Exists(tmp))File.Delete(tmp);
     if(File.Exists(journal))Restore(root,say);
     throw;
   }
 }
 internal int Restore(string dir,Action<int,string> say){
   string root=Root(dir),backup=At(root,store),journal=At(backup,"changes.tsv");
   var lines=File.ReadAllLines(journal);
   for(int pass=0;pass<2;pass++){
     for(int i=lines.Length-1;i>=0;i--){
       if(i%100==0)say(10+45*pass+44*(lines.Length-i)/lines.Length,pass==0?"Проверка отката":"Возврат файлов");
       var t=lines[i].Split('\t');
       if(t.Length!=3||t[0]!=i.ToString()||!ids.ContainsKey(t[2]))throw new IOException("Повреждён журнал.");
       string dst=At(root,t[2]),old=At(backup,i+".old");
       bool exists=File.Exists(dst);
       string hash=exists?Hash(dst):"-";
       if(hash==t[1]&&!File.Exists(old))continue;
       if(exists&&hash!=ids[t[2]]){
          if(t[2].EndsWith(".cfg",StringComparison.OrdinalIgnoreCase)&&t[1]=="-")continue;
          throw new IOException("После установки файл изменился. Сохраните его отдельно перед откатом.\n"+t[2]);
       }
       if(t[1]!="-"&&(!File.Exists(old)||Hash(old)!=t[1]))throw new IOException("Повреждена резервная копия\n"+t[2]);
       if(pass==0)continue;
       if(t[1]!="-"){if(exists)File.Replace(old,dst,null);else File.Move(old,dst);}
       else if(exists)File.Delete(dst);
     }
   }
   File.Delete(journal);
   if(!Directory.EnumerateFileSystemEntries(backup).Any())Directory.Delete(backup);
   say(100,"Готово");return lines.Length;
 }
}
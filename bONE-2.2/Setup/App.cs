using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Text.RegularExpressions;
using Microsoft.Win32;

[assembly: AssemblyTitle("bONE Better 2.2")]
[assembly: AssemblyProduct("bONE Better 2.2")]
[assembly: AssemblyCompany("bONE")]
[assembly: AssemblyVersion("2.2.0.0")]
[assembly: AssemblyFileVersion("2.2.0.0")]

sealed class App : Form {
 static string FindGame(){
   string sub=@"steamapps\common\Esports Manager 2026";
   var dirs=new System.Collections.Generic.List<string>();
   dirs.Add(AppDomain.CurrentDomain.BaseDirectory);
   string steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath","") as string;
   if(!string.IsNullOrEmpty(steam)){
      dirs.Add(Path.Combine(steam,sub));
      try{foreach(Match m in Regex.Matches(File.ReadAllText(Path.Combine(steam,@"steamapps\libraryfolders.vdf")),"\"path\"\\s*\"([^\"]+)\""))dirs.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\",@"\"),sub));}catch(IOException){}catch(UnauthorizedAccessException){}
   }
   foreach(string s in dirs)if(File.Exists(Path.Combine(s,"EsportsManager.exe")))return s;
   return "";
 }
 readonly bool dark;
 readonly Color paper, surface, field, ink, edge;
 readonly Image banner, emblem;
 readonly Panel[] pages=new Panel[6];
 internal readonly Button next,back,undo;
 readonly Button cancel;
 internal readonly TextBox path;
 internal readonly CheckBox kit,iam;
 readonly Label found,dependency,progress,description,title;
 readonly TextBox summary;
 readonly ProgressBar bar;
 internal int page{get;private set;}
 bool busy;
 const int W=620,H=397;
 static bool DarkMode(){
   try{return (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)==0;}
   catch{return false;}
 }
 static Image Asset(string name){
    using(var s=typeof(App).Assembly.GetManifestResourceStream(name))
    using(var image=Image.FromStream(s))return new Bitmap(image);
 }
 protected override void Dispose(bool disposing){
   if(disposing){if(banner!=null)banner.Dispose();if(emblem!=null)emblem.Dispose();}
   base.Dispose(disposing);
 }
 T Put<T>(Control parent,T c,int x,int y,int w,int h) where T:Control {
   c.Bounds=new Rectangle(x,y,w,h);parent.Controls.Add(c);return c;
 }
 Label Txt(Control p,string s,int x,int y,int w,int h,bool bold=false,float size=9){
    var l=new Label{Text=s,UseMnemonic=false,BackColor=Color.Transparent};
    if(bold||size!=9)l.Font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular);
    return Put(p,l,x,y,w,h);
 }
 Button Btn(Control p,string s,int x,int y,int w){
    var b=Put(p,new Button{Text=s,UseVisualStyleBackColor=true},x,y,w,28);
    if(dark){
      b.FlatStyle=FlatStyle.Flat;b.BackColor=Color.FromArgb(52,52,52);
      b.FlatAppearance.BorderColor=Color.FromArgb(96,96,96);
      b.FlatAppearance.MouseOverBackColor=Color.FromArgb(69,69,69);
    }
    return b;
 }
 Panel Header(int id,string name,string hint){
    var body=pages[id];
    var top=Put(body,new Panel{BackColor=paper},0,0,W,74);
    Txt(top,name,27,13,494,21,true);
    Txt(top,hint,46,35,485,36);
    Put(top,new PictureBox{Image=emblem,SizeMode=PictureBoxSizeMode.Zoom},546,7,60,60);
    Put(body,new Panel{BackColor=edge},0,74,W,1);
    return body;
 }
 CheckBox Component(Panel parent,string name,int y,bool required){
    var check=Put(parent,new CheckBox{Text=name,AutoCheck=!required,TabStop=!required,Checked=required,BackColor=field,FlatStyle=dark?FlatStyle.Flat:FlatStyle.Standard},10,y,505,25);
    if(required)check.ForeColor=dark?Color.Silver:SystemColors.GrayText;
    return check;
 }
 internal App(bool? theme=null){
   SuspendLayout();
   dark=theme??DarkMode();
   paper=dark?Color.FromArgb(32,32,32):SystemColors.Window;
   surface=dark?Color.FromArgb(41,41,41):SystemColors.Control;
   ink=dark?Color.WhiteSmoke:SystemColors.ControlText;
   field=dark?Color.FromArgb(28,28,28):SystemColors.Window;
   edge=dark?Color.FromArgb(72,72,72):Color.FromArgb(205,205,205);
   Text="Установка — "+Package.Title;
   Font=new Font("Segoe UI",9);BackColor=surface;ForeColor=ink;
   AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(W,H+57);
   StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
   FormBorderStyle=FormBorderStyle.FixedSingle;
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   banner=Asset("Wizard");emblem=Asset(dark?"SmallDark":"Small");
   for(int i=0;i<pages.Length;i++)pages[i]=Put(this,new Panel{Visible=false},0,0,W,H);
   foreach(int i in new[]{0,5}){
      pages[i].BackColor=paper;
      Put(pages[i],new PictureBox{Image=banner,SizeMode=PictureBoxSizeMode.StretchImage},0,0,208,H);
   }
   Txt(pages[0],"Вас приветствует мастер установки bONE Better 2.2",232,24,367,95,true,15);
   Txt(pages[0],"Программа установит bONE Better 2.2 для Esports Manager 2026 на ваш компьютер.\r\n\r\nПеред продолжением закройте игру. Отключите другие сборки интерфейса и отдельный плагин Bone.Faceit.dll, если они установлены.\r\n\r\nНажмите «Далее», чтобы продолжить, или «Отмена», чтобы выйти из программы установки.",233,128,358,248);
   var p=Header(1,"Выбор папки установки","Куда следует установить bONE Better 2.2?");
   Txt(p,"Выберите папку Esports Manager 2026, в которой находятся файл EsportsManager.exe и каталог EsportsManager_Data.",44,103,530,48);
   path=Put(p,new TextBox{BackColor=field,ForeColor=ink},47,164,420,26);
   Btn(p,"&Обзор…",477,161,96).Click+=(s,e)=>{
     using(var dialog=new FolderBrowserDialog{Description="Выберите папку с EsportsManager.exe",ShowNewFolderButton=false,SelectedPath=Folder})
       if(dialog.ShowDialog(this)==DialogResult.OK)path.Text=dialog.SelectedPath;
   };
   found=Txt(p,"",44,204,530,56);
   undo=Btn(p,"Откатить 2.2",46,272,119);undo.Click+=(s,e)=>Start(true);
   Txt(p,"Для чистой установки потребуется около 1 ГБ свободного места.",44,352,534,34);
   p=Header(2,"Выбор компонентов","Какие компоненты следует установить?");
   Txt(p,"Выберите компоненты для установки и нажмите «Далее». Обязательные компоненты уже отмечены.",44,96,530,45);
   var list=Put(p,new Panel{BackColor=field,BorderStyle=BorderStyle.FixedSingle},47,147,526,108);
   Component(list,Package.Title,9,true);
   kit=Component(list,"EM26 ModKit 2.3 + BepInEx — установить / переустановить",40,false);
   iam=Component(list,"IAMGRI 4.1.1 — установить / переустановить",71,false);
   dependency=Txt(p,"",44,271,535,71);
   Txt(p,"Две базы .emdb входят в bONE и обновляются при любом выборе.",44,352,534,35);
   p=Header(3,"Всё готово к установке","Программа готова установить bONE Better 2.2 на ваш компьютер.");
   Txt(p,"Нажмите «Установить», чтобы начать установку, или «Назад», чтобы проверить или изменить параметры.",44,100,532,46);
   summary=Put(p,new TextBox{ReadOnly=true,Multiline=true,BackColor=field,ForeColor=ink,ScrollBars=ScrollBars.Vertical,TabStop=false},47,151,526,176);
   Txt(p,@"Для отката мастер сохранит копии заменённых файлов в папке .bone-better-22 в каталоге игры.",44,342,538,48);
   p=Header(4,"Выполнение операции","Пожалуйста, подождите до завершения работы мастера.");
   progress=Txt(p,"",44,119,535,46);
   bar=Put(p,new ProgressBar{Minimum=0,Maximum=100},47,171,526,24);
   title=Txt(pages[5],"",232,24,367,96,true,15);
   description=Txt(pages[5],"",233,128,359,176);
   Txt(pages[5],"Нажмите «Завершить», чтобы выйти из мастера.",233,324,357,56);
   Put(this,new Panel{BackColor=edge},0,H,W,1);
   back=Btn(this,"< &Назад",301,H+14,95);next=Btn(this,"&Далее >",398,H+14,104);cancel=Btn(this,"Отмена",512,H+14,94);
   back.Click+=(s,e)=>{if(!busy&&page>=1&&page<=3)ShowPage(page-1);};
   next.Click+=(s,e)=>Advance();
   cancel.Click+=(s,e)=>Close();
   FormClosing+=(s,e)=>e.Cancel=busy;
   path.TextChanged+=(s,e)=>Detect();path.Text=FindGame();Detect();
   ShowPage(0);ResumeLayout(false);
 }
 string Folder{get{return path.Text.Trim().Trim('"');}}
 bool Detected(){
    try{return Path.IsPathRooted(Folder)&&File.Exists(Path.Combine(Folder,"EsportsManager.exe"))&&File.Exists(Path.Combine(Folder,@"EsportsManager_Data\globalgamemanagers"));}
    catch(ArgumentException){return false;}
 }
 void Detect(){
    bool ok=Detected();
    undo.Visible=ok&&Package.CanRestore(Folder);
    found.Text=!ok?"Укажите каталог установленной игры.":Package.CanRestore(Folder)?"Игра найдена. Доступен откат предыдущей установки bONE Better 2.2.":"Игра найдена. Нажмите «Далее», чтобы выбрать компоненты.";
    bool has=ok&&Package.HasKit(Folder);
    kit.Checked=!has;
    bool foundIam=ok&&Package.HasIam(Folder);
    iam.Checked=!foundIam;
    dependency.Text=(has?"ModKit и BepInEx найдены.":"Требуется установка ModKit и BepInEx.")+"\r\n"+
       (foundIam?"IAMGRI 4.1.1 найден.":"Требуется установка IAMGRI 4.1.1.")+"\r\nДля переустановки найденных компонентов отметьте их в списке." ;
    if(page==1)next.Enabled=ok;
 }
 void Advance(){
    if(busy)return;
    switch(page){
      case 0:ShowPage(1);break;
      case 1:if(Detected())ShowPage(2);else Detect();break;
      case 2:
        if(!kit.Checked&&!Package.HasKit(Folder)){
           MessageBox.Show(this,"Отметьте EM26 ModKit + BepInEx или выберите папку игры с установленным загрузчиком.",Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
           return;
        }
        if(!iam.Checked&&!Package.HasIam(Folder)){
           MessageBox.Show(this,"Отметьте IAMGRI 4.1.1 или выберите папку с установленной версией 4.1.1.",Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
           return;
        }
        ShowPage(3);break;
      case 3:Start(false);break;
      case 5:Close();break;
    }
 }
 internal void ShowPage(int id){
    if(id==3)summary.Text="Папка установки\r\n    "+Folder+"\r\n\r\nКомпоненты\r\n    "+Package.Title+"\r\n    IAMGRI 4.1.1"+(iam.Checked?" — установить":" — сохранить текущие файлы")+"\r\n    EM26 ModKit + BepInEx"+(kit.Checked?" — установить версию из комплекта":" — сохранить текущие файлы");
    SuspendLayout();pages[page].Visible=false;page=id;pages[page].Visible=true;
    back.Visible=id>=1&&id<=3;
    cancel.Visible=id!=5;cancel.Enabled=id!=4;
    next.Visible=id!=4;next.Enabled=id!=1||Detected();
    next.Text=id==3?"&Установить":id==5?"&Завершить":"&Далее >";
    next.Left=id==5?512:398;
    AcceptButton=id==4?null:next;CancelButton=id>=4?null:cancel;
    ResumeLayout(false);
    if(id==1){path.Select();path.SelectAll();}else if(id!=4)next.Select();
 }
 internal void Complete(bool rollback,string msg){
    title.Text=rollback?"Откат bONE Better 2.2 завершён":"Завершение установки bONE Better 2.2";
    description.Text=msg+(rollback?"":"\r\n\r\nЗапустите игру через Steam. После установки ModKit первый запуск может занять несколько минут.\r\n\r\nДля отката снова откройте этот установщик и выберите ту же папку игры.");
    ShowPage(5);
 }
 void Start(bool rollback){
    if(busy)return;
    string folder=Folder;
    if(!Detected()){ShowPage(1);Detect();return;}
    bool withKit=kit.Checked,withIam=iam.Checked;
    if(rollback&&MessageBox.Show(this,"Вернуть заменённые файлы и убрать добавленные файлы 2.2?\n\n"+folder,Text,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
    busy=true;progress.Text=rollback?"Подготовка отката…":"Подготовка к установке…";bar.Value=0;ShowPage(4);
    int prior=-1;
    ThreadPool.QueueUserWorkItem(delegate{
      string msg;bool ok=false;
      try{
        Action<int,string> report=(v,t)=>{if(prior==v)return;prior=v;BeginInvoke((Action)delegate{bar.Value=v;progress.Text=t+"     "+v+"%";});};
        using(var pack=new Package(Application.ExecutablePath,report)){
           int n=rollback?pack.Restore(folder,report):pack.Install(folder,withKit,withIam,report);
           msg=rollback?"Файлы предыдущей установки восстановлены.":n==0?"Все выбранные файлы уже установлены.":"Мастер установил bONE Better 2.2 на ваш компьютер.";
        }
        ok=true;
      }catch(Exception ex){msg=ex.GetBaseException().Message;}
      BeginInvoke((Action)delegate{
        busy=false;
        if(ok)Complete(rollback,msg);
        else{ShowPage(1);Detect();MessageBox.Show(this,msg,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
      });
    });
 }
 [STAThread] static void Main(){
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    Application.Run(new App());
 }
}
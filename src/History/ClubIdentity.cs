using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Buffers.Binary;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
namespace IamgriBetter.History;
internal static class ClubIdentity {
    static EmSkinUi ui;
    static GameObject launch,panel,academyKit,academyClose;
    static List<IntPtr> actions=new();
    static string edited,viewed;
    static TMP_InputField full,shortName,accent;
    static TMP_Text selectedFile;
    static string logoPath;
    static TMP_Text status;
    internal static void Attach(EmSkinUi b,Harmony h){
        ui=b;BadgeColours.Attach(b,h);
        h.Patch(AccessTools.Method(b.Type("PhotoSwap"),"KitClub"),postfix:new HarmonyMethod(typeof(ClubIdentity),nameof(PreserveKit)));var type=b.Type("ClubPage");
        h.Patch(AccessTools.Method(type,"FillHeader"),postfix:new HarmonyMethod(typeof(ClubIdentity),nameof(Header)));
        h.Patch(AccessTools.Method(type,"Teardown"),prefix:new HarmonyMethod(typeof(ClubIdentity),nameof(Close)));
        h.Patch(AccessTools.Method(type,"Select"),prefix:new HarmonyMethod(typeof(ClubIdentity),nameof(Close)));
    }
    static DataTeam Viewed()=>ui.Static("ClubPage","_team") as DataTeam;
    static bool Own(DataTeam t)=>t!=null && (GlobalValues.TeamId==t.Id || GlobalValues.DataTeam?.GetAcademyTeam()?.Id==t.Id);
    static void Header(){
        var root=ui.Static("ClubPage","_root") as GameObject;
        var team=Viewed();if(root==null)return;
        if(viewed!=team?.Id){Close();viewed=team?.Id;}
        bool own=Own(team);
        if(launch==null || launch.transform.parent!=root.transform){
            var b=ui.Call("ClubPage","NewBtn",root.transform,"ClubIdentity",ModLocale.Pick("Название и логотип","Name & logo"),false,(Action)(()=>Open(Viewed())));
            launch=EmSkinUi.Field<GameObject>(b,"Go");
            academyKit=AcademyButton(root,"AcademyKit",ModLocale.Pick("Редактор формы","Kit editor"),false);
            academyClose=AcademyButton((GameObject)ui.Static("ClubPage","_card"),"AcademyClose",ModLocale.Pick("Закрыть академию","Close academy"),true);
        }
        bool academy=own && team.Id!=GlobalValues.TeamId;
        launch.SetActive(own);
        academyKit.SetActive(academy);
        academyClose.SetActive(academy);
        if(panel!=null)panel.transform.SetAsLastSibling();
        if(own){
            float w=(float)ui.Static("ClubPage","_w");
            ui.Call("Look","PlaceTabs",ui.Static("ClubPage","_tabs"),0f,420f,w-384f,38f);
            ui.Place(launch,w-376,420,165,38);
            if(academy){
                ui.Place(academyKit,w-201,420,181,38);
                var squad=((Array)ui.Static("ClubPage","_btns")).GetValue(0);
                float squadX=EmSkinUi.Field<float>(squad,"X");
                ui.Place(academyClose,squadX-180f,188f,170f,40f);
            }
        }
    }
    static void Close(){ui.Forget(actions);if(panel!=null){panel.SetActive(false);UnityEngine.Object.Destroy(panel);}panel=null;}
    static void Open(DataTeam t){
        Close();if(!Own(t))return;
        edited=t.Id;
        var root=(GameObject)ui.Static("ClubPage","_root");
        panel=ui.New("IdentityForm",root.transform);ui.Inset(panel,0,0,470,0);
        ui.Dress(panel,ui.Colour("PanelBg"),ui.Colour("Line")).raycastTarget=true;
        try{
            full=Field(ModLocale.Pick("Полное название","Full name"),t.Name,18,64);
            shortName=Field(ModLocale.Pick("Краткое название","Short name"),t.Nick,88,24,20,310);
            accent=Field(ModLocale.Pick("Цвет команды · #RRGGBB","Team color · #RRGGBB"),t.HexColor,88,7,342,160);
            var picker=ui.Call("GearKit","Button",panel.transform,"Palette",ModLocale.Pick("Палитра…","Palette…"),14f,false,(Action)(()=>{
                try { var color=AccentPicker.Select(accent.text);if(color!=null)accent.text=color; }
                catch(Exception e){status.text=ModLocale.Pick("Не удалось открыть палитру","Failed to open palette");BetterPlugin.Instance.Log.LogWarning(e.Message);}
            }),actions);
            ui.Call("GearKit","PlaceButton",picker,512f,114f,128f,38f);
            logoPath=null;
            var caption=ui.Text(panel,"LogoCaption",ModLocale.Pick("Логотип","Logo"),14,true,ui.Colour("SoftText"));
            ui.Place(caption,20,158,620,24);
            Btn(ModLocale.Pick("Выбрать PNG…","Choose PNG…"),20,ChooseLogo,184);
            selectedFile=ui.Text(panel,"LogoFile",ModLocale.Pick("Файл не выбран","No file selected"),14,false,ui.Colour("SoftText"));
            ui.Place(selectedFile,180,184,460,36);
            status=ui.Text(panel,"Status","",14,false,ui.Colour("SoftText"));ui.Place(status,20,288,690,32);
            Btn(ModLocale.Pick("Сохранить","Save"),20,Save);
            Btn(ModLocale.Pick("Закрыть","Close"),176,Close);
            var other=t.Id==GlobalValues.TeamId?GlobalValues.DataTeam.GetAcademyTeam():GlobalValues.DataTeam;
            if(other!=null && other.Id!=t.Id)Btn(other.Id==GlobalValues.TeamId?ModLocale.Pick("Основной клуб","Main club"):ModLocale.Pick("Академия","Academy"),332,()=>Open(other));

        }catch{Close();throw;}
    }
    static GameObject AcademyButton(GameObject root,string name,string caption,bool close){
        var button=ui.Call("ClubPage","NewBtn",root.transform,name,caption,false,(Action)(()=>AcademyAction(close)));
        return EmSkinUi.Field<GameObject>(button,"Go");
    }
    static void AcademyAction(bool close){
        var org=ui.Static("ClubPage","_org") as OrganizationWindow;
        if(org==null || !Own(org._team) || org._team.Id==GlobalValues.TeamId || org._team.Id!=Viewed()?.Id)return;
        Close();
        if(close)org.OnDeleteAcademyClick();else org.OpenKitEditor();
    }
    static TMP_InputField Field(string label,string value,int y,int limit,int x=20,int width=620){
        var txt=ui.Text(panel,"Caption",label,14,true,ui.Colour("SoftText"));ui.Place(txt,x,y,width,24);
        var box=ui.New("ClubNameInput",panel.transform,false);
        var bg=ui.Dress(box,ui.Colour("Well"),ui.Colour("Line"));bg.raycastTarget=true;
        var viewport=ui.New("TextArea",box.transform);
        var valueText=ui.Text(viewport,"Value","",14,false,0xffffffff);
        var input=box.AddComponent<TMP_InputField>();
        input.targetGraphic=bg;input.textViewport=viewport.GetComponent<RectTransform>();
        input.textComponent=valueText;input.fontAsset=valueText.font;
        box.SetActive(true);
        ui.Place(input.gameObject,x,y+26,width,34);
        ui.Inset(input.textViewport.gameObject,10,10,1,1);
        var text=input.textComponent;
        ui.Inset(text.gameObject,0,0,0,0);
        text.margin=Vector4.zero;
        text.alignment=TextAlignmentOptions.MidlineLeft;
        input.lineType=TMP_InputField.LineType.SingleLine;
        input.characterLimit=limit;
        input.text=value??"";
        input.caretPosition=0;
        input.ForceLabelUpdate();
        return input;
    }
    static void Btn(string title,int x,Action click,float y=243f){
        var b=ui.Call("GearKit","Button",panel.transform,"Action",title,14f,false,click,actions);
        ui.Call("GearKit","PlaceButton",b,(float)x,y,148f,36f);
    }
    static void ChooseLogo(){
        try{
            var path=LogoPicker.Select();
            if(path==null)return;
            logoPath=path;
            selectedFile.text=Path.GetFileName(path);
            status.text="";
        }catch(Exception e){status.text=ModLocale.Pick("Не удалось открыть окно выбора файла","Failed to open file dialog");BetterPlugin.Instance.Log.LogWarning(e.Message);}
    }
    static void RefreshIdentity(DataTeam team,bool changedLogo){
        if(changedLogo){
            foreach(var page in new[]{"ClubPage","SquadBanner","HomePage","Sidebar"}){
                var kit=ui.Static(page,"_logos");
                if(kit==null || EmSkinUi.Field(kit,"_all") is not IEnumerable slots)continue;
                foreach(var slot in slots){
                    if(!Equals(EmSkinUi.Field(slot,"Type"),ImageLoaderType.TEAM) ||
                        !Equals(EmSkinUi.Field(slot,"For"),team.Id))continue;
                    ui.CallOn(kit,"Set",slot,null);
                    ui.CallOn(kit,"Set",slot,team.Id);
                }
            }
        }
        AccessTools.Field(ui.Type("SquadBanner"),"_key").SetValue(null,null);
        if(ui.Static("SquadBanner","_root") is GameObject banner && banner!=null &&
            ui.Static("SquadBanner","_win") is SquadWindow win && win!=null)
            ui.Call("SquadBanner","Fill");
        if(ui.Static("HomePage","_ranking") is IEnumerable rows){
            foreach(var row in rows)
                if(Equals(EmSkinUi.Field(row,"Id"),team.Id))EmSkinUi.Set(row,"Name",team.Nick);
            ui.Call("HomePage","FillRanking");
        }
        if(team.Id==GlobalValues.TeamId){
            var native=GameObject.Find("Canvas/MainWindows/TopMenu/logoOrg/Text (TMP) (1)");
            var label=native==null?null:native.GetComponent<TMP_Text>();
            if(label!=null)label.text=team.Nick;
            if(ui.Static("Sidebar","_crestTeam") is TMP_Text crest && crest!=null)ui.Call("Sidebar","Crest");
        }
    }
    const string KitKey = "better-club-kit:";
    static void RememberKit(DataTeam team)
    {
        if (ui.Static("PhotoSwap", "_clubs") is not IDictionary clubs) return;
        var kit = ui.Call("PhotoSwap", "KitClub", team, team.Nick) as string;
        if (string.IsNullOrEmpty(kit) || !clubs.Contains(kit)) return;
        var keys = team.SentContractExpiryKeys ??= new();
        foreach (var key in keys)
            if (key?.StartsWith(KitKey, StringComparison.Ordinal) == true) return;
        keys.Add(KitKey + kit);
    }

    static void PreserveKit(DataTeam __0, ref string __result)
    {
        if (__0 == null || ui.Static("PhotoSwap", "_clubs") is not IDictionary clubs) return;
        if (!string.IsNullOrEmpty(__result) && clubs.Contains(__result)) return;
        var keys = __0.SentContractExpiryKeys;
        if (keys != null)
            foreach (var key in keys)
                if (key?.StartsWith(KitKey, StringComparison.Ordinal) == true && clubs.Contains(key[KitKey.Length..]))
                {
                    __result = key[KitKey.Length..];
                    return;
                }
        string id = __0.Id;
        if (!string.IsNullOrEmpty(id) && clubs.Contains(id)) __result = id;
    }

    static void Save(){
        try{
            var t=DataBase<DataTeams,DataTeam>.Get(edited);
            if(!Own(t)||!Own(Viewed())){Close();return;}
            string n=full.text.Trim(),nick=shortName.text.Trim();
            if(n.Length==0 || nick.Length==0 || (n+nick).IndexOfAny(new[]{'<','>','\r','\n'})>=0){status.text=ModLocale.Pick("Проверь названия клуба","Check club names");return;}
            string hex=accent.text.Trim().TrimStart('#');
            bool recolor=accent.text.Trim()!=(t.HexColor??"");
            if(recolor && (hex.Length!=6 || !uint.TryParse(hex,System.Globalization.NumberStyles.HexNumber,null,out _))){status.text=ModLocale.Pick("Нужен цвет в формате #RRGGBB","Color must be #RRGGBB");return;}
            string path=logoPath;
            if(path!=null){
                string dir=Path.Combine(BepInEx.Paths.BepInExRootPath,"emskin","teamlogos");
                byte[] bytes;
                using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(stream.Length>8*1024*1024){status.text=ModLocale.Pick("Размер PNG превышает 8 МБ","PNG exceeds 8 MB");return;}
                    using var reader=new BinaryReader(stream);
                    bytes=reader.ReadBytes((int)stream.Length);
                }
                if(bytes.Length<33 || !bytes.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ||
                    BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16,4)) is 0 or >4096 ||
                    BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20,4)) is 0 or >4096){status.text=ModLocale.Pick("Нужен PNG до 4096 × 4096","PNG up to 4096 × 4096 required");return;}
                var tex=new Texture2D(2,2);try{if(!ImageConversion.LoadImage(tex,bytes,true)){status.text=ModLocale.Pick("Не удалось открыть PNG","Failed to read PNG");return;}}finally{UnityEngine.Object.Destroy(tex);}
                var key="better-"+Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                Directory.CreateDirectory(dir);var dest=Path.Combine(dir,key+".png");
                if(!File.Exists(dest))File.WriteAllBytes(dest,bytes);
                lock(ui.Static("ImageOverrides","_lock"))((IDictionary)ui.Static("ImageOverrides","_dirs")).Remove(dir);
                t.LogoKey=key;t.IsCustomPhoto=false;
                ((IDictionary)ui.Static("LogoKit","_cache")).Remove(((int)ImageLoaderType.TEAM)+":"+t.Id);
            }
            RememberKit(t);
            t.Name=n;t.Nick=nick;
            if(recolor){
                t.HexColor="#"+hex.ToUpperInvariant();
                ((IDictionary)ui.Static("Theme","_teamCols")).Clear();
                AccessTools.Field(ui.Type("Theme"),"_clubId").SetValue(null,null);
                BadgeColours.Invalidate(t.Id);
            }
            if(t.IsAcademy)GlobalValues.DataTeam.AcademyTeamName=n;
            RefreshIdentity(t,path!=null || recolor);
            ui.Call("ClubPage","FillHeader");status.text=ModLocale.Pick("Изменения применены","Changes applied");logoPath=null;selectedFile.text=ModLocale.Pick("Файл не выбран","No file selected");
        }catch(FileNotFoundException){status.text=ModLocale.Pick("Выбранный файл больше не найден","Selected file no longer found");}
        catch(UnauthorizedAccessException){status.text=ModLocale.Pick("Нет доступа к файлу или папке логотипов","No access to file or logo folder");}
        catch(Exception e){status.text=ModLocale.Pick("Не удалось сохранить изменения","Failed to save changes");BetterPlugin.Instance.Log.LogWarning("[Better/Club] "+e.Message);}
    }
}



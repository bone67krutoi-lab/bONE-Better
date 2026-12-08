using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IamgriBetter.History;
internal static partial class PlayerPortrait
{
    static GameObject editor;
    static DataPlayer editing;
    static int editorPage;
    static readonly Dictionary<string,Sprite> customSprites=new(StringComparer.Ordinal);
    static readonly List<IntPtr> editorClicks=new();
    static void DrawGear(GameObject parent)
    {
        var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);
        var pixels=new Color[4096];
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            float dx=x-31.5f,dy=y-31.5f,r=Mathf.Sqrt(dx*dx+dy*dy);
            float angle=Mathf.Atan2(dy,dx);
            float edge=Mathf.Cos(angle*8)>0.25f?26:21;
            pixels[y*64+x]=r>=9 && r<=edge?new Color(.82f,.83f,.88f,1):Color.clear;
        }
        tex.SetPixels(pixels);tex.Apply();
        var icon=ui.New("PortraitSettingsGear",parent.transform);
        ui.Place(icon,6,6,20,20);
        var image=icon.AddComponent<Image>(); image.sprite=Sprite.Create(tex,new Rect(0,0,64,64),new Vector2(.5f,.5f));image.raycastTarget=false;
    }
    static Sprite CustomSprite(DataPlayer player)
    {
        string key=player.PhotoKey;
        if(Originals().TryGetValue(player.Id+":custom",out var saved)){key=saved;player.PhotoKey=saved;player.IsCustomPhoto=true;}
        if(key==null || !key.StartsWith(Prefix,StringComparison.Ordinal) || key.Length!=Prefix.Length+64)return null;
        if(customSprites.TryGetValue(key,out var found) && found!=null)return found;
        string path=Path.Combine(Dir,key+".png");
        if(!File.Exists(path) || new FileInfo(path).Length>8*1024*1024)return null;
        byte[] bytes=File.ReadAllBytes(path);
        if(bytes.Length<33 || System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(bytes)!=0x89504e470d0a1a0aUL)return null;
        var tex=new Texture2D(2,2);
        if(!ImageConversion.LoadImage(tex,bytes,true)){UnityEngine.Object.Destroy(tex);return null;}
        var art=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f));
        customSprites[key]=art;return art;
    }
    static void OpenEditor()
    {
        editing=ui.Call("PlayerMain","Player") as DataPlayer;
        if(editing==null)return;
        editorPage=0;BuildEditor();
    }
    static void Label(GameObject parent,string name,string text,float x,float y,float width,float height,int size,bool bold=false)
    {
        var label=ui.Text(parent,name,text,size,bold,0xE8E8EDFFu,TextAlignmentOptions.MidlineLeft);
        ui.Place(label.gameObject,x,y,width,height);label.raycastTarget=false;
    }
    static GameObject EditorButton(GameObject parent,string title,float x,float y,float w,float h,Action action)
    {
        var box=ui.New("PortraitEditor-"+title,parent.transform);ui.Place(box,x,y,w,h);
        var bg=ui.Dress(box,0x282E38F0u,0x73778188u,8);
        Label(box,"Label",title,12,0,w-24,h,16,true);
        bg.raycastTarget = true;
        var button = box.AddComponent<Button>();
        button.targetGraphic = bg;
        button.onClick.AddListener(Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(action));
        return box;
    }
    static void BuildEditor()
    {
        if(editor!=null)UnityEngine.Object.Destroy(editor);
        var header=ui.Static("PlayerMain","_header") as GameObject;
        var canvas=header?.GetComponentInParent<Canvas>();if(canvas==null)return;
        editor=ui.New("PortraitEditor",canvas.transform);
        var rect=editor.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        // The visible dialog handles input. The decoration outside it leaves sidebar navigation usable.
        ui.Dress(editor,0x080A10D9u,0,0).raycastTarget=false;
        var sheet=ui.New("PortraitEditorSheet",editor.transform);
        var rt=sheet.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);rt.anchoredPosition=Vector2.zero;rt.sizeDelta=new Vector2(940,600);
        ui.Dress(sheet,0x22262FFfu,0x71757CFFu,14).raycastTarget = true;
        Label(sheet,"Title",ModLocale.Pick("Портрет · ","Portrait · ")+editing.Nick,26,18,760,36,26,true);
        Label(sheet,"Subtitle",ModLocale.Pick("Выберите форму или загрузите собственное фото","Choose a kit or upload your own photo"),26,58,830,28,16);
        EditorButton(sheet,ModLocale.Pick("Закрыть","Close"),802,22,112,34,()=>editor.SetActive(false));
        var team=string.IsNullOrEmpty(editing.TeamId)?null:DataBase<DataTeams,DataTeam>.Get(editing.TeamId);
        var variants=(team==null && !TesterPlayers.IsTester(editing))?Array.Empty<string>():StickerPortrait.Jerseys(ui,editing,team);
        if (variants.Length == 0) Label(sheet, "NoKits", ModLocale.Pick("В библиотеке нет подходящей формы. Можно загрузить фото.", "No compatible kit in the library. You can upload a photo."), 26, 120, 860, 40, 16);
        for(int slot=0;slot<3;slot++){
            int index=editorPage*3+slot;if(index>=variants.Length)break;
            string donor=variants[index];
            var card=EditorButton(sheet,ModLocale.Pick("Вариант ","Variant ")+(index+1),26+slot*296,102,280,350,()=>SelectJersey(donor));
            var label=card.transform.Find("Label");if(label!=null)ui.Place(label.gameObject,14,300,252,42);
            var art=ui.New("Preview",card.transform);ui.Place(art,12,12,256,280);
            var image=art.AddComponent<Image>();image.preserveAspect=true;image.raycastTarget=false;image.color=Color.clear;
            var portrait=GetRender(editing,Key(editing)+"|preview|"+donor,donor,true);
            if (portrait?.Sprite != null)
            {
                image.sprite = portrait.Sprite;
                image.color = Color.white;
            }
            else
            {
                card.GetComponent<Button>().interactable = false;
                Label(card, "Unavailable", ModLocale.Pick("Фото недоступно", "Photo unavailable"), 14, 135, 250, 38, 16);
            }
        }
        EditorButton(sheet,ModLocale.Pick("Загрузить фото PNG","Upload PNG photo"),26,476,280,62,UploadPortrait);
        EditorButton(sheet,ModLocale.Pick("Исходный вариант","Original look"),322,476,280,62,()=>SelectJersey(null));
        if(editorPage>0)EditorButton(sheet,ModLocale.Pick("‹ Назад","‹ Back"),618,476,136,62,()=>{editorPage--;BuildEditor();});
        if((editorPage+1)*3<variants.Length)EditorButton(sheet,ModLocale.Pick("Ещё ›","More ›"),770,476,136,62,()=>{editorPage++;BuildEditor();});
        Label(sheet,"Footer",ModLocale.Pick("Выбор сохраняется и применяется в карточках игрока","Selection is saved and applied on player cards"),26,552,860,28,14);
    }
    static Dictionary<string,string> originals;
    static Dictionary<string,string> Originals(){ if(originals!=null)return originals;try{originals=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(SettingsPath+".originals.json"));}catch{originals=new();}return originals; }
    static void SelectJersey(string donor)
    {
        var prefs=Preferences();string key=Key(editing);
        if (donor != null && GetRender(editing, key, donor, true)?.Sprite == null) return;
        if(editing.PhotoKey?.StartsWith(Prefix,StringComparison.Ordinal)==true && Originals().TryGetValue(editing.Id,out var original)){editing.PhotoKey=original;editing.IsCustomPhoto=false;}
        Originals().Remove(editing.Id+":custom");File.WriteAllText(SettingsPath+".originals.json",JsonSerializer.Serialize(originals));
        if(donor==null)prefs.Remove(key);else prefs[key]=donor;
        string tmp=SettingsPath+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(prefs));File.Move(tmp,SettingsPath,true);
        IndexSelectedPlayers();renders.Remove(key);waiting.Remove(key);
        Refresh(editing);editor.SetActive(false);
    }
    static void UploadPortrait()
    {
        string file=LogoPicker.Select(ModLocale.Pick("Выберите портрет игрока PNG","Select player portrait PNG"));if(file!=null)ImportPortrait(file);
    }
    static void ImportPortrait(string file)
    {
        if(new FileInfo(file).Length>8*1024*1024){notice.text=ModLocale.Pick("PNG должен быть меньше 8 МБ","PNG must be under 8 MB");return;}
        byte[] bytes=File.ReadAllBytes(file);
        string key=Prefix+Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        // Validate the image before changing the player's persistent record.
        if(!Load(key,bytes)){notice.text=ModLocale.Pick("Не удалось прочитать PNG","Failed to read PNG");return;}
        Directory.CreateDirectory(Dir);File.WriteAllBytes(Path.Combine(Dir,key+".png"),bytes);
        if(editing.PhotoKey?.StartsWith(Prefix,StringComparison.Ordinal)!=true){Originals()[editing.Id]=editing.PhotoKey;File.WriteAllText(SettingsPath+".originals.json",JsonSerializer.Serialize(originals));}
        editing.PhotoKey=key;editing.IsCustomPhoto=true;Originals()[editing.Id+":custom"]=key;File.WriteAllText(SettingsPath+".originals.json",JsonSerializer.Serialize(originals));
        Preferences().Remove(Key(editing));
        File.WriteAllText(SettingsPath,JsonSerializer.Serialize(choices));IndexSelectedPlayers();
        Refresh(editing);SetSprite(CustomSprite(editing));editor.SetActive(false);
    }
}





using System;
using System.Collections;
using System.IO;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Issue=IamgriBetter.History.PlayerAutographs.Issue;
using HarmonyLib;
using Il2CppInterop.Runtime;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class PlayerPortrait
{
    const string Prefix="better-portrait-";
    static EmSkinUi ui;
    static GameObject button;
    static TMP_Text notice;
    static Texture2D texture;
    static Sprite sprite;
    static string cached;
    sealed record Render(string Donor, StickerPortrait Portrait);
    static readonly Dictionary<string, Render> renders = new();
    static readonly Dictionary<string, DataPlayer> waiting = new();
    static readonly List<KeyValuePair<string,DataPlayer>> polling=new();
    static Type nativeChoiceType;
    static float nextCheck;
    static string SettingsPath => Path.Combine(BepInEx.Paths.ConfigPath,"iamgri-better-jerseys.json");
    static Dictionary<string,string> choices;
    static readonly HashSet<string> selectedPlayers = new(StringComparer.Ordinal);
    sealed class PlayerSlot
    {
        internal WeakReference<object> Slot, Kit;
        internal IntPtr Applied;
    }
    static readonly ConditionalWeakTable<object, PlayerSlot> playerSlots = new();
    static readonly List<PlayerSlot> boundSlots = new();
    static int nextSlotSweep;
    static System.Reflection.MethodInfo setSlot, setSlotSprite;
    static string Dir=>Path.Combine(BepInEx.Paths.BepInExRootPath,"emskin","photos");

    internal static void Attach(EmSkinUi bridge,Harmony h){
        ui=bridge;
        renders.Clear();
        waiting.Clear();
        h.Patch(AccessTools.Method(ui.Type("PlayerMain"),"FillHeader"),postfix:new HarmonyMethod(typeof(PlayerPortrait),nameof(Header)));
        var want=AccessTools.Method(ui.Type("PhotoSwap"),"Want",new[]{typeof(DataPlayer)});
        nativeChoiceType=Nullable.GetUnderlyingType(want.ReturnType);
        var selected=AccessTools.Method(typeof(PlayerPortrait),nameof(SelectedLook)).MakeGenericMethod(want.ReturnType);
        h.Patch(want,prefix:new HarmonyMethod(selected));
        h.Patch(want,postfix:new HarmonyMethod(typeof(PlayerPortrait).GetMethod(nameof(CurrentClubLook),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).MakeGenericMethod(want.ReturnType)));
        h.Patch(AccessTools.Method(ui.Type("LogoKit"),"Show"),
            prefix:new HarmonyMethod(typeof(PlayerPortrait),nameof(ApplySelectedPortrait)));
        var logoKit = ui.Type("LogoKit");
        setSlot = AccessTools.Method(logoKit,"Set");
        setSlotSprite = AccessTools.Method(logoKit,"SetSprite");
        boundSlots.Clear();
        nextSlotSweep = 512;
        h.Patch(setSlot,
            prefix:new HarmonyMethod(typeof(PlayerPortrait),nameof(SetPlayerSlot)));
        h.Patch(AccessTools.Method(typeof(CustomAssetOverride),"TryLoadOverride"),
            prefix:new HarmonyMethod(typeof(PlayerPortrait),nameof(LoadSelectedPortrait)){priority=Priority.First});
    }

    static bool SetPlayerSlot(object __instance, object __0, string __1)
    {
        if (__0 == null || EmSkinUi.Field<ImageLoaderType>(__0,"Type") != ImageLoaderType.PLAYER) return true;
        var binding = playerSlots.GetValue(__0, slot =>
        {
            var registered = new PlayerSlot { Slot = new(slot), Kit = new(__instance) };
            boundSlots.Add(registered);
            if (boundSlots.Count >= nextSlotSweep)
            {
                boundSlots.RemoveAll(entry => !entry.Slot.TryGetTarget(out _) || !entry.Kit.TryGetTarget(out _));
                nextSlotSweep = boundSlots.Count + 512;
            }
            return registered;
        });
        var selected = ResolveSelected(__1);
        if (selected == null)
        {
            if (binding.Applied != IntPtr.Zero)
            {
                binding.Applied = IntPtr.Zero;
                // Force the normal asset request when the user restores the original.
                AccessTools.Field(__0.GetType(), "ForKey").SetValue(__0, null);
            }
            return true;
        }

        var image = EmSkinUi.Field<Image>(__0, "Img");
        if (binding.Applied != selected.Pointer || image == null ||
            (image.sprite?.Pointer != selected.Pointer && ui.Call("Smooth","Shows",image,selected) is not true) ||
            EmSkinUi.Field<string>(__0, "For") != __1)
        {
            // ClubPage reuses its slots. Native Set returns early for the same player ID.
            setSlotSprite.Invoke(__instance, new object[]{__0,__1,selected});
            binding.Applied = selected.Pointer;
        }
        return false;
    }

    static void ApplySelectedPortrait(object __0, ref Sprite __1)
    {
        if (__0 == null || EmSkinUi.Field<ImageLoaderType>(__0,"Type") != ImageLoaderType.PLAYER) return;
        if (ResolveSelected(EmSkinUi.Field<string>(__0, "For")) is Sprite selected && selected != null)
        {
            __1 = selected;
            if (playerSlots.TryGetValue(__0, out var binding)) binding.Applied = selected.Pointer;
        }
    }

    static bool LoadSelectedPortrait(ImageLoaderType __0, string __1, ref Sprite __4, ref bool __result)
    {
        if (__0 != ImageLoaderType.PLAYER || ResolveSelected(__1) is not Sprite selected || selected == null)
            return true;
        __4 = selected;
        __result = true;
        return false;
    }

    static Sprite ResolveSelected(string playerId)
    {
        if (string.IsNullOrEmpty(playerId)) return null;
        Preferences();
        if (!selectedPlayers.Contains(playerId) && !Originals().ContainsKey(playerId + ":custom")) return null;
        var player = DataBase<DataPlayers,DataPlayer>.Get(playerId);
        if (player == null) return null;
        var custom = CustomSprite(player);
        if (custom != null) return custom;
        string key = Key(player);
        return choices.TryGetValue(key, out string donor) ? GetRender(player, key, donor, true)?.Sprite : null;
    }

    static void Header(DataPlayer __0)
    {
        var panel=ui.Static("PlayerMain","_header") as GameObject;
        if(panel==null || __0==null)return;
        if(button==null || button.transform.parent!=panel.transform)
        {
            button=ui.New("CycleJersey",panel.transform);
            ui.Place(button,130,22,32,32);
            var bg=ui.Dress(button,0x151B2559u,0xFFFFFF24u,8f);
            bg.raycastTarget=true;
            var icon=ui.Text(button,"Cycle","",22,true,0xE3EDFAFFu,TextAlignmentOptions.Center);
            ui.Inset(icon.gameObject,0,0,0,0);
            icon.raycastTarget=false; DrawGear(button);
            notice=(TMP_Text)ui.Call("PlayerMain","Txt",panel,"JerseyHint",14f,56f,150f,24f,12f,true,
                TextAlignmentOptions.MidlineRight,4109761535u);
            notice.raycastTarget=false;
            ui.Call("GearKit","Clickable",button,bg,(Action)OpenEditor,(Action<bool>)(on=>{
                bg.color=on?new Color(.18f,.25f,.34f,.86f):new Color(.08f,.11f,.15f,.35f);
                ui.SetText(notice,on?ModLocale.Pick("Настроить портрет","Customize portrait"):"",4109761535u);
            }),ui.Static("PlayerMain","_clickables"));
        }
        button.SetActive(true);
        Show(__0);
        var key=Key(__0);
        if(Preferences().TryGetValue(key,out var donor) && GetRender(__0,key,donor)?.Sprite is { } jersey && jersey!=null)
            SetSprite(jersey);
    }

    static string Key(DataPlayer p) => p.Id+"|"+p.TeamId;

    static Dictionary<string,string> Preferences()
    {
        if(choices!=null)return choices;
        try
        {
            if(File.Exists(SettingsPath))
                choices=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(SettingsPath));
        }
        catch(Exception e){BetterPlugin.Instance.Log.LogWarning("[Better/Jerseys] "+e.Message);}
        choices??=new Dictionary<string,string>(StringComparer.Ordinal);
        IndexSelectedPlayers();
        return choices;
    }

    static void IndexSelectedPlayers()
    {
        selectedPlayers.Clear();
        foreach (string key in choices.Keys)
        {
            int separator=key.IndexOf('|');
            if(separator>0)selectedPlayers.Add(key.Substring(0,separator));
        }
    }

    static void Cycle()
    {
        try
        {
            var player=ui.Call("PlayerMain","Player") as DataPlayer;
            if(player==null || (string.IsNullOrEmpty(player.TeamId) && !TesterPlayers.IsTester(player)))return;
            var team=string.IsNullOrEmpty(player.TeamId)?null:DataBase<DataTeams,DataTeam>.Get(player.TeamId);
            var variants=StickerPortrait.Jerseys(ui,player,team);
            if(variants.Length==0){notice.text=ModLocale.Pick("Нет вариантов формы","No kit variants");return;}
            string key=Key(player);
            var prefs=Preferences();
            prefs.TryGetValue(key,out var prior);
            int index=Array.IndexOf(variants,prior)+1;
            bool refresh;
            if(index>=variants.Length)
            {
                prefs.Remove(key);
                renders.Remove(key);
                waiting.Remove(key);
                refresh=true;
                notice.text=ModLocale.Pick("Исходная форма","Original kit");
            }
            else
            {
                string donor=variants[index];
                var portrait=GetRender(player,key,donor);
                if(portrait==null || (portrait.Sprite==null && !portrait.IsPending))
                {
                    notice.text=ModLocale.Pick("Форма недоступна","Kit unavailable");
                    return;
                }
                prefs[key]=donor;
                refresh=portrait.Sprite!=null;
                notice.text=ModLocale.Pick($"Вариант {index+1} / {variants.Length}",$"Variant {index+1} / {variants.Length}");
            }
            string temporary=SettingsPath+".tmp";
            File.WriteAllText(temporary,JsonSerializer.Serialize(prefs));
            File.Move(temporary,SettingsPath,true);
            IndexSelectedPlayers();
            if(refresh)Refresh(player);
        }
        catch(Exception e)
        {
            if(notice!=null)notice.text=ModLocale.Pick("Не удалось сменить форму","Failed to switch kit");
            BetterPlugin.Instance.Log.LogWarning("[Better/Jerseys] "+e.Message);
        }
    }

    static bool SelectedLook<T>(DataPlayer __0,ref T __result)
    {
        try
        {
            if(__0?.PhotoKey?.StartsWith(Prefix,StringComparison.Ordinal)==true){__result=default;return false;}
            if(__0==null || Preferences().Count==0)return true;
            string key=Key(__0);
            if(!choices.TryGetValue(key,out var donor))return true;
            var portrait=GetRender(__0,key,donor);
            if(portrait==null || portrait.NativeChoice is not T selected)return true;
            __result=selected;
            return false;
        }
        catch(Exception e){BetterPlugin.Instance.Log.LogWarning("[Better/Jerseys] Photo override: "+e.Message);}
        return true;
    }

    static void CurrentClubLook<T>(DataPlayer __0, ref T __result)
    {
        if (__0 == null || __0.IsCustomPhoto || __result is not null || string.IsNullOrEmpty(__0.TeamId) ||
            Preferences().ContainsKey(Key(__0))) return;
        var team = DataBase<DataTeams, DataTeam>.Get(__0.TeamId);
        if (team == null) return;
        var issue = new Issue("", team.Id, __0.Nick, default, null, null);
        var portrait = StickerPortrait.Request(ui, __0, issue, team.Name, null, nativeChoiceType);
        if (portrait?.NativeChoice is T choice) __result = choice;
    }
    static StickerPortrait GetRender(DataPlayer player,string key,string donor,bool immediate = false)
    {
        if(renders.TryGetValue(key,out var render) && render.Donor==donor &&
            (render.Portrait.Sprite!=null || (!immediate && render.Portrait.IsPending)))return render.Portrait;
        var team=string.IsNullOrEmpty(player.TeamId)?null:DataBase<DataTeams,DataTeam>.Get(player.TeamId);
        if(team==null && !TesterPlayers.IsTester(player))return null;
        var edition=new Issue("",team?.Id??"",player.Nick,default,null,null);
        var portrait=StickerPortrait.Request(ui,player,edition,team?.Name??"",donor,nativeChoiceType,immediate);
        // Assets can still be initializing while a career is opening.
        if(portrait==null)return null;
        renders[key]=new Render(donor,portrait);
        if(portrait.IsPending)waiting[key]=player;
        else waiting.Remove(key);
        return portrait;
    }

    internal static void Tick()
    {
        if (editor != null && editor.activeSelf &&
            (!string.Equals(MainWindows.Instance?._currentWindowName, "player", StringComparison.OrdinalIgnoreCase) ||
             ui.Static("PlayerMain","_header") is not GameObject currentHeader || currentHeader == null || !currentHeader.activeInHierarchy ||
             (ui.Call("PlayerMain","Player") as DataPlayer)?.Id != editing?.Id))
            editor.SetActive(false);
        if(waiting.Count==0 || Time.unscaledTime<nextCheck)return;
        nextCheck=Time.unscaledTime+.15f;
        polling.AddRange(waiting);
        foreach(var entry in polling)
        {
            try
            {
                var portrait=renders[entry.Key].Portrait;
                portrait.Poll();
                if(portrait.IsPending)continue;
                waiting.Remove(entry.Key);
                if(portrait.Sprite!=null && Key(entry.Value)==entry.Key &&
                    Preferences().TryGetValue(entry.Key,out var donor) && donor==renders[entry.Key].Donor)
                    Refresh(entry.Value);
            }
            catch(Exception e)
            {
                waiting.Remove(entry.Key);
                BetterPlugin.Instance.Log.LogWarning("[Better/Jerseys] Refresh: "+e.Message);
            }
        }
        polling.Clear();
    }

    static void Refresh(DataPlayer player)
    {
        string id=player.Id;
        ImageLoader.RecordedSprites?.Remove(ImageLoader.RecordedKey(ImageLoaderType.PLAYER,id));
        if(ui.Static("LogoKit","_cache") is IDictionary cache)
        {
            string key=(int)ImageLoaderType.PLAYER+":"+id;
            var stale=new List<string>();
            foreach(string item in cache.Keys)
                if(item==key || item.StartsWith(key+"|",StringComparison.Ordinal))stale.Add(item);
            foreach(string item in stale)cache.Remove(item);
        }
        for (int i = boundSlots.Count - 1; i >= 0; i--)
        {
            var binding = boundSlots[i];
            if (!binding.Slot.TryGetTarget(out var slot) || !binding.Kit.TryGetTarget(out var kit) ||
                EmSkinUi.Field<Image>(slot, "Img") == null)
            {
                if (slot != null) playerSlots.Remove(slot);
                boundSlots.RemoveAt(i);
                continue;
            }
            if (EmSkinUi.Field<string>(slot, "For") == id) setSlot.Invoke(kit, new object[]{slot,id});
        }
        if(ui.Static("PlayerMain","_header") is GameObject header && header!=null && header.activeInHierarchy &&
            ui.Call("PlayerMain","Player") is DataPlayer shown && shown.Id==id)
            ui.Call("PlayerMain","FillHeader",shown);
    }

    static void SetSprite(Sprite image)
    {
        var photo=ui.Static("PlayerMain","_photo") as Image;
        if(photo==null)return;
        photo.sprite=image;
        photo.color=Color.white;
        photo.preserveAspect=true;
    }
    static bool Load(string key,byte[] bytes){
        if(cached==key && sprite!=null)return true;
        if(bytes.Length<33 || BinaryPrimitives.ReadUInt64BigEndian(bytes)!=0x89504e470d0a1a0aUL ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16)) is 0 or >4096 ||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20)) is 0 or >4096)return false;
        var next=new Texture2D(2,2);
        if(!ImageConversion.LoadImage(next,bytes,true)){UnityEngine.Object.Destroy(next);return false;}
        var art=Sprite.Create(next,new Rect(0,0,next.width,next.height),new Vector2(.5f,.5f));
        if(sprite!=null)UnityEngine.Object.Destroy(sprite);
        if(texture!=null)UnityEngine.Object.Destroy(texture);
        texture=next;sprite=art;cached=key;
        return true;
    }

    static void Show(DataPlayer player){
        var art=CustomSprite(player);
        if(art!=null)SetSprite(art);
    }
}



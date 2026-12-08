using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;
namespace IamgriBetter.History;
internal static class MvpCups {
    static EmSkinUi ui;
    static readonly Dictionary<string,Sprite> assets=new();
    static readonly HashSet<string> winners=new();
    internal static bool Singapore(string name){
        string key=HistoryRules.Normalize(name);
        return key.Contains("singapore") && key.Contains("major");
    }
    internal static Sprite Asset(string name){
        if(assets.TryGetValue(name,out var sprite) && sprite!=null && sprite.texture!=null)return sprite;
        using var stream=typeof(MvpCups).Assembly.GetManifestResourceStream(name);
        using var bytes=new MemoryStream();stream.CopyTo(bytes);
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
        if(!ImageConversion.LoadImage(texture,bytes.ToArray(),true)){UnityEngine.Object.Destroy(texture);return null;}
        sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));
        assets[name]=sprite;return sprite;
    }
    internal static void Attach(EmSkinUi bridge,Harmony patches){
        ui=bridge;winners.Clear();
        patches.Patch(AccessTools.Method(ui.Type("PlayerMain"),"PlaceCups"),postfix:new HarmonyMethod(typeof(MvpCups),nameof(Draw)));
    }
    internal static void Populate(DataPlayer player,IList cups,int knownCount=0){
        winners.Clear();
        // Remove display-only MVP rows before rebuilding for the current player.
        foreach(var item in cups.Cast<object>().Where(c=>(EmSkinUi.Field(c,"Label") as string)?.EndsWith(" · MVP",StringComparison.Ordinal)==true).ToArray())cups.Remove(item);
        var honours=DataBase<PlayerStatsDatabase,EntityStats>.Get(player.Id)?._careerHonours?.ToArray()??Array.Empty<CareerHonour>();
        foreach(var h in honours.Where(h=>h!=null && h.IsMvp))
            Add(cups,h.TournamentId,h.TournamentName,h.Year,(int)h.Tier,ProfileEnhancements.FindEvent(h)?.Date??new DateTime(Math.Clamp(h.Year,1,9999),1,1));
        if(ui.Call("PlayerStatsData","AllKept") is IEnumerable entries)
            foreach(var entry in entries){
                if(EmSkinUi.Field(entry,"MvpId") as string!=player.Id || EmSkinUi.Field(entry,"HasEnd") is false)continue;
                var date=EmSkinUi.Field(entry,"End") is DateTime d?d:DateTime.MinValue;
                Add(cups,EmSkinUi.Field(entry,"Id") as string,EmSkinUi.Field(entry,"Name") as string,date.Year,
                    EmSkinUi.Field(entry,"Tier") is int tier?tier:0,date);
            }
        int count=Math.Max(knownCount,winners.Count);
        if(count>0){
            var total=Activator.CreateInstance(ui.Type("PlayerMain+CupItem"),true);
            EmSkinUi.Set(total,"Kind",Enum.ToObject(ui.Type("PlayerMain+CupKind"),2));
            EmSkinUi.Set(total,"Count",count);
            EmSkinUi.Set(total,"Label",count+" MVP");
            cups.Insert(0,total);
        }
    }
    static void Add(IList cups,string id,string name,int year,int tier,DateTime date){
        if(string.IsNullOrEmpty(id))return;
        winners.Add(id);
        if(cups.Cast<object>().Any(c=>EmSkinUi.Field(c,"Id") as string==id))return;
        var cup=Activator.CreateInstance(ui.Type("PlayerMain+CupItem"),true);
        EmSkinUi.Set(cup,"Kind",Enum.ToObject(ui.Type("PlayerMain+CupKind"),2));
        EmSkinUi.Set(cup,"Count",1);
        EmSkinUi.Set(cup,"Id",id);EmSkinUi.Set(cup,"Label",name+" · MVP");
        EmSkinUi.Set(cup,"Year",year);EmSkinUi.Set(cup,"Tier",tier);EmSkinUi.Set(cup,"When",date);
        cups.Add(cup);
    }
    static void Draw(){
        if(ui.Static("PlayerMain","_cups") is not IList cups || ui.Static("PlayerMain","_cupGos") is not IList gos)return;
        for(int i=0;i<Math.Min(cups.Count,gos.Count);i++){
            var cup=cups[i];var go=gos[i] as GameObject;
            if(go==null || !winners.Contains(EmSkinUi.Field(cup,"Id") as string) || go.transform.Find("BetterMvp")!=null)continue;
            var medal=Singapore(EmSkinUi.Field(cup,"Label") as string)?Asset("singapore-mvp.png"):ui.Call("Trophies","MvpMedal") as Sprite;
            if(medal==null)continue;
            if(Convert.ToInt32(EmSkinUi.Field(cup,"Kind"))==2){
                var full=go.transform.Find("Medal")?.GetComponent<Image>();
                if(full!=null)full.sprite=medal;
                continue;
            }
            var badge=ui.New("BetterMvp",go.transform);
            var image=badge.AddComponent<Image>();image.sprite=medal;image.preserveAspect=true;image.raycastTarget=false;
            ui.Place(badge,23,23,18,18);
        }
    }
}


using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;
namespace IamgriBetter.History;

internal static class RoleAwards
{
    static EmSkinUi ui;
    static Sprite art;
    internal static Sprite Art
    {
        get
        {
            if(art!=null && art.texture!=null)return art;
            using var stream=typeof(RoleAwards).Assembly.GetManifestResourceStream("role-award.png");
            using var bytes=new MemoryStream();stream.CopyTo(bytes);
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(texture,bytes.ToArray(),true)){UnityEngine.Object.Destroy(texture);return null;}
            art=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));
            return art;
        }
    }
    static string[][] rows;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        using var reader=new StreamReader(typeof(RoleAwards).Assembly.GetManifestResourceStream("IamgriBetter.role_awards.csv"));
        rows=reader.ReadToEnd().Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Trim().Split(';')).ToArray();
        patches.Patch(AccessTools.Method(ui.Type("YearAwards"),"OfPlayer"),postfix:new HarmonyMethod(typeof(RoleAwards),nameof(IncludeHistory)));
        patches.Patch(AccessTools.Method(ui.Type("StaffPage"),"FillMain"),postfix:new HarmonyMethod(typeof(RoleAwards),nameof(Staff)));
        patches.Patch(AccessTools.Method(ui.Type("TrophiesTab"),"FillRow"),postfix:new HarmonyMethod(typeof(RoleAwards),nameof(AwardRow)));
        patches.Patch(AccessTools.Method(ui.Type("PlayerMain"),"PlaceCups"),postfix:new HarmonyMethod(typeof(RoleAwards),nameof(AwardStrip)));
    }
    static void AwardRow(object __0)
    {
        if(ui.Static("TrophiesTab","_mode") is not 4)return;
        var badge=EmSkinUi.Field<RawImage>(__0,"Badge");
        var cup=EmSkinUi.Field<Image>(__0,"Cup");
        var pos=badge.rectTransform.anchoredPosition;
        badge.gameObject.SetActive(false);
        cup.sprite=Art;cup.gameObject.SetActive(true);
        ui.Place(cup.gameObject,pos.x,3,44,46);
    }
    static void AwardStrip()
    {
        if(ui.Static("PlayerMain","_cupGos") is not List<GameObject> tiles || ui.Static("PlayerMain","_cups") is not IList cups)return;
        for(int i=0;i<Math.Min(tiles.Count,cups.Count);i++)
        {
            if(EmSkinUi.Field(cups[i],"Id") is not string id || !id.StartsWith("better-role:",StringComparison.Ordinal))continue;
            var tile=tiles[i]?.transform;if(tile==null)continue;
            var logo=tile.Find("Logo");if(logo!=null)logo.gameObject.SetActive(false);
            var img=tile.Find("Trophy")?.GetComponent<Image>();
            if(img==null){
                var go=ui.New("Trophy",tile);ui.Inset(go,2,2,2,2);
                img=go.AddComponent<Image>();img.raycastTarget=false;img.preserveAspect=true;
            }
            img.sprite=Art;
        }
    }
    static void IncludeHistory(string __0,object __result)
    {
        if(GlobalValues.IsDefaultDB || __result is not IList list)return;
        foreach(var r in rows.Where(r=>r[2]==__0 && int.Parse(r[0])<GlobalValues.StartGameDate.Year).OrderByDescending(r=>r[0],StringComparer.Ordinal))
        {
            DataUser person=r[1]=="Coach"?(DataUser)DataBase<DataStaffs,DataStaff>.Get(__0):DataBase<DataPlayers,DataPlayer>.Get(__0);
            if(person==null || !string.Equals(person.Nick,r[3],StringComparison.OrdinalIgnoreCase) || HistoryRules.Normalize(person.Surname)!=HistoryRules.Normalize(r[4]))continue;
            int year=int.Parse(r[0]);
            if(list.Cast<object>().Any(w=>EmSkinUi.Field<int>(w,"Year")==year && EmSkinUi.Field(w,"Kind").ToString()==r[1]))continue;
            var w=Activator.CreateInstance(ui.Type("YearAwards+Winner"),true);
            EmSkinUi.Set(w,"Id",__0);EmSkinUi.Set(w,"Year",year);EmSkinUi.Set(w,"Kind",Enum.Parse(ui.Type("YearAwards+Kind"),r[1]));
            list.Add(w);
        }
    }
    internal static bool Cups(DataPlayer p,IList cups)
    {
        if(ui==null || p==null)return false;
        bool changed=false;
        foreach(var w in (IList)ui.Call("YearAwards","OfPlayer",p.Id))
        {
            var kind=EmSkinUi.Field(w,"Kind").ToString(); if(kind=="Coach")continue;
            int year=EmSkinUi.Field<int>(w,"Year");
            string id="better-role:"+year+":"+kind;
            if(cups.Cast<object>().Any(c=>Equals(EmSkinUi.Field(c,"Id"),id)))continue;
            var c=Activator.CreateInstance(ui.Type("PlayerMain+CupItem"),true);
            EmSkinUi.Set(c,"Id",id);EmSkinUi.Set(c,"Label","HLTV Awards "+year+" · "+kind);EmSkinUi.Set(c,"Year",year);
            EmSkinUi.Set(c,"When",new DateTime(year,12,31));cups.Add(c);changed=true;
        }
        return changed;
    }
    static void Staff(DataStaff __0)
    {
        var header=(GameObject)ui.Static("StaffPage","_header"); if(header==null || __0==null)return;
        var go=header.transform.Find("BetterCoachAwards")?.gameObject;
        var years=((IList)ui.Call("YearAwards","OfPlayer",__0.Id)).Cast<object>().Where(w=>EmSkinUi.Field(w,"Kind").ToString()=="Coach").Select(w=>EmSkinUi.Field<int>(w,"Year")).Distinct().OrderByDescending(y=>y).ToArray();
        if(years.Length==0){if(go!=null)go.SetActive(false);return;}
        if(go==null){
            go=ui.New("BetterCoachAwards",header.transform);ui.Place(go,520,12,220,58);
            var icon=ui.New("Cup",go.transform);ui.Place(icon,0,0,44,48);
            var img=icon.AddComponent<Image>();img.sprite=Art;img.preserveAspect=true;img.raycastTarget=false;
            var label=ui.Text(go,"Years","",12,true,uint.MaxValue);ui.Place(label,48,0,168,56);
        }
        go.SetActive(true);go.transform.Find("Years").GetComponent<TMPro.TMP_Text>().text=ModLocale.Pick("Тренер года\n","Coach of the Year\n")+string.Join(", ",years);
    }
}

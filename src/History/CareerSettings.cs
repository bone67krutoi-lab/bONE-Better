using System;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using TMPro;
namespace IamgriBetter.History;

internal static class CareerSettings
{
    private static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        MenuPresentation.Attach(bridge,patches);
        WinterSnowOverlay.BindCore(bridge);
        patches.Patch(AccessTools.Method(ui.Type("SettingsPage"),"Mod"),postfix:new HarmonyMethod(typeof(CareerSettings),nameof(Mod)));
        // Leave the constructor intact. EMSkin reloads identical-named assemblies
        // when leaving a career; a copied constructor can bind its generic row
        // initializers to the previous generation and throw in List.AddWithResize.
        // Both the main menu and career settings call Mod in their normal layout.
    }
    private static void Mod(object __instance,float __0,float __1,float __2,ref float __result)
    {
        var root=(GameObject)AccessTools.Property(__instance.GetType(),"Root").GetValue(__instance);
        var card=root?.transform.Find("ModCard")?.gameObject;
        if(card==null)return;
        var format=OddsFormat();
        int rows=format==null?7:8;
        float height=48f+rows*34f+58f;
        ui.Place(card,__0,__1,__2,height);
        ui.CallOn(__instance,"TickAt",card,1,ModLocale.Pick("Старт 17 ноября 2026 (выкл. — 1 января)","Start November 17, 2026 (off — Jan 1)"),null,__2,RealisticCareer.StartSetting);
        ui.CallOn(__instance,"TickAt",card,2,ModLocale.Pick("Игроки-подписчики Boosty","Boosty supporter players"),null,__2,CareerOptions.IncludeSupporters);
        ui.CallOn(__instance,"TickAt",card,3,ModLocale.Pick("Вымышленные свободные агенты","Fictional free agents"),null,__2,CareerOptions.IncludeFictional);
        ui.CallOn(__instance,"TickAt",card,4,ModLocale.Pick("Только игроки своей страны (новая карьера)","Same-country transfers only (new career)"),null,__2,CareerOptions.DefaultCompatriots);
        if(format!=null)ui.CallOn(__instance,"TickAt",card,5,ModLocale.Pick("Шансы в % (выкл. — коэффициенты)","Win chances in % (off — decimal odds)"),null,__2,format);
        int supportersRow=format==null?5:6;
        ui.CallOn(__instance,"TickAt",card,supportersRow,ModLocale.Pick("Поддержавшие мод в главном меню","Show mod supporters in main menu"),null,__2,MenuPresentation.Supporters);
        ui.CallOn(__instance,"TickAt",card,supportersRow+1,ModLocale.Pick("Зимний снег в меню","Winter snow in menus"),null,__2,WinterSnowOverlay.Enabled);
        for(int i=0;i<rows;i++){
            var row=card.transform.Find("Row"+i);
            if(row==null)continue;
            ui.Place(row.gameObject,0,48+i*34,__2,34);
            var box=row.Find("Box");
            if(box!=null)ui.Place(box.gameObject,20,6,22,22);
            var label=row.Find("L")?.GetComponent<TMP_Text>();
            if(label!=null){ui.Place(label,54,0,__2-74,34);label.fontSize=13;label.enableWordWrapping=true;}
        }
        var hint=ui.Text(card,"BetterCareerHint",ModLocale.Pick("Для новой карьеры.\nТекущие карьеры и действующие составы сохраняются.","For new careers.\nExisting careers and active rosters are preserved."),11.5f,false,0xBDC4D1FF);
        ui.Place(hint,20,height-52,__2-40,48);hint.enableWordWrapping=true;
        ui.CallOn(__instance,"Sync");
        __result=__1+height;
    }

    private static BepInEx.Configuration.ConfigEntry<bool> OddsFormat()
    {
        if (IamgriClassicOdds.ClassicOddsPlugin.Percentages is { } own) return own;
        // The bundled module is deliberately skipped when an older standalone
        // odds plugin is present. Its existing setting must control its renderer.
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly == typeof(CareerSettings).Assembly) continue;
            var type = assembly.GetType("IamgriClassicOdds.ClassicOddsPlugin", false);
            if (type != null && AccessTools.Field(type, "Percentages")?.GetValue(null) is BepInEx.Configuration.ConfigEntry<bool> external)
                return external;
        }
        return IamgriClassicOdds.ClassicOddsPlugin.Percentages = BetterPlugin.Instance.Config.Bind(
            "Display", "ShowWinPercentages", true, "Show match win percentages. Disable for decimal bookmaker odds.");
    }
}

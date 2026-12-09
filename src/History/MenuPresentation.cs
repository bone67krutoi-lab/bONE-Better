using System;
using BepInEx.Configuration;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
namespace IamgriBetter.History;
internal static class MenuPresentation {
    private const string MenuTitle = "bONE Better " + BetterPlugin.ReleaseVersion;
    internal static ConfigEntry<bool> Supporters;
    static EmSkinUi ui;
    internal static void Initialize(ConfigFile config){
        Supporters=config.Bind("Appearance","ShowMenuSupporters",false,"Show the supporter list in the main menu.");
    }
    internal static void Attach(EmSkinUi bridge,Harmony patches){
        ui=bridge;
        InvalidateColours();
        var press = AccessTools.Method(ui.Type("MainMenuPage"), "PressAt");
        patches.Patch(press, prefix: new HarmonyMethod(typeof(MenuPresentation), nameof(BeginOrgContinue)),
            finalizer: new HarmonyMethod(typeof(MenuPresentation), nameof(EndOrgContinue)));
        patches.Patch(AccessTools.Method(typeof(TMP_Text), "SetText", new[] { typeof(string), typeof(bool) }),
            prefix: new HarmonyMethod(typeof(MenuPresentation), nameof(OrgLabel)) { priority = Priority.First });
        cachedMenuPtr=IntPtr.Zero;
        cachedVersionText=null;
        patches.Patch(AccessTools.Method(ui.Type("MainMenuPage"),"Tick"),postfix:new HarmonyMethod(typeof(MenuPresentation),nameof(Refresh)));
        patches.Patch(AccessTools.Method(ui.Type("MainMenuPage"),"ThanksTick"),prefix:new HarmonyMethod(typeof(MenuPresentation),nameof(Thanks)));
        patches.Patch(AccessTools.Method(ui.Type("MainMenuPage"),"VersionText"),postfix:new HarmonyMethod(typeof(MenuPresentation),nameof(Version)));
        patches.Patch(AccessTools.Method(ui.Type("Theme"),"TeamColour"),postfix:new HarmonyMethod(typeof(MenuPresentation),nameof(TeamColor)));
        patches.Patch(AccessTools.Method(ui.Type("Theme"),"TableColour"),postfix:new HarmonyMethod(typeof(MenuPresentation),nameof(TableColor)));
    }
    [ThreadStatic] private static bool orgContinue;
    private static void BeginOrgContinue(string __0, out bool __state)
    {
        __state = orgContinue;
        if (__0 == "CreateOrChooseOrg/CreateOrChoose/NextBtn") orgContinue = true;
    }
    private static void EndOrgContinue(bool __state) => orgContinue = __state;

    // The native org wizard repopulates labels synchronously inside its Continue event.
    // Use TMP's property for plain strings here to avoid its crashing SetText trampoline.
    private static bool OrgLabel(TMP_Text __instance, string __0)
    {
        if (!orgContinue) return true;
        if (__instance != null) __instance.text = __0 ?? "";
        return false;
    }

    static readonly System.Collections.Generic.Dictionary<string, uint> teamColorCache = new(StringComparer.Ordinal);
    static readonly System.Collections.Generic.Dictionary<string, uint> tableColorCache = new(StringComparer.Ordinal);
    static string colorCacheTeamId;
    static float colorCacheExpire;
    internal static void InvalidateColours(){
        colorCacheExpire=0;
        teamColorCache.Clear();
        tableColorCache.Clear();
    }

    static void EnsureColorCache()
    {
        float now = Time.unscaledTime;
        string tid = GlobalValues.TeamId ?? "";
        if (now >= colorCacheExpire || !string.Equals(colorCacheTeamId, tid, StringComparison.Ordinal))
        {
            teamColorCache.Clear();
            tableColorCache.Clear();
            colorCacheTeamId = tid;
            colorCacheExpire = now + 15f;
        }
    }

    static bool Color(DataTeam team,out uint value){
        value=0;
        return team!=null && (team.Id==GlobalValues.TeamId || team.Id==GlobalValues.DataTeam?.GetAcademyTeam()?.Id)
            && uint.TryParse((team.HexColor??"").TrimStart('#'),System.Globalization.NumberStyles.HexNumber,null,out value);
    }
    static void TeamColor(string __0,ref uint __result){
        if (string.IsNullOrEmpty(__0)) return;
        EnsureColorCache();
        if (teamColorCache.TryGetValue(__0, out uint cached))
        {
            if (cached != 0) __result = cached;
            return;
        }
        uint resolved = 0;
        if (Color(DataBase<DataTeams,DataTeam>.Get(__0),out var c))
        {
            resolved = (c<<8)|255;
            __result = resolved;
        }
        teamColorCache[__0] = resolved;
    }
    static void TableColor(string __0,ref uint __result){
        if (string.IsNullOrEmpty(__0)) return;
        EnsureColorCache();
        if (tableColorCache.TryGetValue(__0, out uint cached))
        {
            if (cached != 0) __result = cached;
            return;
        }
        uint resolved = 0;
        var main=GlobalValues.DataTeam;
        if (main != null && (__0 == main.Name || __0 == main.Nick) && Color(main, out var c1))
            resolved = (c1 << 8) | 255;
        else
        {
            var acad = main?.GetAcademyTeam();
            if (acad != null && (__0 == acad.Name || __0 == acad.Nick) && Color(acad, out var c2))
                resolved = (c2 << 8) | 255;
        }
        tableColorCache[__0] = resolved;
        if (resolved != 0) __result = resolved;
    }
    static void Version(ref string __result){__result=Subtitle();}
    private static string Subtitle() => MenuTitle + " · iamgri mod "+ui.Static("MainMenuPage","Version");
    static bool Thanks(GameObject ____thanks){
        if(Supporters.Value)return true;
        var thanks=____thanks;
        if(thanks!=null && thanks.activeSelf)thanks.SetActive(false);
        return false;
    }
    static IntPtr cachedMenuPtr;
    static int cachedChildCount = -1;
    static float nextRefreshTime;
    static string cachedVersionText;

    static void Refresh(GameObject ____ui){
        var menu=____ui;
        if(menu==null || !menu.activeInHierarchy)return;
        IntPtr ptr = menu.Pointer;
        float now = Time.unscaledTime;
        if (ptr == cachedMenuPtr && now < nextRefreshTime)
            return;
        nextRefreshTime = now + 0.25f;
        var column=menu.transform.Find("Column");
        if(column==null)return;
        if (ptr == cachedMenuPtr && column.childCount == cachedChildCount)
            return;

        cachedMenuPtr = ptr;
        cachedChildCount = column.childCount;

        var mark=menu.transform.Find("EMWordmark")?.GetComponent<RectTransform>();
        if(mark!=null){
            mark.anchorMin=mark.anchorMax=new Vector2(1,1);
            mark.pivot=new Vector2(1,1);
            mark.sizeDelta=new Vector2(620,100);
            mark.anchoredPosition=new Vector2(-56,-44);
        }
        var name=menu.transform.Find("EMWordmark/Name")?.GetComponent<TMP_Text>();
        if(name!=null){
            if(name.text!=MenuTitle)name.text=MenuTitle;
            ui.Place(name,0,0,620,44);
            name.alignment=TextAlignmentOptions.MidlineRight;
        }
        var version=ui.Static("MainMenuPage","_versionText") as TMP_Text;
        if(version!=null){
            cachedVersionText ??= Subtitle();
            if(version.text!=cachedVersionText)version.text=cachedVersionText;
            ui.Place(version,0,60,620,26);
            version.alignment=TextAlignmentOptions.MidlineRight;
        }
        // Lay out visible menu entries together, including entries inserted by other plugins.
        float y=410;
        for(int i=0;i<column.childCount;i++){
            var child=column.GetChild(i);
            if(child.name=="WSM_ModsMainMenu"){
                if(child.gameObject.activeSelf)child.gameObject.SetActive(false);
                continue;
            }
            if(!child.name.StartsWith("I_",StringComparison.Ordinal) || !child.gameObject.activeSelf)continue;
            ui.Place(child.gameObject,60,y,340,44);y+=44;
        }
    }
}


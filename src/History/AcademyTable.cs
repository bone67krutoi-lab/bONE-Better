using System;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;

namespace IamgriBetter.History;

internal static class AcademyTable
{
    static EmSkinUi ui;
    static GameObject panel;
    static readonly List<IntPtr> clicks=new();
    static string signature;

    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;
        HarmonyMethod Hook(string name)=>new(typeof(AcademyTable),name);
        patches.Patch(AccessTools.Method(ui.Type("StaffSearch"),"Build"),prefix:Hook(nameof(SearchInset)));
        patches.Patch(AccessTools.Method(ui.Type("Look"),"NewTabs"),prefix:Hook(nameof(Tabs)));
        patches.Patch(AccessTools.Method(ui.Type("StaffTable"),"Build"),postfix:Hook(nameof(Layout)));
        patches.Patch(AccessTools.Method(ui.Type("StaffTable"),"Fill"),prefix:Hook(nameof(Fill)),finalizer:Hook(nameof(Restore)));
        patches.Patch(AccessTools.Method(ui.Type("StaffTable"),"Open"),prefix:Hook(nameof(Open)));
        patches.Patch(AccessTools.Method(ui.Type("StaffTable"),"Teardown"),prefix:Hook(nameof(Clear)));
    }
    static void SearchInset(Transform win,ref float top){
        var staff=ui.Static("StaffTable","_win") as SquadStaffWindow;
        if(staff!=null && win==staff.transform)top=25f;
    }
    static void Tabs(Transform parent,string name,ref IList<string> labels)
    {
        if(name=="EMStaffTabs" && labels.Count==2 && labels[0]=="My staff")
            labels=new[]{ModLocale.Pick("Основная команда","Main team"),ModLocale.Pick("Поиск персонала","Search staff"),ModLocale.Pick("Академия","Academy")};
    }
    static void Layout()
    {
        var tabs=ui.Static("StaffTable","_tabs");
        ui.Call("Look","PlaceTabs",tabs,30f,-17f,510f,38f);
        // Keep the skin's search index and place both squad tabs next to each other.
        var root=EmSkinUi.Field<GameObject>(tabs,"Go");
        if(root.transform.childCount==3){
            ui.Place(root.transform.GetChild(1).gameObject,340f,4f,164f,30f);
            ui.Place(root.transform.GetChild(2).gameObject,172f,4f,164f,30f);
        }
    }
    static readonly List<(StaffSquadCard Card,DataStaff Staff)> replaced=new();
    static void Fill()
    {
        replaced.Clear();
        var win=ui.Static("StaffTable","_win") as SquadStaffWindow;
        var list=win?.transform.Find("List");
        if(list==null)return;
        var main=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);
        AcademyRoles.Restore(main?.GetAcademyTeam());
        var team=(int)ui.Static("StaffTable","_tab")==2?main?.GetAcademyTeam():main;
        for(int i=0;i<list.childCount;i++){
            var card=list.GetChild(i).GetComponent<StaffSquadCard>();
            if(card==null)continue;
            DataStaff selected=null;
            if(team?.FullStaff!=null)foreach(string id in team.FullStaff){
                var staff=DataBase<DataStaffs,DataStaff>.Get(id);
                if(staff!=null && staff.TeamId==team.Id && staff.Role==card.Role){selected=staff;break;}
            }
            replaced.Add((card,card._staff));card.Init(selected);
        }
    }
    static void Restore(){
        foreach(var pair in replaced)if(pair.Card!=null)pair.Card.Init(pair.Staff);
        replaced.Clear();
    }
    static bool Open(object __0){
        var staff=EmSkinUi.Field(__0,"Staff") as DataStaff;
        if(staff!=null)ui.Call("Nav","Staff",staff);
        return false;
    }
    static void Clear(){replaced.Clear();}
}
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;
internal static class QualifierResults
{
    static EmSkinUi ui;
    internal static void Attach(EmSkinUi bridge,Harmony patches){
        ui=bridge;
        patches.Patch(AccessTools.Method(ui.Type("Invites"),"Qualified"),prefix:new HarmonyMethod(typeof(QualifierResults),nameof(Qualified)));
    }
    static bool Qualified(DataTournament __0)
    {
        var ev=ui.Call("Invites","Info",__0);if(ev==null)return true;
        var cal=EmSkinUi.Field(ev,"Cal");
        if(cal==null || EmSkinUi.Field(cal,"QualFor")==null)return true;
        int count=EmSkinUi.Field<int>(cal,"QualCount");if(count<=0)return true;
        var main=ui.Call("Invites","MainOf",ev);if(main==null)return true;
        var ids=new List<string>();
        var stages=__0.Stages;
        var participants=stages!=null && stages.Count>0?stages[stages.Count-1]?.Participants:null;
        if(participants!=null)foreach(var record in participants)
            if(record!=null && record.IsAdvanced && !ids.Contains(record.TeamId))ids.Add(record.TeamId);
        if(ids.Count==0 && __0.FinalList!=null){
            var final=new List<TournamentFinalData>();
            foreach(var record in __0.FinalList)if(record!=null && record.Place>0)final.Add(record);
            ids.AddRange(final.OrderBy(r=>r.Place).Take(count).Select(r=>r.TeamId).Distinct());
        }
        if(ids.Count==0)return true;
        var day=new DateTime(GlobalValues.CurrentDate.Ticks).Date;
        ui.Call("Invites","Load",day);
        string eventId=EmSkinUi.Field<string>(main,"Id");
        var records=(IDictionary)ui.Static("Invites","_recs");
        if(!records.Contains(eventId))ui.Call("Invites","Add",day,eventId,"-",'S');
        var statuses=(IDictionary)EmSkinUi.Field(records[eventId],"St");
        bool mine=false;
        foreach(var id in ids.Take(count)){
            if(statuses.Contains(id) && ui.Call("Invites","Booked",statuses[id]) is true)continue;
            ui.Call("Invites","Add",day,eventId,id,'Q');
            mine|=id==GlobalValues.TeamId;
        }
        if(mine)ui.Call("Invites","QualifiedMail",ev,main);
        BetterPlugin.Instance.Log.LogInfo("[Better/Qualifiers] "+__0.Name+" -> "+eventId+" (matches="+(__0.MatchIdList?.Count??0)+"): "+string.Join(", ",ids.Take(count)));
        return false;
    }
}

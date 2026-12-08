using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class TalentReports
{
    public sealed record Sample(string Id,float Skill,int Maps,int Kills,int Deaths);
    public sealed record Snapshot(DateTime Date,Sample[] Players);
    static EmSkinUi ui;
    static string checkedDay, scanScope;
    static IntPtr database;
    static int cursor;
    static readonly List<Sample> samples=new();
    static bool Current(string entry,string tag,DateTime day){
        if(entry==null)return false;
        // Snapshot.Date is always the first JSON property written by this mod.
        string prefix=tag+"{\"Date\":\""+day.ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture);
        return entry.StartsWith(prefix,StringComparison.Ordinal);
    }
    static readonly Dictionary<string,string> reasons=new();
    static string reasonSlot;
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge;checkedDay=null;reasons.Clear();
        TalentReportMail.Attach(bridge,patches);
        AnnualProspects.Attach(bridge);
        MonthlyProspects.Attach(bridge);
        patches.Patch(AccessTools.Method(ui.Type("GrowthPath"),"Target"),postfix:new HarmonyMethod(typeof(TalentReports),nameof(Target)));
    }
    static void Target(DataPlayer __0,float __3,float __4,float __5,bool __6,float __13,ref float __result)
    {
        float room=__13-__4;
        if(__0==null || __3>=22 || __6 || __5<=0 || room<0.5f || !__0.IsActiveForTrainings())return;
        __result=Math.Max(__result,__4+Math.Min(room,0.018f*Math.Min(1,__5)));
    }
    static void Development(DataPlayer __0,bool __2,object __result)
    {
        if(!__2 || __0.TeamId!=GlobalValues.TeamId || __0.Age>21)return;
        if(reasonSlot!=SlotController.CurrentSlot){reasons.Clear();reasonSlot=SlotController.CurrentSlot;}
        float F(string n)=>EmSkinUi.Field<float>(__result,n);
        reasons[__0.Id]=ModLocale.Pick(
            $"{__0.Nick}: карт за 90 дней {F("Maps"):0}, коэффициент практики {F("Play"):0.00}, тренера {F("Coach"):0.00}, продуктивности {F("Prod"):0.00}. Расчёт за год: рост {F("Grow"):0.00}, спад {F("Decline"):0.00}.",
            $"{__0.Nick}: 90-day maps {F("Maps"):0}, practice {F("Play"):0.00}, coach {F("Coach"):0.00}, productivity {F("Prod"):0.00}. Annual model: growth {F("Grow"):0.00}, decline {F("Decline"):0.00}.");
    }
    internal static void Tick()
    {
        if(ui==null || ui.Static("Day","Running") is true)return;
        var day=new DateTime(GlobalValues.CurrentDate.Ticks).Date;
        var team=GlobalValues.DataTeam;if(team==null)return;
        if(database!=team.Pointer){checkedDay=scanScope=null;database=team.Pointer;}
        string dayScope=SlotController.CurrentSlot+"|"+team.Id+"|"+day.Ticks;
        if(checkedDay==dayScope)return;
        var players=DataBase<DataPlayers,DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
        if(players==null || players.Count==0)return;
        string key="better-prospect-reports:"+team.Id;
        var stats=DataBase<PlayerStatsDatabase,EntityStats>.Get(key);
        if(stats==null){stats=new EntityStats(key);DataBase<PlayerStatsDatabase,EntityStats>.Add(stats);}
        var keys=stats._tournamentHistory??=new();
        AnnualProspects.Tick(ui,team,day,keys);
        AcademyMail.Monthly(team,day,keys);
        MonthlyProspects.Tick(ui,team,day,keys);
        if(AnnualProspects.IsFinished && MonthlyProspects.IsFinished) checkedDay=dayScope;
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal sealed record AnnualPlace(int Year,int Place,string Nick,string Surname);
internal static class HistoricalTop20
{
    private static EmSkinUi ui;
    private static List<AnnualPlace> history;
    private static Dictionary<string,AnnualPlace[]> byNick=new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<string,string[]> identities;
    private static readonly HashSet<string> reported=new();
    internal static void Attach(EmSkinUi bridge,Harmony patches)
    {
        ui=bridge; reported.Clear();
        history=Parse(Read("historical_top20.csv"));
        byNick=history.GroupBy(r=>r.Nick,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.OrderByDescending(r=>r.Year).ToArray(),StringComparer.OrdinalIgnoreCase);
        identities=HistoryRules.ParseIdentities(Read("historical_identities.csv"));
        // Trophies.TopOf is a one-line forwarding method that callers can inline
        // before our patches attach. Add strip items directly in FilledCups.
        patches.Patch(AccessTools.Method(ui.Type("PlayerStats"),"Load"),postfix:new HarmonyMethod(typeof(HistoricalTop20),nameof(Filled)));
        BetterPlugin.Instance.Log.LogInfo("[Better/Top20] Loaded 260 historical placements; direct profile-strip integration active.");
    }
    private static string Read(string name)
    {
        using var stream=typeof(HistoricalTop20).Assembly.GetManifestResourceStream("IamgriBetter."+name);
        using var reader=new StreamReader(stream); return reader.ReadToEnd();
    }
    internal static List<AnnualPlace> Parse(string csv)
    {
        var rows=csv.Split('\n').Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Trim().Split(';'))
            .Select(a=>new AnnualPlace(int.Parse(a[0]),int.Parse(a[1]),HistoryRules.Nick(a[2]),HistoryRules.Normalize(a[3]))).ToList();
        if(rows.Count!=260 || rows.Any(r=>r.Year<2013 || r.Year>2025 || r.Place<1 || r.Place>20) ||
            rows.GroupBy(r=>r.Year).Any(g=>g.Count()!=20 || g.Select(r=>r.Place).Distinct().Count()!=20 || g.Select(r=>r.Nick).Distinct().Count()!=20))
            throw new InvalidDataException("Invalid historical Top 20 catalog.");
        return rows;
    }
    private static AnnualPlace[] For(DataPlayer p)
    {
        if(p==null || GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot)) return Array.Empty<AnnualPlace>();
        string nick=HistoryRules.Nick(p.Nick);
        if(!byNick.TryGetValue(nick,out var candidates) || candidates.Length==0) return Array.Empty<AnnualPlace>();
        string surname=HistoryRules.Normalize(p.Surname);
        int startYear=GlobalValues.StartGameDate.Year, currentYear=GlobalValues.CurrentDate.Year;
        List<AnnualPlace> matches=null;
        for(int i=0;i<candidates.Length;i++)
        {
            var r=candidates[i];
            if(r.Year<startYear && r.Year<currentYear && (r.Surname==surname || HistoryRules.MatchesIdentity(p.Nick,p.Surname,identities)))
                (matches??=new List<AnnualPlace>()).Add(r);
        }
        return matches==null ? Array.Empty<AnnualPlace>() : matches.ToArray();
    }
    internal static bool AppendCups(DataPlayer player,IList cups)
    {
        bool added=false;
        foreach(var r in For(player))
        {
            if(cups.Cast<object>().Any(c=>Convert.ToInt32(EmSkinUi.Field(c,"Kind"))==1 && EmSkinUi.Field<int>(c,"Year")==r.Year)) continue;
            var item=Activator.CreateInstance(cups.GetType().GetGenericArguments()[0],true);
            EmSkinUi.Set(item,"Kind",Enum.ToObject(ui.Type("PlayerMain+CupKind"),1));
            EmSkinUi.Set(item,"Year",r.Year); EmSkinUi.Set(item,"Place",r.Place);
            EmSkinUi.Set(item,"Label","#"+r.Place+" best player in "+r.Year);
            EmSkinUi.Set(item,"When",new DateTime(r.Year,12,31,23,0,0));
            cups.Add(item); added=true;
        }
        if(added && reported.Add(SlotController.CurrentSlot+"|"+player.Id))
            BetterPlugin.Instance.Log.LogInfo("[Better/Top20] Profile "+player.Nick+": historical annual awards added directly to trophy strip.");
        return added;
    }
    private static void Filled(DataPlayer __0)
    {
        try
        {
            var places=For(__0);
            if(places.Length==0) return;
            if(ui.Static("TrophiesTab","_top") is not IList list) return;
            bool added=false;
            var itemType=list.GetType().GetGenericArguments()[0];
            foreach(var r in places)
            {
                bool exists=false;
                for(int i=0;i<list.Count;i++) if(EmSkinUi.Field<int>(list[i],"Year")==r.Year) { exists=true; break; }
                if(exists) continue;
                var item=Activator.CreateInstance(itemType,true);
                EmSkinUi.Set(item,"Year",r.Year); EmSkinUi.Set(item,"Place",r.Place);
                EmSkinUi.Set(item,"Name","#"+r.Place+" best player in "+r.Year);
                EmSkinUi.Set(item,"TeamId",""); EmSkinUi.Set(item,"Team",""); list.Add(item);
                added=true;
            }
            if(!added) return;
            var sorted=list.Cast<object>().OrderByDescending(x=>EmSkinUi.Field<int>(x,"Year")).ToArray();
            list.Clear(); foreach(var item in sorted)list.Add(item);
            ui.Call("TrophiesTab","Show");
        }
        catch(Exception e) { Warn(e); }
    }
    private static void Warn(Exception e) => BetterPlugin.Instance.Log.LogWarning("[Better/Top20] "+e.Message);
}

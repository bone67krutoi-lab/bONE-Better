using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
namespace IamgriBetter.History;
internal sealed record HistoricalMajor(string Id,DateTime Date,string Name,string Logo,string Mvp,string[] Players,int Tier=2,string Team="");
internal static class HistoryRules
{
    internal const string IdPrefixForMajor = "better-history-major:";
    internal static readonly DateTime Cutoff=new(2026,11,18);
    internal static bool Available(HistoricalMajor e,DateTime start,DateTime today) => e.Date<new DateTime(2026,1,1) || (e.Date<start.Date && e.Date<=today.Date);
    internal static string Normalize(string value) => new string((value??"").Normalize(NormalizationForm.FormD).Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)).ToArray()).ToLowerInvariant();
    internal static string Nick(string value) => Normalize(value) switch { "techno4"=>"techno", "saad4zin"=>"saadzin", "dev1ce"=>"device", "schneider"=>"znajder", "nbk"=>"nbk", "norbert"=>"n0rb3r7", "n0rb3rt"=>"n0rb3r7", var other=>other };
    internal static List<HistoricalMajor> ParseEvents(string csv,int tier=2)
    {
        var events=new List<HistoricalMajor>(); var ids=new HashSet<string>();
        foreach(var line in csv.Split('\n').Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)))
        {
            var a=line.Trim().Split(';');
            if((a.Length!=6 && a.Length!=7) || !DateTime.TryParseExact(a[1],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date) || date>=Cutoff || date.Year<2013) throw new InvalidDataException("Invalid historical event: "+line);
            var roster=a[5].Split('|').Select(Nick).ToArray();
            if(!ids.Add(a[0]) || (roster.Distinct().Count()!=roster.Length || (tier==2 ? roster.Length!=5 : roster.Length<5 || roster.Length>6)) || (tier==2 && !roster.Contains(Nick(a[4])))) throw new InvalidDataException("Duplicate or invalid roster: "+a[0]);
            events.Add(new(a[0],date,a[2],a[3],Nick(a[4]),roster,tier,a.Length==7?TeamKey(a[6]):""));
        }
        return events.OrderBy(e=>e.Date).ToList();
    }
    internal static Dictionary<string,string[]> ParseIdentities(string csv) => csv.Split('\n').Skip(1).Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Trim().Split(';')).ToDictionary(a=>Nick(a[0]),a=>a[1].Split('|').Select(Normalize).ToArray());
    internal static bool MatchesIdentity(string nick,string surname,Dictionary<string,string[]> identities) => identities.TryGetValue(Nick(nick),out var names) && names.Contains(Normalize(surname));
    internal static string TeamKey(string name) => Normalize(name) switch {
        "teamfalcons"=>"falcons", "furiaesports"=>"furia", "teamfuria"=>"furia", "auroragaming"=>"aurora", "mongolz"=>"themongolz", "legacyesports"=>"legacy", "teamvitality"=>"vitality", "teamliquid"=>"liquid", "teamspirit"=>"spirit", "fazeclan"=>"faze",
        "navi"=>"natusvincere", "gl"=>"gamerlegion", "nip"=>"ninjasinpyjamas", "mousesports"=>"mouz", "outsiders"=>"virtuspro",
        "gambitesports"=>"gambit", "skgaming"=>"sk", "envyus"=>"envy", "teamenvyus"=>"envy", "teamenvy"=>"envy", "teamldlc"=>"ldlc", "teamldlccom"=>"ldlc", "ldlccom"=>"ldlc",
        "g2esports"=>"g2", var other=>other };
    internal static bool IsHistorical(string id) => id?.StartsWith("better-history-",StringComparison.Ordinal)==true;
    internal static bool IsRmr(string name)
    {
        string k=Normalize(name);
        return k.Contains("iemnewyork2020northamerica")||k.Contains("iemnewyork2020cis")||k.Contains("rmr")||k.Contains("roadtorio")||k.Contains("epicleaguecis2021")||k.Contains("iemfall2021");
    }
    internal static bool PlayerEventAllowed(string name) => !IsRmr(name) && !Normalize(name).Contains("eslchallenger");
    internal static string ResolveTeam(string id,string name,string nick,IEnumerable<string> known)
    {
        var values=new[]{id,name,nick};
        // A first-team nickname must never give its trophies to a reserve or women's roster.
        if(values.Any(v=>{var key=Normalize(v);return key.Contains("academy")||key.Contains("junior")||key.Contains("female")||key.Contains("women")||key.EndsWith("youth")||key.EndsWith("reserves");})) return "";
        var keys=known as HashSet<string> ?? new HashSet<string>(known,StringComparer.Ordinal);
        return values.Select(TeamKey).FirstOrDefault(key=>key.Length>0 && keys.Contains(key))??"";
    }
    internal static string Id(HistoricalMajor e) => (e.Logo=="ESL Grand Slam"?"better-history-grandslam:":e.Tier==2?IdPrefixForMajor:"better-history-tier1:")+e.Id;
    internal static string TitleKey(string name) => Normalize(System.Text.RegularExpressions.Regex.Replace(name??"",@"\b(?:19|20)\d{2}\b","")).Replace("intelextrememasters","iem").Replace("eslone","esl");
    internal static bool SameEvent(HistoricalMajor e,string id,string name,int year)
    {
        if(id==Id(e)) return true;
        if(year!=e.Date.Year) return false;
        if(e.Logo=="ESL Grand Slam" && Normalize(name).Contains("grandslam")) return true;
        if(TitleKey(name)==TitleKey(e.Name)) return true;
        return e.Tier==2 && (Normalize(name).Contains(e.Id[..e.Id.LastIndexOf('-')].Replace("-","")) || (e.Id.StartsWith("jonkoping-") && Normalize(name).Contains("dreamhackwinter")));
    }
}


using System;
using System.Globalization;
namespace IamgriBetter.History;

internal sealed record CareerChoice(int Months,bool Supporters,bool Fictional,bool ExactPeriod=false,bool? CompatriotsOnly=null);
internal static class CareerOptionRules
{
    internal const string Anchor="better-career-options-v1|";
    internal static int Months(int n)=>Math.Clamp(n,0,999);
    internal static string ContractDate(int year,string nativeDate,bool november,DateTime novemberStart)
    {
        if(year<=0 && DateTime.TryParse(nativeDate,CultureInfo.InvariantCulture,DateTimeStyles.None,out var parsed))
            year=parsed.Year;
        return november && year==novemberStart.Year ? novemberStart.ToString("dd.MM.yyyy",CultureInfo.InvariantCulture) : nativeDate;
    }
    internal static bool Frozen(DateTime start,DateTime today,int months)=>months>0 && today>=start && today<start.AddMonths(Months(months));
    internal static string Encode(CareerChoice c)=>Anchor+Months(c.Months)+"|"+(c.Supporters?1:0)+"|"+(c.Fictional?1:0)+(c.ExactPeriod?"|exact":"")+(c.CompatriotsOnly.HasValue?"|comp:"+(c.CompatriotsOnly.Value?"1":"0"):"");
    internal static CareerChoice Decode(string text)
    {
        if(text==null || !text.StartsWith(Anchor,StringComparison.Ordinal))return null;
        var a=text.Substring(Anchor.Length).Split('|');
        if(a.Length<3 || a.Length>5 || !int.TryParse(a[0],NumberStyles.None,CultureInfo.InvariantCulture,out int months) || months<0 || months>999 ||
            (a[1]!="0" && a[1]!="1") || (a[2]!="0" && a[2]!="1"))return null;
        bool exact=false;
        bool? compatriots=null;
        for(int i=3;i<a.Length;i++)
        {
            if(a[i]=="exact" && !exact) exact=true;
            else if(a[i]=="comp:1" && !compatriots.HasValue) compatriots=true;
            else if(a[i]=="comp:0" && !compatriots.HasValue) compatriots=false;
            else return null;
        }
        return new(months,a[1]=="1",a[2]=="1",exact,compatriots);
    }
}

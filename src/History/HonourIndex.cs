using System;
using System.Collections.Generic;

namespace IamgriBetter.History;

internal sealed class HonourIndex
{
    private sealed record Entry(string Id,string Name,int Year,CareerHonour Honour);
    private readonly Dictionary<(int,string),CareerHonour> exact=new();
    private readonly Dictionary<(int,int),List<Entry>> byYear=new();
    private readonly EntityStats stats;
    private int count;
    internal HonourIndex(EntityStats stats){this.stats=stats;Sync();}

    internal void Sync()
    {
        var honours=stats._careerHonours;
        if(honours==null)return;
        for(;count<honours.Count;count++){
            var h=honours[count];if(h==null)continue;
            string id=h.TournamentId;int year=h.Year,tier=(int)h.Tier;
            if(id!=null)exact.TryAdd((tier,id),h);
            if(!byYear.TryGetValue((tier,year),out var entries))byYear[(tier,year)]=entries=new();
            entries.Add(new(id,h.TournamentName,year,h));
        }
    }

    internal CareerHonour Find(HistoricalMajor tournament)
    {
        if(exact.TryGetValue((tournament.Tier,HistoryRules.Id(tournament)),out var honour))return honour;
        if(byYear.TryGetValue((tournament.Tier,tournament.Date.Year),out var entries)){
            foreach(var entry in entries)
                if(HistoryRules.SameEvent(tournament,entry.Id,entry.Name,entry.Year))return entry.Honour;
        }
        return null;
    }
}

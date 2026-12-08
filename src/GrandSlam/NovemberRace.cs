using System;
using System.IO;
using System.Linq;
using System.Reflection;
using IamgriBetter.History;
namespace IamgriGrandSlam;

internal static class NovemberRace
{
    internal static void Seed(State state)
    {
        if(state.HistoricalSeed==20261117 || GlobalValues.StartGameDate.Ticks!=new DateTime(2026,11,17).Ticks) return;
        var players=DataBase<DataPlayers,DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
        var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        if(players==null || teams==null || players.Count==0 || teams.Count==0) return;
        var finals=season.Value;
        var teamKeys=finals.Select(e=>e.Team).ToHashSet(StringComparer.Ordinal);
        var clubs=new System.Collections.Generic.Dictionary<string,DataTeam>(StringComparer.Ordinal);
        for(int i=0;i<teams.Count && clubs.Count<teamKeys.Count;i++){
            var club=teams[i];
            if(club==null)continue;
            string key=HistoryRules.ResolveTeam(club.Id,club.Name,club.Nick,teamKeys);
            if(key.Length!=0)clubs.TryAdd(key,club);
        }
        if(clubs.Count!=teamKeys.Count)return;
        var needed=finals.SelectMany(e=>e.Players).ToHashSet(StringComparer.Ordinal);
        var idsByNick=new System.Collections.Generic.Dictionary<string,string>(StringComparer.Ordinal);
        int count=players.Count;
        for(int i=0;i<count && needed.Count>0;i++){
            var p=players[i];
            if(p==null)continue;
            string nick=HistoryRules.Nick(p.Nick);
            if(needed.Remove(nick))idsByNick.Add(nick,p.Id);
        }
        var baseline=new System.Collections.Generic.List<Result>();
        foreach(var e in finals)
        {
            string id=e.Id;
            var team=clubs[e.Team];
            var roster=e.Players.Select(n=>idsByNick.TryGetValue(n,out var pid)?pid:"historical-player:"+n).ToArray();
            baseline.Add(new Result{Key="2026:better-baseline:"+id,Slot=id=="cologne-2026"?"major-summer":id=="epl-24-2026"?"epl-fall":id=="iem-beijing-2026"?"iem-fall":"iem-may",Name=e.Name,Date=e.Date.Ticks,Category=id=="cologne-2026"?"Championship":"Masters",Winner=team.Id,WinnerName=team.Name,WinnerPlayers=roster});
        }
        // Only pre-career results are replaced. Results earned in the playable
        // career and persisted achievements/payments remain untouched.
        state.Results.RemoveAll(r=>r.Date<GlobalValues.StartGameDate.Ticks);
        foreach(var r in baseline) Engine.Add(state,r);
        if(state.InitialRace==1) for(int i=0;i<state.Achievements.Count;i++) state.Achievements[i]=state.Achievements[i] with { Race=state.Achievements[i].Race+6 };
        state.InitialRace=7;state.HistoricalSeed=20261117;
        Plugin.Instance.Log.LogInfo("[GrandSlam] November baseline: season VII, NAVI/Atlanta, Falcons/Cologne, Vitality/EPL24, MOUZ/Beijing; no historical prize payments.");
    }
    private static readonly Lazy<HistoricalMajor[]> season=new(()=>{
        string Read(string file){
            using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("IamgriBetter."+file);
            using var reader=new StreamReader(stream);return reader.ReadToEnd();
        }
        var events=HistoryRules.ParseEvents(Read("historical_tier1.csv"),0);
        events.AddRange(HistoryRules.ParseEvents(Read("historical_majors.csv")));
        string[] ids={"iem-atlanta-2026","cologne-2026","epl-24-2026","iem-beijing-2026"};
        return ids.Select(id=>events.Single(e=>e.Id==id)).ToArray();
    });
}

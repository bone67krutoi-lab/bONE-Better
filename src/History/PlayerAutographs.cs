using System;
using System.Collections.Generic;
using System.Linq;

namespace IamgriBetter.History;

internal static class PlayerAutographs
{
    internal sealed record Issue(string Event,string Club,string Nick,DateTime Date,string TournamentId,int[] Amounts,
        string HistoricalClub = null);

    internal static List<Issue> Editions(Dictionary<string,List<Issue>> catalog,string player)
    {
        if(!catalog.TryGetValue(player,out var entries))return new();
        return entries.OrderByDescending(i=>i.Date)
            .DistinctBy(i=>string.IsNullOrEmpty(i.TournamentId)
                ? (i.Club, i.Event, i.Date) : (i.Club, i.TournamentId, DateTime.MinValue))
            .ToList();
    }

    internal static IEnumerable<int> IndexShares(Il2CppSystem.Collections.Generic.List<DataTeam> teams,
        Dictionary<string,List<Issue>> catalog, Dictionary<string,string> knownClubs)
    {
        for(int n=0;n<teams.Count;n++){
            yield return 0;
            var team=teams[n];
            if(team==null)continue;
            if(!team.IsAcademy)
            {
                string id=team.Id;
                knownClubs.TryAdd(HistoryRules.TeamKey(id),id);
                knownClubs.TryAdd(HistoryRules.TeamKey(team.Name),id);
                knownClubs.TryAdd(HistoryRules.TeamKey(team.Nick),id);
            }
            var payouts=team.StickerPayouts;
            if(payouts==null)continue;
            for(int i=0;i<payouts.Count;i++){
                yield return 0;
                var payout=payouts[i];
                var shares=payout?.Stickers;
                if(shares==null)continue;
                string club=string.IsNullOrEmpty(payout.TeamId)?team.Id:payout.TeamId;
                for(int j=0;j<shares.Count;j++){
                    var share=shares[j];
                    if(share==null || share.IsTeamSticker || string.IsNullOrEmpty(share.PlayerId))continue;
                    string id=share.PlayerId;
                    if(!catalog.TryGetValue(id,out var entries))catalog[id]=entries=new List<Issue>();
                    string nick=string.IsNullOrWhiteSpace(share.Nick)?DataBase<DataPlayers,DataPlayer>.Get(id)?.Nick??id:share.Nick;
                    entries.Add(new Issue(payout.TournamentName,club,nick,new DateTime(payout.PaidDate.Ticks),
                        payout.TournamentId,new[]{share.Paper,share.Glitter,share.Holo,share.Gold}));
                }
            }
        }
    }
}

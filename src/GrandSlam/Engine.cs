using System;
using System.Collections.Generic;
using System.Linq;

namespace IamgriGrandSlam;

public static class Engine
{
	public static string[] CommonCore(IEnumerable<Result> wins)
	{
		return wins.Select((Result x) => x.WinnerPlayers.AsEnumerable()).Aggregate((IEnumerable<string> a, IEnumerable<string> b) => a.Intersect<string>(b, StringComparer.Ordinal)).Distinct()
			.OrderBy<string, string>((string x) => x, StringComparer.Ordinal)
			.ToArray();
	}

	public static List<Result>? WinningSet(IEnumerable<Result> source, string team, Rules rules)
	{
		string team2 = team;
		foreach (List<Result> item in Choose((from x in source.Where((Result x) => x.Winner == team2 && x.WinnerPlayers.Distinct().Count() >= 3 && (x.Category == "Masters" || x.Category == "Championship")).GroupBy<Result, string>((Result x) => x.Key, StringComparer.Ordinal)
			select x.First()).ToList(), 4))
		{
			if (item.Count((Result x) => x.Category == "Championship") >= 1 && CommonCore(item).Length >= 3)
			{
				return item;
			}
		}
		return null;
	}

	private static IEnumerable<List<Result>> Choose(List<Result> items, int n, int start = 0)
	{
		if (n == 0)
		{
			yield return new List<Result>();
			yield break;
		}
		for (int i = start; i <= items.Count - n; i++)
		{
			foreach (List<Result> item in Choose(items, n - 1, i + 1))
			{
				item.Insert(0, items[i]);
				yield return item;
			}
		}
	}

	public static Projection Project(State state)
	{
		Projection p = new Projection { Season = Math.Max(1,state.InitialRace) };
		Rules rules = state.Rules;
		Dictionary<string, GrandSlamAchievement> anchors = state.Achievements.GroupBy<GrandSlamAchievement, string>((GrandSlamAchievement a) => a.CompletionTournamentId, StringComparer.Ordinal).ToDictionary<IGrouping<string, GrandSlamAchievement>, string, GrandSlamAchievement>((IGrouping<string, GrandSlamAchievement> g) => g.Key, (IGrouping<string, GrandSlamAchievement> g) => g.First(), StringComparer.Ordinal);
		List<Result> list = (from x in state.Results
			group x by x.Key into x
			select x.First() into x
			orderby x.Date
			select x).ThenBy<Result, string>((Result x) => x.Key, StringComparer.Ordinal).ToList();
		int num = list.FindLastIndex((Result e) => anchors.ContainsKey(e.Key));
		int num2 = -1;
		foreach (Result item in list)
		{
			num2++;
			if (p.Active.Count >= rules.Window)
			{
				p.Active.RemoveRange(0, p.Active.Count - rules.Window + 1);
			}
			Result element = new Result
			{
				Key = item.Key,
				Winner = item.Loser,
				WinnerPlayers = item.LoserPlayers,
				Category = item.Category
			};
			bool flag = item.Loser.Length > 0 && WinningSet(p.Active.Append(element), item.Loser, rules) != null;
			p.Active.Add(item);
			if (anchors.TryGetValue(item.Key, out var value))
			{
				p.Awards.Add(new Award
				{
					Key = value.SourceKey,
					Kind = "Grand Slam Winner",
					Team = value.WinnerTeamId,
					Name = value.WinnerName,
					Season = value.Race,
					Amount = value.PrizeMoney,
					Date = value.Date,
					CorePlayers = value.Recipients.Select((PrizeRecipient r) => r.PlayerId).ToArray(),
					Players = value.Recipients.Select((PrizeRecipient r) => r.PlayerId).ToArray(),
					Events = value.WinningEvents,
					EventKeys = Array.Empty<string>()
				});
				p.Season = Math.Max(p.Season, value.Race + 1);
				p.Active.Clear();
			}
			else if (num2 > num)
			{
				List<Result> list2 = WinningSet(p.Active, item.Winner, rules);
				if (list2 != null)
				{
					p.Awards.Add(MakeAward(item, p.Season, "Grand Slam Winner", rules.GrandPrize, list2));
					p.Season++;
					p.Active.Clear();
				}
				else if (flag)
				{
					p.Awards.Add(MakeAward(item, p.Season, "Giant Killer", rules.KillerPrize, new List<Result> { item }));
				}
			}
		}
		foreach (IGrouping<string, Result> item2 in from x in p.Active
			where x.Winner.Length > 0
			group x by x.Winner)
		{
			List<Result> list3 = item2.ToList();
			List<Result> list4 = new List<Result>();
			int num3 = Math.Min(4, list3.Count);
			while (num3 >= 1 && list4.Count == 0)
			{
				list4 = (from s in Choose(list3, num3)
					where s.All((Result x) => x.WinnerPlayers.Length >= 3) && s.Select((Result x) => x.WinnerPlayers.AsEnumerable()).Aggregate((IEnumerable<string> a, IEnumerable<string> b) => a.Intersect(b)).Count() >= 3
					orderby s.Count((Result x) => x.Category == "Championship") descending, p.Active.IndexOf(s[0]) descending
					select s).FirstOrDefault() ?? new List<Result>();
				num3--;
			}
			if (list4.Count != 0)
			{
				p.Races.Add(new Race
				{
					Team = item2.Key,
					Name = list3.Last().WinnerName,
					Wins = list4.Count,
					Remaining = Math.Max(0, rules.Window - (p.Active.Count - p.Active.IndexOf(list4[0]))),
					Masters = list4.Count((Result x) => x.Category == "Masters"),
					Championships = list4.Count((Result x) => x.Category == "Championship"),
					Events = list4.Select((Result x) => x.Name).ToArray(),
					EventKeys = list4.Select((Result x) => x.Key).ToArray()
				});
			}
		}
		p.Races = (from x in p.Races
			orderby x.Wins descending, x.Name
			select x).ToList();
		return p;
	}

	private static Award MakeAward(Result e, int season, string kind, long amount, List<Result> wins)
	{
		return new Award
		{
			Key = e.Key + "/" + kind,
			Kind = kind,
			Team = e.Winner,
			Name = e.WinnerName,
			Season = season,
			Amount = amount,
			Players = (from x in e.WinnerPlayers.Distinct()
				orderby x
				select x).ToArray(),
			CorePlayers = CommonCore(wins),
			EventKeys = wins.Select((Result x) => x.Key).ToArray(),
			Events = wins.Select((Result x) => x.Name).ToArray(),
			Date = e.Date
		};
	}

	public static bool Add(State state, Result result)
	{
		Result result2 = result;
		if (result2.Category != "Masters" && result2.Category != "Championship")
		{
			return false;
		}
		if (state.Results.Any((Result x) => x.Key == result2.Key))
		{
			return false;
		}
		state.Results.Add(result2);
		return true;
	}
}

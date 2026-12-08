using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;

namespace IamgriThirdPlace;

public static class ThirdPlaceManager
{
	private static readonly System.Collections.Generic.Dictionary<string, string> DeciderMatches = new System.Collections.Generic.Dictionary<string, string>();

	private static readonly System.Collections.Generic.HashSet<string> AllDeciderMatchIds = new System.Collections.Generic.HashSet<string>();

	private static readonly System.Collections.Generic.HashSet<string> PaidDeciders = new System.Collections.Generic.HashSet<string>();

	private static ManualLogSource Log => ThirdPlacePlugin.Logger;

	private static string scope = "";
    private static string scopeKey;
    private static readonly System.Collections.Generic.Dictionary<long,System.Collections.Generic.HashSet<string>> calendar=new();
    private static readonly System.Collections.Generic.Dictionary<string,long> dates=new();
    private static readonly System.Collections.Generic.HashSet<string> undated=new();
    private static long lastLookup=-1;

    private static void Index(string id,long day){
        if(dates.TryGetValue(id,out var old)){
            if(old==day)return;
            calendar[old].Remove(id);
        }
        dates[id]=day;
        if(!calendar.TryGetValue(day,out var ids))calendar[day]=ids=new();
        ids.Add(id);
        undated.Remove(id);
    }
    private static string[] OnDate(Il2CppSystem.DateTime date){
        EnsureScope();
        long day=date.Ticks/System.TimeSpan.TicksPerDay;
        if(undated.Count>0 && lastLookup!=day){
            lastLookup=day;
            bool changed=false;
            foreach(var id in new System.Collections.Generic.List<string>(undated)){
                var match=GetMatch(id);
                if(match==null)continue;
                Index(id,match.Date.Ticks/System.TimeSpan.TicksPerDay);
                changed=true;
            }
            if(changed)SaveDeciderMatches();
        }
        return calendar.TryGetValue(day,out var ids)?new System.Collections.Generic.List<string>(ids).ToArray():System.Array.Empty<string>();
    }
	private static string SaveFilePath => Path.Combine(Paths.ConfigPath, "IamgriBetter", "thirdplace-" + scope + ".txt");
	private static void EnsureScope()
	{
		string key = (SlotController.CurrentSlot ?? "") + "|" + (GlobalValues.TeamId ?? "");
		if(key==scopeKey)return;
        scopeKey=key;
        string current = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)));
		if (scope == current) return;
		scope = current;
        calendar.Clear();dates.Clear();undated.Clear();lastLookup=-1;
		DeciderMatches.Clear(); AllDeciderMatchIds.Clear(); PaidDeciders.Clear();
		Directory.CreateDirectory(Path.GetDirectoryName(SaveFilePath));
		LoadDeciderMatches();
	}

	public static void LoadDeciderMatches()
	{
		bool isEnabled;
		try
		{
			if (!File.Exists(SaveFilePath))
			{
				return;
			}
			string[] array = File.ReadAllLines(SaveFilePath);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i]?.Trim();
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				if(text.StartsWith("DATE:",System.StringComparison.Ordinal)){
                    var split=text.IndexOf('|',5);
                    if(split>5 && long.TryParse(text.Substring(5,split-5),out long day))Index(text.Substring(split+1),day);
                    continue;
                }
                if (text.StartsWith("PAID:", System.StringComparison.OrdinalIgnoreCase))
				{
					string text2 = text.Substring(5).Trim();
					if (!string.IsNullOrEmpty(text2))
					{
						PaidDeciders.Add(text2);
					}
					continue;
				}
				string[] array2 = text.Split('=');
				if (array2.Length == 2)
				{
					string text3 = array2[0].Trim();
					string text4 = array2[1].Trim();
					if (!string.IsNullOrEmpty(text3) && !string.IsNullOrEmpty(text4))
					{
						DeciderMatches[text3] = text4;
						AllDeciderMatchIds.Add(text4);
                        if(!dates.ContainsKey(text4))undated.Add(text4);
					}
				}
			}
			ManualLogSource log = Log;
			if (log != null)
			{
				BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(78, 2, out isEnabled);
				if (isEnabled)
				{
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] Loaded ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(DeciderMatches.Count);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" saved decider matches and ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(PaidDeciders.Count);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" paid records from disk.");
				}
				log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
			}
		}
		catch (System.Exception ex)
		{
			ManualLogSource log = Log;
			if (log != null)
			{
				BepInExWarningLogInterpolatedStringHandler bepInExWarningLogInterpolatedStringHandler = new BepInExWarningLogInterpolatedStringHandler(46, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExWarningLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] LoadDeciderMatches error: ");
					bepInExWarningLogInterpolatedStringHandler.AppendFormatted(ex.Message);
				}
				log.LogWarning(bepInExWarningLogInterpolatedStringHandler);
			}
		}
	}

	public static void SaveDeciderMatches()
	{
		try
		{
			System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>();
			foreach (System.Collections.Generic.KeyValuePair<string, string> deciderMatch in DeciderMatches)
			{
				list.Add(deciderMatch.Key + "=" + deciderMatch.Value);
			}
			foreach(var pair in dates)if(AllDeciderMatchIds.Contains(pair.Key))list.Add("DATE:"+pair.Value+"|"+pair.Key);
            foreach (string paidDecider in PaidDeciders)
			{
				list.Add("PAID:" + paidDecider);
			}
			string temp = SaveFilePath + ".tmp"; File.WriteAllLines(temp, list); File.Move(temp, SaveFilePath, true);
		}
		catch
		{
		}
	}

	public static string GetGrandFinalMatchId(DataTournament tournament)
	{
		if (tournament == null || tournament.Stages == null)
		{
			return null;
		}
		try
		{
			for (int i = 0; i < tournament.Stages.Count; i++)
			{
				PlayOffStage playOffStage = tournament.Stages[i]?.TryCast<PlayOffStage>();
				if (playOffStage == null || playOffStage._allBuckets == null)
				{
					continue;
				}
				for (int j = 0; j < playOffStage._allBuckets.Count; j++)
				{
					StageBucket stageBucket = playOffStage._allBuckets[j];
					if (stageBucket != null && (stageBucket.TypeMatch == TypeMatch.FINAL || stageBucket.TypeMatch == TypeMatch.UB_GRAND_FINAL) && stageBucket.Wins != 2 && stageBucket.Pairs != null && stageBucket.Pairs.Count > 0 && stageBucket.Pairs[0] != null)
					{
						return stageBucket.Pairs[0].MatchId;
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	public static bool IsDeciderMatch(DataMatch match)
	{
		// Both new and recovered deciders use FINAL. Other matches never need a storage lookup.
		if (match == null || match.Type != TypeMatch.FINAL)
		{
			return false;
		}
		EnsureScope();
		string matchId = match.Id;
		if (string.IsNullOrEmpty(matchId))
		{
			return false;
		}
		if (AllDeciderMatchIds.Contains(matchId))
		{
			return true;
		}
		try
		{
			if (!string.IsNullOrEmpty(match.TournamentId))
			{
				DataTournament dataTournament = ChunkedStorage<DataTournaments, DataTournament>.Get(match.TournamentId);
				if (dataTournament != null && TournamentFilter.IsEligible(dataTournament))
				{
					DataMatch dataMatch = FindExistingDeciderMatch(dataTournament);
					if (dataMatch != null && dataMatch.Id == matchId)
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	public static string GetDeciderMatchId(DataTournament tournament)
	{
		EnsureScope();
		if (tournament == null)
		{
			return null;
		}
		string key = tournament.Id ?? "";
		if (DeciderMatches.TryGetValue(key, out var value))
		{
			return value;
		}
		return FindExistingDeciderMatch(tournament)?.Id;
	}

	public static DataMatch FindExistingDeciderMatch(DataTournament tournament)
	{
		EnsureScope();
		if (tournament == null)
		{
			return null;
		}
		string key = tournament.Id ?? "";
		string grandFinalMatchId = GetGrandFinalMatchId(tournament);
		if (DeciderMatches.TryGetValue(key, out var value))
		{
			DataMatch match = GetMatch(value);
			if (match != null && match.TournamentId == tournament.Id && match.Type == TypeMatch.FINAL && match.Id != grandFinalMatchId)
			{
				AllDeciderMatchIds.Add(match.Id); Index(match.Id,match.Date.Ticks/System.TimeSpan.TicksPerDay);
				return match;
			}
			DeciderMatches.Remove(key);
			if (match != null)
			{
				AllDeciderMatchIds.Remove(match.Id);
                    if(dates.Remove(match.Id,out var day))calendar[day].Remove(match.Id);
                    undated.Remove(match.Id);
			}
			SaveDeciderMatches();
		}
		if (GetSemifinalStatus(tournament, out var loser1Id, out var loser2Id, out var _) && !string.IsNullOrEmpty(loser1Id) && !string.IsNullOrEmpty(loser2Id) && tournament.MatchIdList != null)
		{
			Il2CppSystem.Collections.Generic.HashSet<string>.Enumerator enumerator = tournament.MatchIdList.GetEnumerator();
			while (enumerator.MoveNext())
			{
				string current = enumerator.Current;
				if (string.IsNullOrEmpty(grandFinalMatchId) || !(current == grandFinalMatchId))
				{
					DataMatch match2 = GetMatch(current);
					if (match2 != null && match2.Type == TypeMatch.FINAL && ((match2.Team1Id == loser1Id && match2.Team2Id == loser2Id) || (match2.Team1Id == loser2Id && match2.Team2Id == loser1Id)))
					{
						DeciderMatches[key] = match2.Id;
						AllDeciderMatchIds.Add(match2.Id); Index(match2.Id,match2.Date.Ticks/System.TimeSpan.TicksPerDay);
						SaveDeciderMatches();
						return match2;
					}
				}
			}
		}
		return null;
	}

	public static DataMatch GetMatch(string matchId)
	{
		if (string.IsNullOrEmpty(matchId))
		{
			return null;
		}
		try
		{
			return ChunkedStorage<MatchStorage, DataMatch>.Get(matchId);
		}
		catch
		{
			return null;
		}
	}

	public static string GetMatchLoserId(DataMatch m)
	{
		if (m == null || !m.IsMatchOver)
		{
			return null;
		}
		try
		{
			string winnerId = m.WinnerId;
			if (!string.IsNullOrEmpty(winnerId))
			{
				if (winnerId == m.Team1Id)
				{
					return m.Team2Id;
				}
				if (winnerId == m.Team2Id)
				{
					return m.Team1Id;
				}
			}
			string losserId = m.LosserId;
			if (!string.IsNullOrEmpty(losserId))
			{
				return losserId;
			}
			if (m.Team1Score > m.Team2Score)
			{
				return m.Team2Id;
			}
			if (m.Team2Score > m.Team1Score)
			{
				return m.Team1Id;
			}
			if (m.IsTeamOneWon)
			{
				return m.Team2Id;
			}
			return null;
		}
		catch
		{
			return null;
		}
	}

	public static Il2CppSystem.DateTime GetFinalDate(DataTournament tournament, PlayOffStage playoff, StageBucket semiBucket, StageBucket finalBucket)
	{
		if (finalBucket != null && finalBucket.Pairs != null && finalBucket.Pairs.Count > 0)
		{
			DataMatch match = GetMatch(finalBucket.Pairs[0].MatchId);
			if (match != null && !match.Date.Equals(default(Il2CppSystem.DateTime)))
			{
				return match.Date;
			}
		}
		if (finalBucket != null && !finalBucket.DateTime.Equals(default(Il2CppSystem.DateTime)))
		{
			return finalBucket.DateTime;
		}
		if (tournament != null && tournament.MatchIdList != null)
		{
			Il2CppSystem.Collections.Generic.HashSet<string>.Enumerator enumerator = tournament.MatchIdList.GetEnumerator();
			while (enumerator.MoveNext())
			{
				DataMatch match2 = GetMatch(enumerator.Current);
				if (match2 != null && (match2.Type == TypeMatch.FINAL || match2.Type == TypeMatch.UB_GRAND_FINAL || match2.Type == TypeMatch.UB_FINAL) && !match2.Date.Equals(default(Il2CppSystem.DateTime)))
				{
					return match2.Date;
				}
			}
		}
		if (semiBucket != null && !semiBucket.DateTime.Equals(default(Il2CppSystem.DateTime)))
		{
			try
			{
				return semiBucket.DateTime.AddDays(1.0);
			}
			catch
			{
			}
		}
		return tournament?.DateEnd ?? default(Il2CppSystem.DateTime);
	}

	public static Il2CppSystem.DateTime GetTournamentFinalDate(DataTournament tournament)
	{
		if (tournament == null || tournament.Stages == null)
		{
			return tournament?.DateEnd ?? default(Il2CppSystem.DateTime);
		}
		PlayOffStage playOffStage = null;
		for (int i = 0; i < tournament.Stages.Count; i++)
		{
			Stage stage = tournament.Stages[i];
			if (stage != null)
			{
				playOffStage = stage.TryCast<PlayOffStage>();
				if (playOffStage != null)
				{
					break;
				}
			}
		}
		StageBucket semiBucket = null;
		StageBucket finalBucket = null;
		if (playOffStage != null && playOffStage._allBuckets != null)
		{
			for (int j = 0; j < playOffStage._allBuckets.Count; j++)
			{
				StageBucket stageBucket = playOffStage._allBuckets[j];
				if (stageBucket != null)
				{
					if (stageBucket.TypeMatch == TypeMatch.SEMI_FINAL || stageBucket.TypeMatch == TypeMatch.UB_SEMI_FINAL)
					{
						semiBucket = stageBucket;
					}
					else if (stageBucket.Wins != 2 && (stageBucket.TypeMatch == TypeMatch.FINAL || stageBucket.TypeMatch == TypeMatch.UB_FINAL || stageBucket.TypeMatch == TypeMatch.UB_GRAND_FINAL))
					{
						finalBucket = stageBucket;
					}
				}
			}
		}
		return GetFinalDate(tournament, playOffStage, semiBucket, finalBucket);
	}

	public static bool GetSemifinalStatus(DataTournament tournament, out string loser1Id, out string loser2Id, out Il2CppSystem.DateTime finalDate)
	{
		loser1Id = null;
		loser2Id = null;
		finalDate = default(Il2CppSystem.DateTime);
		if (tournament == null || tournament.Stages == null)
		{
			return false;
		}
		PlayOffStage playOffStage = null;
		for (int i = 0; i < tournament.Stages.Count; i++)
		{
			Stage stage = tournament.Stages[i];
			if (stage != null)
			{
				playOffStage = stage.TryCast<PlayOffStage>();
				if (playOffStage != null)
				{
					break;
				}
			}
		}
		if (playOffStage == null || playOffStage._allBuckets == null)
		{
			return false;
		}
		StageBucket stageBucket = null;
		StageBucket finalBucket = null;
		for (int j = 0; j < playOffStage._allBuckets.Count; j++)
		{
			StageBucket stageBucket2 = playOffStage._allBuckets[j];
			if (stageBucket2 != null && (stageBucket2.TypeMatch & (TypeMatch.LB_ROUND_1 | TypeMatch.LB_QUARTER | TypeMatch.LB_SEMI_FINAL | TypeMatch.LB_FINAL)) != 0) return false;
			if (stageBucket2 != null)
			{
				if (stageBucket2.TypeMatch == TypeMatch.SEMI_FINAL || stageBucket2.TypeMatch == TypeMatch.UB_SEMI_FINAL)
				{
					stageBucket = stageBucket2;
				}
				else if (stageBucket2.Wins != 2 && (stageBucket2.TypeMatch == TypeMatch.FINAL || stageBucket2.TypeMatch == TypeMatch.UB_FINAL || stageBucket2.TypeMatch == TypeMatch.UB_GRAND_FINAL))
				{
					finalBucket = stageBucket2;
				}
			}
		}
		finalDate = GetFinalDate(tournament, playOffStage, stageBucket, finalBucket);
		if (stageBucket == null || stageBucket.Pairs == null || stageBucket.Pairs.Count < 2)
		{
			return false;
		}
		DataMatch match = GetMatch(stageBucket.Pairs[0].MatchId);
		DataMatch match2 = GetMatch(stageBucket.Pairs[1].MatchId);
		if (match != null && match.IsMatchOver)
		{
			loser1Id = GetMatchLoserId(match);
		}
		if (match2 != null && match2.IsMatchOver)
		{
			loser2Id = GetMatchLoserId(match2);
		}
		if (string.IsNullOrEmpty(loser1Id))
		{
			return !string.IsNullOrEmpty(loser2Id);
		}
		return true;
	}

	public static DataMatch EnsureDeciderMatch(DataTournament tournament)
	{
		if (tournament == null || !TournamentFilter.IsEligible(tournament))
		{
			return null;
		}
		try
		{
			if (tournament.PrizeFundList != null && tournament.PrizeFundList.Count >= 4)
			{
				int num = tournament.PrizeFundList[2] + tournament.PrizeFundList[3];
				if (num > 0 && tournament.PrizeFundList[2] == tournament.PrizeFundList[3])
				{
					int num2 = (int)((double)num * 0.6);
					int value = num - num2;
					tournament.PrizeFundList[2] = num2;
					tournament.PrizeFundList[3] = value;
				}
			}
		}
		catch
		{
		}
		string key = tournament.Id ?? "";
		DataMatch dataMatch = FindExistingDeciderMatch(tournament);
		if (dataMatch != null)
		{
			EnsureBucketInPlayoff(tournament, dataMatch);
			if (dataMatch.IsMatchOver)
			{
				CheckAndUpdateFinalList(tournament);
			}
			return dataMatch;
		}
		if (!GetSemifinalStatus(tournament, out var loser1Id, out var loser2Id, out var finalDate))
		{
			return null;
		}
		if (string.IsNullOrEmpty(loser1Id) || string.IsNullOrEmpty(loser2Id) || loser1Id == loser2Id)
		{
			return null;
		}
		bool isEnabled = false;
		try
		{
			DataTeam dataTeam = DataBase<DataTeams, DataTeam>.Get(loser1Id);
			DataTeam dataTeam2 = DataBase<DataTeams, DataTeam>.Get(loser2Id);
			if (dataTeam == null || dataTeam2 == null)
			{
				return null;
			}
			DataMatch dataMatch2 = new DataMatch(dataTeam, dataTeam2, tournament, TypeMatch.FINAL, SeriesType.Bo3, finalDate);
			ChunkedStorage<MatchStorage, DataMatch>.Add(dataMatch2);
			if (tournament.MatchIdList != null)
			{
				tournament.MatchIdList.Add(dataMatch2.Id);
			}
			DeciderMatches[key] = dataMatch2.Id;
			AllDeciderMatchIds.Add(dataMatch2.Id); Index(dataMatch2.Id,dataMatch2.Date.Ticks/System.TimeSpan.TicksPerDay);
			SaveDeciderMatches();
			ManualLogSource log = Log;
			if (log != null)
			{
				BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(77, 5, out isEnabled);
				if (isEnabled)
				{
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] Created 3rd place decider match for ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(tournament.Name);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(": ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(dataTeam.Name);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" vs ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(dataTeam2.Name);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" (Date: ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(finalDate.ToString("yyyy-MM-dd"));
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(", ID: ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(dataMatch2.Id);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(")");
				}
				log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
			}
			EnsureBucketInPlayoff(tournament, dataMatch2);
			return dataMatch2;
		}
		catch (System.Exception t)
		{
			ManualLogSource log2 = Log;
			if (log2 != null)
			{
				BepInExErrorLogInterpolatedStringHandler bepInExErrorLogInterpolatedStringHandler = new BepInExErrorLogInterpolatedStringHandler(52, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExErrorLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] Failed to create decider match: ");
					bepInExErrorLogInterpolatedStringHandler.AppendFormatted(t);
				}
				log2.LogError(bepInExErrorLogInterpolatedStringHandler);
			}
			return null;
		}
	}

	private static void EnsureBucketInPlayoff(DataTournament tournament, DataMatch decider)
	{
		if (tournament == null || tournament.Stages == null || decider == null)
		{
			return;
		}
		bool isEnabled = false;
		try
		{
			PlayOffStage playOffStage = null;
			for (int i = 0; i < tournament.Stages.Count; i++)
			{
				Stage stage = tournament.Stages[i];
				if (stage != null)
				{
					playOffStage = stage.TryCast<PlayOffStage>();
					if (playOffStage != null)
					{
						break;
					}
				}
			}
			if (playOffStage == null || playOffStage._allBuckets == null)
			{
				return;
			}
			bool isEnabled2 = false;
			for (int j = 0; j < playOffStage._allBuckets.Count; j++)
			{
				StageBucket stageBucket = playOffStage._allBuckets[j];
				if (stageBucket == null || stageBucket.Pairs == null)
				{
					continue;
				}
				for (int k = 0; k < stageBucket.Pairs.Count; k++)
				{
					if (stageBucket.Pairs[k] != null && stageBucket.Pairs[k].MatchId == decider.Id)
					{
						isEnabled2 = true;
						break;
					}
				}
			}
			if (isEnabled2)
			{
				return;
			}
			StageBucket stageBucket2 = new StageBucket();
			stageBucket2.Wins = 2;
			stageBucket2.Loses = 1;
			stageBucket2.SeriesType = decider.SeriesType;
			stageBucket2.TypeMatch = TypeMatch.FINAL;
			stageBucket2.DateTime = decider.Date;
			BucketPair bucketPair = new BucketPair();
			bucketPair.Team1Id = decider.Team1Id;
			bucketPair.Team2Id = decider.Team2Id;
			bucketPair.MatchId = decider.Id;
			if (stageBucket2.Pairs == null)
			{
				stageBucket2.Pairs = new Il2CppSystem.Collections.Generic.List<BucketPair>();
			}
			stageBucket2.Pairs.Add(bucketPair);
			playOffStage._allBuckets.Add(stageBucket2);
			ManualLogSource log = Log;
			if (log != null)
			{
				BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(66, 1, out isEnabled2);
				if (isEnabled)
				{
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] Added decider StageBucket to PlayOffStage for ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(tournament.Name);
				}
				log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
			}
		}
		catch (System.Exception t)
		{
			ManualLogSource log2 = Log;
			if (log2 != null)
			{
				BepInExErrorLogInterpolatedStringHandler bepInExErrorLogInterpolatedStringHandler = new BepInExErrorLogInterpolatedStringHandler(49, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExErrorLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] EnsureBucketInPlayoff error: ");
					bepInExErrorLogInterpolatedStringHandler.AppendFormatted(t);
				}
				log2.LogError(bepInExErrorLogInterpolatedStringHandler);
			}
		}
	}

	private static string lastSyncSlot;
	private static long lastSyncDayTicks = -1;
	private static int lastSyncMatchCount = -1;
	private static int lastSyncDeciderCount = -1;

	public static void SyncTodayMatches(bool force = true)
	{
		if (EnginePatch.SimulatingAi) return;
		bool isEnabled = false;
		try
		{
			Il2CppSystem.DateTime currentDate = GlobalValues.CurrentDate;
			Il2CppSystem.Collections.Generic.List<DataMatch> todayMatches = GlobalValues.TodayMatches;
			string slot = SlotController.CurrentSlot ?? "";
			int count = todayMatches?.Count ?? 0;
			if (!force && lastSyncSlot == slot && lastSyncDayTicks == currentDate.Ticks && lastSyncMatchCount == count && lastSyncDeciderCount == AllDeciderMatchIds.Count)
				return;
			lastSyncSlot = slot;
			lastSyncDayTicks = currentDate.Ticks;
			lastSyncMatchCount = count;
			lastSyncDeciderCount = AllDeciderMatchIds.Count;
			if (todayMatches != null)
			{
				var checkedTournaments=new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < todayMatches.Count; i++)
				{
					DataMatch dataMatch = todayMatches[i];
					if (dataMatch == null || string.IsNullOrEmpty(dataMatch.TournamentId) || !checkedTournaments.Add(dataMatch.TournamentId))
					{
						continue;
					}
					try
					{
						DataTournament dataTournament = ChunkedStorage<DataTournaments, DataTournament>.Get(dataMatch.TournamentId);
						if (dataTournament != null && TournamentFilter.IsEligible(dataTournament))
						{
							EnsureDeciderMatch(dataTournament);
						}
					}
					catch
					{
					}
				}
			}
			DataTournament dataTournament2 = BracketViewPatch.ActiveTournament ?? BracketViewPatch.CurrentTournament;
			if (dataTournament2 != null && TournamentFilter.IsEligible(dataTournament2))
			{
				EnsureDeciderMatch(dataTournament2);
			}
			if (todayMatches == null)
			{
				return;
			}
			foreach (string allDeciderMatchId in OnDate(currentDate))
			{
				DataMatch match = GetMatch(allDeciderMatchId);
				if (match == null || match.IsMatchOver || match.Date.Year != currentDate.Year || match.Date.Month != currentDate.Month || match.Date.Day != currentDate.Day)
				{
					continue;
				}
				bool isEnabled2 = false;
				for (int j = 0; j < todayMatches.Count; j++)
				{
					if (todayMatches[j] != null && todayMatches[j].Id == match.Id)
					{
						isEnabled2 = true;
						break;
					}
				}
				if (isEnabled2)
				{
					continue;
				}
				todayMatches.Add(match);
				bool t = MatchesEngine.IsOurMatch(match);
				ManualLogSource log = Log;
				if (log != null)
				{
					BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(93, 3, out isEnabled2);
					if (isEnabled)
					{
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] Injected decider match ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(match.Id);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" into GlobalValues.TodayMatches for ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(match.Date.ToString("yyyy-MM-dd"));
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" (IsOurMatch=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(t);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(")");
					}
					log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
				}
			}
		}
		catch (System.Exception t2)
		{
			ManualLogSource log2 = Log;
			if (log2 != null)
			{
				BepInExErrorLogInterpolatedStringHandler bepInExErrorLogInterpolatedStringHandler = new BepInExErrorLogInterpolatedStringHandler(44, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExErrorLogInterpolatedStringHandler.AppendLiteral("[ThirdPlaceManager] SyncTodayMatches error: ");
					bepInExErrorLogInterpolatedStringHandler.AppendFormatted(t2);
				}
				log2.LogError(bepInExErrorLogInterpolatedStringHandler);
			}
		}
	}

	public static DataMatch GetOurDeciderMatchToday()
	{
		try
		{
			Il2CppSystem.DateTime currentDate = GlobalValues.CurrentDate;
			foreach (string allDeciderMatchId in OnDate(currentDate))
			{
				DataMatch match = GetMatch(allDeciderMatchId);
				if (match != null && !match.IsMatchOver && MatchesEngine.IsOurMatch(match) && match.Date.Year == currentDate.Year && match.Date.Month == currentDate.Month && match.Date.Day == currentDate.Day)
				{
					return match;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte> settling=new();
    private static readonly object settlementGate = new();
    private static int prizeTablesInProgress;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Slot,string Id),byte> deferredSettlements=new();
    internal static void BeginPrizeTable()
    {
        lock(settlementGate) prizeTablesInProgress++;
    }
    internal static void EndPrizeTable()
    {
        lock(settlementGate) prizeTablesInProgress--;
    }
    internal static bool SettlementBusy
    {
        get { lock(settlementGate) return prizeTablesInProgress>0 || CalendarController.IsDayBeingComputed; }
    }
    internal static void DrainSettlements()
    {
        if(SettlementBusy || deferredSettlements.IsEmpty)return;
        foreach(var item in deferredSettlements.Keys)
        {
            if(SettlementBusy)return;
            if(!deferredSettlements.TryRemove(item,out _))continue;
            if(item.Slot!=SlotController.CurrentSlot)continue;
            var tournament=ChunkedStorage<DataTournaments,DataTournament>.Get(item.Id);
            if(tournament!=null)CheckAndUpdateFinalList(tournament);
        }
    }
    public static void CheckAndUpdateFinalList(DataTournament tournament)
    {
        string key=tournament?.Id;
        if(string.IsNullOrEmpty(key))return;
        lock(settlementGate)
        {
            // Native prize calculation enumerates FinalList. Reordering it from
            // a nested finish callback or UI tick invalidates that enumerator.
            if(prizeTablesInProgress>0 || CalendarController.IsDayBeingComputed)
            {
                deferredSettlements.TryAdd((SlotController.CurrentSlot,key),0);
                return;
            }
            if(!settling.TryAdd(key,0))return;
            try{SettleFinalList(tournament);}
            finally{settling.TryRemove(key,out _);}
        }
    }
    private static void SettleFinalList(DataTournament tournament)
	{
		if (tournament?.FinalList == null) return;
		var match = FindExistingDeciderMatch(tournament);
		if (match == null || !match.IsMatchOver) return;
		string winnerId = match.WinnerId;
		string loserId = GetMatchLoserId(match);
		if (string.IsNullOrEmpty(winnerId) || string.IsNullOrEmpty(loserId) || winnerId == loserId) return;
		TournamentFinalData winner = null, loser = null;
		int wi = -1, li = -1;
		for (int i=0; i<tournament.FinalList.Count; i++)
		{
			var entry=tournament.FinalList[i]; if(entry==null) continue;
			if(entry.TeamId==winnerId) { winner=entry; wi=i; }
			if(entry.TeamId==loserId) { loser=entry; li=i; }
		}
		if (winner==null || loser==null) return;
		int third = tournament.PrizeFundList?.Count >= 4 ? tournament.PrizeFundList[2] : System.Math.Max(winner.Money, loser.Money);
		int fourth = tournament.PrizeFundList?.Count >= 4 ? tournament.PrizeFundList[3] : System.Math.Min(winner.Money, loser.Money);
		var split = IamgriBetter.CompatibilityRules.SplitThirdFourth(third, fourth);
		int oldMoney=winner.Money;
		string payment="better-thirdplace-payment|"+tournament.Id+"|"+match.Id;
		var team=DataBase<DataTeams,DataTeam>.Get(winnerId);
		var keys=team?.SentContractExpiryKeys;
		// Correct only an unpaid difference after native settlement. Never mint a default prize.
		if (tournament.State==TournamentState.Finished && winnerId==GlobalValues.TeamId && oldMoney<split.third && team!=null && !(keys?.Contains(payment) ?? false))
		{
			try
			{
				TournamentEngine.PayUserTournamentPrize(new TournamentFinalData{TeamId=winnerId,Place=3,Money=split.third-oldMoney},IamgriBetter.History.ModLocale.Pick("3-е место","3rd place"));
				keys ??= (team.SentContractExpiryKeys=new Il2CppSystem.Collections.Generic.List<string>());
				keys.Add(payment);
			}
			catch(System.Exception e) { Log?.LogError("[Better/ThirdPlace] Settlement will retry: "+e.Message); return; }
		}
		winner.Place=3; winner.Money=split.third;
		loser.Place=4; loser.Money=split.fourth;
		if(tournament.PrizeFundList?.Count >=4) { tournament.PrizeFundList[2]=split.third; tournament.PrizeFundList[3]=split.fourth; }
		if(wi>li) { tournament.FinalList[li]=winner; tournament.FinalList[wi]=loser; }
	}
}

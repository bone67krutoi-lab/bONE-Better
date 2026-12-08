using System;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;

namespace IamgriThirdPlace;

public static class EnginePatch
{
    private static int simulatingAi;
    internal static bool SimulatingAi => System.Threading.Volatile.Read(ref simulatingAi) != 0;
    public static void EnterAiSimulation() => System.Threading.Interlocked.Increment(ref simulatingAi);
    public static void LeaveAiSimulation() => System.Threading.Interlocked.Decrement(ref simulatingAi);

    private static readonly System.Collections.Concurrent.ConcurrentQueue<(string slot,string id)> completed=new();
    public static bool RecordMatch_Prefix(DataMatch match) => match==null || !ThirdPlaceManager.IsDeciderMatch(match);
    public static void DrainCompleted()
    {
        if(ThirdPlaceManager.SettlementBusy)return;
        ThirdPlaceManager.DrainSettlements();
        if(completed.IsEmpty)return;
        var seen=new System.Collections.Generic.HashSet<string>();
        while(completed.TryDequeue(out var item))
            if(item.slot==SlotController.CurrentSlot && seen.Add(item.id)) HandleEndMatch(ThirdPlaceManager.GetMatch(item.id));
    }
	public static void TryGetTodayMatch_Postfix(ref bool __result, ref DataMatch match)
	{
		if (!__result)
		{
			DataMatch ourDeciderMatchToday = ThirdPlaceManager.GetOurDeciderMatchToday();
			if (ourDeciderMatchToday != null && !ourDeciderMatchToday.IsMatchOver)
			{
				match = ourDeciderMatchToday;
				__result = true;
			}
		}
	}

	public static void UpdateBtnText_Prefix()
	{
		ThirdPlaceManager.SyncTodayMatches(force: false);
	}

	public static void CheckForEvents_Prefix()
	{
		ThirdPlaceManager.SyncTodayMatches(force: false);
	}

	public static void BeforeNextDay_Prefix()
	{
		ThirdPlaceManager.SyncTodayMatches(force: true);
	}

	public static bool GetMatchName_Prefix(TypeMatch type, ref string __result)
	{
		DataMatch currentMatch = GlobalValues.CurrentMatch;
		if (currentMatch != null && ThirdPlaceManager.IsDeciderMatch(currentMatch))
		{
			__result = "3rd Place Decider";
			return false;
		}
		return true;
	}

	public static bool PopupGetStageLine_Prefix(DataMatch match, ref string __result)
	{
		if (match != null && ThirdPlaceManager.IsDeciderMatch(match))
		{
			__result = "3rd Place Decider";
			return false;
		}
		return true;
	}

	public static void TournamentFinish_Prefix(DataTournament __instance)
	{
		if (__instance == null || !TournamentFilter.IsEligible(__instance))
		{
			return;
		}
		try
		{
			if (__instance.PrizeFundList != null && __instance.PrizeFundList.Count >= 4)
			{
				int num = __instance.PrizeFundList[2] + __instance.PrizeFundList[3];
				if (num > 0)
				{
					int num2 = (int)((double)num * 0.6);
					int value = num - num2;
					__instance.PrizeFundList[2] = num2;
					__instance.PrizeFundList[3] = value;
				}
			}
		}
		catch
		{
		}
	}

	public static void TournamentFinish_Postfix(DataTournament __instance)
	{
		if (__instance == null || !TournamentFilter.IsEligible(__instance))
		{
			return;
		}
		try
		{
			ThirdPlaceManager.CheckAndUpdateFinalList(__instance);
		}
		catch
		{
		}
	}

	public static void EndMatch_Postfix(DataMatch match)
	{
		if(match!=null && NeedsDeciderCheck(match.Type) && match.IsMatchOver)
			completed.Enqueue((SlotController.CurrentSlot,match.Id));
	}

	internal static bool NeedsDeciderCheck(TypeMatch type) => type is TypeMatch.SEMI_FINAL or TypeMatch.UB_SEMI_FINAL or TypeMatch.FINAL or TypeMatch.UB_FINAL or TypeMatch.UB_GRAND_FINAL;

	public static void EndMatchSeries_Postfix(DataMatch match, SeriesResult series)
	{
		EndMatch_Postfix(match);
	}

	private static void HandleEndMatch(DataMatch match)
	{
		if (match == null)
		{
			return;
		}
		try
		{
			string tournamentId = match.TournamentId;
			if (string.IsNullOrEmpty(tournamentId))
			{
				return;
			}
			DataTournament dataTournament = null;
			try
			{
				dataTournament = ChunkedStorage<DataTournaments, DataTournament>.Get(tournamentId);
			}
			catch
			{
			}
			if (dataTournament != null && TournamentFilter.IsEligible(dataTournament))
			{
				ThirdPlaceManager.EnsureDeciderMatch(dataTournament);
				if (ThirdPlaceManager.IsDeciderMatch(match))
				{
					ThirdPlaceManager.CheckAndUpdateFinalList(dataTournament);
				}
			}
		}
		catch (Exception t)
		{
			ManualLogSource logger = ThirdPlacePlugin.Logger;
			if (logger != null)
			{
				bool isEnabled = false;
				BepInExErrorLogInterpolatedStringHandler bepInExErrorLogInterpolatedStringHandler = new BepInExErrorLogInterpolatedStringHandler(39, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExErrorLogInterpolatedStringHandler.AppendLiteral("[EnginePatch] Error in HandleEndMatch: ");
					bepInExErrorLogInterpolatedStringHandler.AppendFormatted(t);
				}
				logger.LogError(bepInExErrorLogInterpolatedStringHandler);
			}
		}
	}
}

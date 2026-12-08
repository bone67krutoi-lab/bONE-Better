namespace IamgriThirdPlace;

public static class StageLinePatch
{
	public static bool StageLine_Prefix(DataMatch m, ref string __result)
	{
		if (m != null && ThirdPlaceManager.IsDeciderMatch(m))
		{
			__result = "Playoffs · 3rd Place Decider · Bo" + (int)m.SeriesType;
			return false;
		}
		return true;
	}

	public static bool PreMatchStageName_Prefix(TypeMatch t, ref string __result)
	{
		DataMatch currentMatch = GlobalValues.CurrentMatch;
		if (currentMatch != null && ThirdPlaceManager.IsDeciderMatch(currentMatch))
		{
			__result = "3rd Place Decider";
			return false;
		}
		return true;
	}

	public static bool BroadcastHud_StageName_Prefix(ref string __result)
	{
		DataMatch currentMatch = GlobalValues.CurrentMatch;
		if (currentMatch != null && ThirdPlaceManager.IsDeciderMatch(currentMatch))
		{
			__result = "3rd Place Decider";
			return false;
		}
		return true;
	}

	public static void TopBarOpponent_Prefix()
	{
		ThirdPlaceManager.SyncTodayMatches();
	}
}

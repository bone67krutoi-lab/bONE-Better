using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using HarmonyLib;

namespace IamgriThirdPlace;

public static class StandingsPatch
{
	private static Type _svType;

	private static Type _entryType;

	private static MethodInfo _sharesMethod;

	private static MethodInfo _moneyMethod;

	private static FieldInfo _placeField;

	private static FieldInfo _teamIdField;

	private static FieldInfo _prizeField;

	public static Type PrizesType { get; private set; }

	private static void BindEntryType(Type entryType)
	{
		if (entryType == null || entryType == _entryType)
		{
			return;
		}
		_entryType = entryType;
		_svType = entryType.DeclaringType;
		_placeField = AccessTools.Field(entryType, "Place");
		_teamIdField = AccessTools.Field(entryType, "TeamId");
		_prizeField = AccessTools.Field(entryType, "Prize");
		if (_svType != null)
		{
			PrizesType = _svType.Assembly.GetType("Prizes") ?? PrizesType;
			_sharesMethod = AccessTools.Method(_svType, "Shares", new Type[4]
			{
				entryType,
				typeof(DataTournament),
				typeof(int),
				typeof(int)
			});
			_moneyMethod = AccessTools.Method(_svType, "Money", new Type[1] { typeof(int) });
		}
	}

	public static void Init(Assembly core)
	{
		if (core == null)
		{
			return;
		}
		try
		{
			PrizesType = core.GetType("Prizes");
			_svType = core.GetType("StandingsView");
			if (_svType != null)
			{
				Type nestedType = _svType.GetNestedType("Entry", BindingFlags.Public | BindingFlags.NonPublic);
				if (nestedType != null)
				{
					BindEntryType(nestedType);
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource logger = ThirdPlacePlugin.Logger;
			if (logger != null)
			{
				bool isEnabled = false;
				BepInExWarningLogInterpolatedStringHandler bepInExWarningLogInterpolatedStringHandler = new BepInExWarningLogInterpolatedStringHandler(30, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExWarningLogInterpolatedStringHandler.AppendLiteral("[StandingsPatch] Init failed: ");
					bepInExWarningLogInterpolatedStringHandler.AppendFormatted(ex.Message);
				}
				logger.LogWarning(bepInExWarningLogInterpolatedStringHandler);
			}
		}
	}

	public static void Final_Prefix(DataTournament t)
	{
		if (t != null && TournamentFilter.IsEligible(t))
		{
			ThirdPlaceManager.CheckAndUpdateFinalList(t);
		}
	}

	public static void Final_Postfix(DataTournament t, object __result)
	{
		try { ApplyStandingsSplit(__result as IList, t); }
		catch (Exception ex) { ThirdPlacePlugin.Logger?.LogWarning($"[StandingsPatch] Final_Postfix skipped: {ex.Message}"); }
	}

	public static void Entries_Postfix(object __result, DataTournament t)
	{
		try { ApplyStandingsSplit(__result as IList, t); }
		catch (Exception ex) { ThirdPlacePlugin.Logger?.LogWarning($"[StandingsPatch] Entries_Postfix skipped: {ex.Message}"); }
	}

	public static void Standings_Prefix(object entries, DataTournament champOf)
	{
		try { ApplyStandingsSplit(entries as IList, champOf); }
		catch (Exception ex) { ThirdPlacePlugin.Logger?.LogWarning($"[StandingsPatch] Standings_Prefix skipped: {ex.Message}"); }
	}

	public static void ApplyStandingsSplit(IList entries, DataTournament tournament)
	{
		if (entries == null || entries.Count == 0 || tournament == null || !TournamentFilter.IsEligible(tournament))
		{
			return;
		}
		for (int k = 0; k < entries.Count; k++)
		{
			if (entries[k] != null)
			{
				BindEntryType(entries[k].GetType());
				break;
			}
		}
		ThirdPlaceManager.CheckAndUpdateFinalList(tournament);
		DataMatch dataMatch = ThirdPlaceManager.FindExistingDeciderMatch(tournament);
		if (dataMatch == null || !dataMatch.IsMatchOver)
		{
			return;
		}
		string winnerId = dataMatch.WinnerId;
		string text = dataMatch.LosserId ?? ThirdPlaceManager.GetMatchLoserId(dataMatch);
		if (string.IsNullOrEmpty(winnerId) || string.IsNullOrEmpty(text))
		{
			return;
		}
		int third = 0, fourth = 0;
		if (tournament.PrizeFundList?.Count >= 4) { third=tournament.PrizeFundList[2]; fourth=tournament.PrizeFundList[3]; }
		else if(tournament.FinalList!=null) foreach(var final in tournament.FinalList) { if(final.TeamId==winnerId) third=final.Money; if(final.TeamId==text) fourth=final.Money; }
		var split=IamgriBetter.CompatibilityRules.SplitThirdFourth(third,fourth);
		int num2=split.third, num3=split.fourth;
		object obj = null;
		object obj2 = null;
		int num4 = -1;
		int num5 = -1;
		for (int i = 0; i < entries.Count; i++)
		{
			object obj3 = entries[i];
			if (obj3 == null)
			{
				continue;
			}
			if (obj3.GetType() != _entryType)
			{
				BindEntryType(obj3.GetType());
			}
			string text2 = _teamIdField?.GetValue(obj3) as string;
			if (!string.IsNullOrEmpty(text2))
			{
				if (text2 == winnerId)
				{
					obj = obj3;
					num4 = i;
				}
				else if (text2 == text)
				{
					obj2 = obj3;
					num5 = i;
				}
			}
		}
		if (obj != null)
		{
			_placeField?.SetValue(obj, "3");
			string value = string.Format(CultureInfo.InvariantCulture, "${0:N0}", num2).Replace(",", " ");
			_prizeField?.SetValue(obj, value);
			_sharesMethod?.Invoke(null, new object[4] { obj, tournament, 3, num2 });
		}
		if (obj2 != null)
		{
			_placeField?.SetValue(obj2, "4");
			string value2 = string.Format(CultureInfo.InvariantCulture, "${0:N0}", num3).Replace(",", " ");
			_prizeField?.SetValue(obj2, value2);
			_sharesMethod?.Invoke(null, new object[4] { obj2, tournament, 4, num3 });
		}
		if (num4 >= 0 && num5 >= 0 && num4 > num5)
		{
			entries[num5] = obj;
			entries[num4] = obj2;
		}
	}

	public static void AmountsOf_Postfix(DataTournament t, int[] __result)
	{
		if (t == null || !TournamentFilter.IsEligible(t) || __result == null || __result.Length < 4)
		{
			return;
		}
		try
		{
			if (__result[2] == __result[3])
			{
				int num = __result[2] + __result[3];
				__result[2] = (int)((double)num * 0.6);
				__result[3] = num - __result[2];
			}
		}
		catch (Exception ex)
		{
			ManualLogSource logger = ThirdPlacePlugin.Logger;
			if (logger != null)
			{
				bool isEnabled = false;
				BepInExWarningLogInterpolatedStringHandler bepInExWarningLogInterpolatedStringHandler = new BepInExWarningLogInterpolatedStringHandler(34, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExWarningLogInterpolatedStringHandler.AppendLiteral("[Prizes.AmountsOf] Postfix error: ");
					bepInExWarningLogInterpolatedStringHandler.AppendFormatted(ex.Message);
				}
				logger.LogWarning(bepInExWarningLogInterpolatedStringHandler);
			}
		}
	}

	public static void Prizes_Pre_Postfix(DataTournament __0)
	{
		if (__0 == null || !TournamentFilter.IsEligible(__0))
		{
			return;
		}
		try
		{
			ThirdPlaceManager.CheckAndUpdateFinalList(__0);
			if (PrizesType != null)
			{
				FieldInfo fieldInfo = AccessTools.Field(PrizesType, "_amounts");
				if (fieldInfo?.GetValue(null) is int[] array && array.Length >= 4 && array[2] == array[3])
				{
					int num = array[2] + array[3];
					array[2] = (int)((double)num * 0.6);
					array[3] = num - array[2];
					fieldInfo.SetValue(null, array);
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource logger = ThirdPlacePlugin.Logger;
			if (logger != null)
			{
				bool isEnabled = false;
				BepInExWarningLogInterpolatedStringHandler bepInExWarningLogInterpolatedStringHandler = new BepInExWarningLogInterpolatedStringHandler(28, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExWarningLogInterpolatedStringHandler.AppendLiteral("[Prizes.Pre] Postfix error: ");
					bepInExWarningLogInterpolatedStringHandler.AppendFormatted(ex.Message);
				}
				logger.LogWarning(bepInExWarningLogInterpolatedStringHandler);
			}
		}
	}
}

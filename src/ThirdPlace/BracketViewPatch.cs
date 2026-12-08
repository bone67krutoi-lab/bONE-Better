using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using HarmonyLib;
using Il2CppSystem;
using TMPro;
using UnityEngine;

namespace IamgriThirdPlace;

public static class BracketViewPatch
{
	[System.ThreadStatic] private static float requiredHeight;
	public static DataTournament ActiveTournament { get; private set; }

	public static DataTournament CurrentTournament { get; private set; }

	public static Dictionary<string, string> CurrentRecords { get; private set; }

	public static void Render_Prefix(object __instance, DataTournament t, Dictionary<string, string> records)
	{
		requiredHeight = 0f;
		ActiveTournament = t;
		try
		{
			if (Traverse.Create(__instance).Field("_name").GetValue<string>() == "Bracket" && t != null && TournamentFilter.IsEligible(t))
			{
				CurrentTournament = t;
				CurrentRecords = records;
				return;
			}
		}
		catch
		{
		}
		CurrentTournament = null;
		CurrentRecords = null;
	}

	public static void Render_Postfix(ref float __result) => __result = System.Math.Max(__result, requiredHeight);

	public static void End_Prefix(object __instance, float x, float y, float w, ref float h)
	{
		bool isEnabled = false;
		try
		{
			Traverse traverse = Traverse.Create(__instance);
			if (traverse.Field("_name").GetValue<string>() != "Bracket")
			{
				return;
			}
			DataTournament dataTournament = CurrentTournament ?? ActiveTournament;
			if (dataTournament == null || !TournamentFilter.IsEligible(dataTournament))
			{
				return;
			}
			bool isEnabled2 = false;
			if (dataTournament.Stages != null)
			{
				for (int i = 0; i < dataTournament.Stages.Count; i++)
				{
					if (dataTournament.Stages[i]?.TryCast<PlayOffStage>() != null)
					{
						isEnabled2 = true;
						break;
					}
				}
			}
			if (!isEnabled2)
			{
				return;
			}
			int value = traverse.Field("_box").GetValue<int>();
			if (!(traverse.Field("_boxes").GetValue() is IList list) || value < 3)
			{
				return;
			}
			object obj = list[value - 1];
			if (obj == null)
			{
				return;
			}
			string value2 = Traverse.Create(obj).Field("MatchId").GetValue<string>();
			DataMatch dataMatch = Traverse.Create(obj).Field("WatchM").GetValue<DataMatch>();
			if (dataMatch == null && !string.IsNullOrEmpty(value2))
			{
				dataMatch = ThirdPlaceManager.GetMatch(value2);
			}
			if (dataMatch != null && dataMatch.Type != TypeMatch.FINAL && dataMatch.Type != TypeMatch.UB_GRAND_FINAL && dataMatch.Type != TypeMatch.UB_FINAL)
			{
				return;
			}
			GameObject value3 = Traverse.Create(obj).Field("Go").GetValue<GameObject>();
			if (value3 == null)
			{
				return;
			}
			RectTransform component = value3.GetComponent<RectTransform>();
			if (component == null)
			{
				return;
			}
			float x2 = component.anchoredPosition.x;
			float num = 0f - component.anchoredPosition.y;
			float value4 = traverse.Field("_bw").GetValue<float>();
			float value5 = traverse.Property("BoxH").GetValue<float>();
			float value6 = traverse.Property("HG").GetValue<float>();
			float num2 = num - value5 - 40f;
			float num3 = num + value5 + 80f;
			if (value >= 3)
			{
				object obj2 = list[value - 3];
				object obj3 = list[value - 2];
				if (obj2 != null && obj3 != null)
				{
					GameObject value7 = Traverse.Create(obj2).Field("Go").GetValue<GameObject>();
					GameObject value8 = Traverse.Create(obj3).Field("Go").GetValue<GameObject>();
					if (value7 != null && value8 != null)
					{
						RectTransform component2 = value7.GetComponent<RectTransform>();
						RectTransform component3 = value8.GetComponent<RectTransform>();
						if (component2 != null && component3 != null)
						{
							num2 = 0f - component2.anchoredPosition.y;
							num3 = 0f - component3.anchoredPosition.y;
						}
					}
				}
			}
			float num4 = System.Math.Max(num3, num + value5 + 50f);
			DataMatch dataMatch2 = ThirdPlaceManager.EnsureDeciderMatch(dataTournament);
			string text = "";
			string text2 = "";
			string matchId = "";
			Il2CppSystem.DateTime dateTime = default(Il2CppSystem.DateTime);
			string loser1Id;
			string loser2Id;
			Il2CppSystem.DateTime finalDate;
			if (dataMatch2 != null)
			{
				text = dataMatch2.Team1Id ?? "";
				text2 = dataMatch2.Team2Id ?? "";
				matchId = dataMatch2.Id ?? "";
				dateTime = dataMatch2.Date;
			}
			else if (ThirdPlaceManager.GetSemifinalStatus(dataTournament, out loser1Id, out loser2Id, out finalDate))
			{
				text = loser1Id ?? "";
				text2 = loser2Id ?? "";
				dateTime = finalDate;
			}
			else
			{
				dateTime = ThirdPlaceManager.GetTournamentFinalDate(dataTournament);
			}
			string text3 = IamgriBetter.History.ModLocale.Pick("МАТЧ ЗА 3-Е МЕСТО", "3RD PLACE MATCH");
			string text4 = "";
			try
			{
				if (!dateTime.Equals(default(Il2CppSystem.DateTime)))
				{
					text4 = dateTime.ToString("d MMM").ToUpperInvariant();
				}
			}
			catch
			{
			}
			string text5 = (string.IsNullOrEmpty(text4) ? text3 : (text3 + "\nBO3 • " + text4));
			Traverse traverse2 = traverse.Method("Label", new System.Type[1] { typeof(TextAlignmentOptions) });
			Traverse traverse3 = traverse.Method("RoundLabel", new System.Type[5]
			{
				typeof(TMP_Text),
				typeof(string),
				typeof(float),
				typeof(float),
				typeof(float)
			});
			TMP_Text value9 = traverse2.GetValue<TMP_Text>(new object[1] { TextAlignmentOptions.Center });
			if (value9 != null)
			{
				traverse3.GetValue(value9, text5, x2, num4 - 38f, value4);
			}
			try
			{
				if (traverse.Field("_drawn").GetValue() is HashSet<string> hashSet)
				{
					if (!string.IsNullOrEmpty(text))
					{
						hashSet.Remove(text);
					}
					if (!string.IsNullOrEmpty(text2))
					{
						hashSet.Remove(text2);
					}
				}
			}
			catch
			{
			}
			object value10 = traverse.Method("NextBox").GetValue();
			if (value10 != null)
			{
				BucketPair bucketPair = new BucketPair();
				bucketPair.Team1Id = text;
				bucketPair.Team2Id = text2;
				bucketPair.MatchId = matchId;
				bool flag = dataMatch2?.IsMatchOver ?? false;
				traverse.Method("FillBox", new System.Type[8]
				{
					value10.GetType(),
					typeof(BucketPair),
					typeof(Dictionary<string, string>),
					typeof(bool),
					typeof(bool),
					typeof(float),
					typeof(float),
					typeof(float)
				}).GetValue(value10, bucketPair, CurrentRecords, false, flag, x2, num4, value4);
			}
			Traverse traverse4 = traverse.Method("Wire", new System.Type[4]
			{
				typeof(float),
				typeof(float),
				typeof(float),
				typeof(float)
			});
			float num5 = x2 - value6 / 2f;
			traverse4.GetValue(num5, num2 + value5 / 2f, x2 - num5, 1f);
			traverse4.GetValue(num5, num4 + value5 / 2f, x2 - num5, 1f);
			traverse4.GetValue(num5, num3 + value5 / 2f, 1f, num4 - num3 + 1f);
			float num6 = num4 + value5 + 30f;
			requiredHeight = num6;
			if (num6 > h)
			{
				h = num6;
			}
			ManualLogSource logger = ThirdPlacePlugin.Logger;
			if (logger != null)
			{
				BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(74, 4, out isEnabled2);
				if (isEnabled)
				{
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[BracketViewPatch] Rendered 3rd place decider for ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(dataTournament.Name);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" (Team1=");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(text);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(", Team2=");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(text2);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(", Date=");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(text4);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(")");
				}
				logger.LogInfo(bepInExInfoLogInterpolatedStringHandler);
			}
		}
		catch (System.Exception t)
		{
			ManualLogSource logger2 = ThirdPlacePlugin.Logger;
			if (logger2 != null)
			{
				BepInExErrorLogInterpolatedStringHandler bepInExErrorLogInterpolatedStringHandler = new BepInExErrorLogInterpolatedStringHandler(40, 1, out isEnabled);
				if (isEnabled)
				{
					bepInExErrorLogInterpolatedStringHandler.AppendLiteral("[BracketViewPatch] Error in End_Prefix: ");
					bepInExErrorLogInterpolatedStringHandler.AppendFormatted(t);
				}
				logger2.LogError(bepInExErrorLogInterpolatedStringHandler);
			}
		}
	}
}



using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace IamgriUpdateFeatures;

internal static class StickerProfile
{
	[ThreadStatic]
	private static Dictionary<string, (long ticks, int count)>? calls;

	[ThreadStatic]
	private static long started;

	private static readonly Dictionary<MethodBase, string> names = new Dictionary<MethodBase, string>();

	internal static void Attach(Harmony harmony)
	{
		Watch(harmony, typeof(OrganizationStickersSection), "Create", "Create");
		Watch(harmony, typeof(OrganizationStickersSection), "OnEnable", "OnEnable");
		Watch(harmony, typeof(OrganizationStickersSection), "Build", "Build");
		Watch(harmony, typeof(OrganizationStickersSection), "SummaryStrip", "SummaryStrip");
		Watch(harmony, typeof(OrganizationStickersSection), "Card", "Card");
		Watch(harmony, typeof(OrganizationStickersSection), "Cell", "Cell");
		Watch(harmony, typeof(OrganizationStickersSection), "Block", "Block");
		Watch(harmony, typeof(OrganizationStickersSection), "Panel", "Panel");
		Watch(harmony, typeof(OrganizationStickersSection), "Text", "Text");
		Watch(harmony, typeof(OrganizationStickersSection), "Facts", "Facts");
		Watch(harmony, typeof(OrganizationStickersSection), "BuildTooltip", "BuildTooltip");
		Watch(harmony, typeof(OrganizationStickersSection), "PathFrom", "PathFrom");
		Watch(harmony, typeof(OrganizationStickersSection), "TeamCaptionMoney", "TeamCaptionMoney");
		Watch(harmony, typeof(OrganizationStickersSection), "CountryName", "CountryName");
		Watch(harmony, typeof(OrganizationStickersSection), "Loc", "Loc");
		Watch(harmony, typeof(OrganizationStickersSection), "Sold", "Sold");
		Watch(harmony, typeof(OrganizationStickersSection), "StickerLine", "StickerLine");
		Watch(harmony, typeof(OrganizationStickersSection), "LineHeight", "LineHeight");
		Watch(harmony, typeof(OrganizationStickersSection), "Chip", "Chip");
		Watch(harmony, typeof(OrganizationStickersSection), "Pill", "Pill");
		Watch(harmony, typeof(OrganizationStickersSection), "Badge", "Badge");
		Watch(harmony, typeof(OrganizationStickersSection), "Divider", "Divider");
		Watch(harmony, typeof(StickerBakeQueue), "Enqueue", "Queue.Enqueue");
		Watch(harmony, typeof(StickerView), "Create", "View.Create");
		Watch(harmony, typeof(StickerView), "ShowTeam", "View.ShowTeam");
		Watch(harmony, typeof(StickerView), "ShowAutograph", "View.ShowAutograph");
		Watch(harmony, typeof(StickerView), "Request", "View.Request");
		Watch(harmony, typeof(ImageLoader), "InitTournamentByLogoKey", "Logo.InitTournament");
		Watch(harmony, typeof(ImageLoader), "LoadTournamentLogo", "Logo.LoadTournament");
		Watch(harmony, typeof(ImageLoader), "TryLoadTexture", "Logo.TryLoadTexture");
		Watch(harmony, typeof(ImageLoader), "ApplySprite", "Logo.ApplySprite");
		Watch(harmony, typeof(DataTournaments), "GetHistoryRow", "Tournaments.GetHistoryRow");
		Watch(harmony, typeof(DataTournaments), "GetHistoryRowInternal", "Tournaments.GetHistoryRowInternal");
		Watch(harmony, typeof(TournamentHeaderLine), "ShowCrest", "TournamentHeader.ShowCrest");
		Watch(harmony, typeof(StickerArt), "Retain", "Retain");
		Watch(harmony, typeof(StickerArt), "Team", "Art.Team");
		Watch(harmony, typeof(StickerArt), "Autograph", "Art.Autograph");
		Watch(harmony, typeof(StickerArt), "ReadLogo", "Art.ReadLogo");
		Watch(harmony, typeof(StickerArt), "ResolveLogoSprite", "Art.ResolveLogoSprite");
		Watch(harmony, typeof(StickerArt), "Compose", "Art.Compose");
		Watch(harmony, typeof(StickerArt), "ToSprite", "Art.ToSprite");
		Watch(harmony, typeof(StickerArt), "AlphaSprite", "Art.AlphaSprite");
		Watch(harmony, typeof(StickerArt), "ReadAtlas", "Art.ReadAtlas");
		Watch(harmony, typeof(StickerArt), "DrawText", "Art.DrawText");
		Watch(harmony, typeof(StickerView), "Apply", "View.Apply");
	}

	private static void Watch(Harmony harmony, Type type, string method, string label)
	{
		try
		{
			MethodInfo methodInfo = AccessTools.Method(type, method);
			if (methodInfo == null)
			{
				throw new MissingMethodException(type.Name, method);
			}
			names[methodInfo] = label;
			harmony.Patch(methodInfo, new HarmonyMethod(typeof(StickerProfile), "Before"), new HarmonyMethod(typeof(StickerProfile), "After"));
		}
		catch (Exception ex)
		{
			Plugin.Instance.Log.LogWarning("[StickerPerf] Could not time " + type.Name + "." + method + ": " + ex.Message);
		}
	}

	private static void Before(out long __state)
	{
		__state = ((calls == null) ? 0 : Stopwatch.GetTimestamp());
	}

	private static void After(MethodBase __originalMethod, long __state)
	{
		if (__state != 0L && calls != null)
		{
			string value;
			string key = (names.TryGetValue(__originalMethod, out value) ? value : __originalMethod.Name);
			calls.TryGetValue(key, out (long, int) value2);
			calls[key] = (value2.Item1 + Stopwatch.GetTimestamp() - __state, value2.Item2 + 1);
		}
	}

	internal static void Start()
	{
		calls = new Dictionary<string, (long, int)>();
		started = Stopwatch.GetTimestamp();
	}

	internal static void Report(string team)
	{
		Dictionary<string, (long, int)> dictionary = calls;
		if (dictionary == null)
		{
			return;
		}
		double num = (double)(Stopwatch.GetTimestamp() - started) * 1000.0 / (double)Stopwatch.Frequency;
		foreach (KeyValuePair<string, (long, int)> item in dictionary.OrderByDescending<KeyValuePair<string, (long, int)>, long>((KeyValuePair<string, (long ticks, int count)> pair) => pair.Value.ticks))
		{
			Plugin.Instance.Log.LogInfo("[StickerPerf] " + team + " " + item.Key + " count=" + item.Value.Item2 + " ms=" + ((double)item.Value.Item1 * 1000.0 / (double)Stopwatch.Frequency).ToString("F1"));
		}
		Plugin.Instance.Log.LogInfo("[StickerPerf] " + team + " TOTAL ms=" + num.ToString("F1"));
		calls = null;
	}
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using UnityEngine;

namespace IamgriGrandSlam;

internal static class TrophyIntegration
{
	internal const string Title = "ESL Grand Slam";

	internal const string Prefix = "egs:";

	private static EmSkinUi? ui;

	private static Projection? applied;

	private static bool refresh;

	internal static string Id(Award a)
	{
		Award a2 = a;
		return Plugin.State?.Achievements.FirstOrDefault((GrandSlamAchievement x) => x.SourceKey == a2.Key)?.Id ?? LegacyId(a2);
	}

	internal static string LegacyId(Award a)
	{
		return "egs:" + System.Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Plugin.CareerKey + "/" + a.Season + "/" + a.Team + "/" + a.Key)));
	}

	internal static void Initialize()
	{
		Assembly assembly = EmSkinUi.ActiveCore();
		if (!(assembly == null) && !(ui?.Core == assembly))
		{
			if (ui != null)
			{
				Plugin.Reset();
			}
			new Harmony("local.iamgri.grandslam.trophies").UnpatchSelf();
			ui = new EmSkinUi(assembly);
			Harmony harmony = new Harmony("local.iamgri.grandslam.trophies");
			harmony.Patch(AccessTools.Method(ui.Type("PlayerStats"), "Load"), null, new HarmonyMethod(typeof(TrophyIntegration), "Filled"));
			harmony.Patch(AccessTools.Method(ui.Type("TrophiesTab"), "FillRow"), null, new HarmonyMethod(typeof(TrophyIntegration), "FilledRow"));
			harmony.Patch(AccessTools.Method(ui.Type("Nav"), "Tournament", new System.Type[1] { typeof(string) }), new HarmonyMethod(typeof(TrophyIntegration), "Navigate"));
			harmony.Patch(AccessTools.Method(ui.Type("Nav"), "Tournament", new System.Type[1] { typeof(DataTournament) }), new HarmonyMethod(typeof(TrophyIntegration), "NavigateMetadata"));
			Plugin.Instance.Log.LogInfo("[GrandSlam] Native trophies connected: EntityStats.CareerHonours / ClubPage / PlayerMain / TrophiesTab.");
		}
	}

	internal static void Reset()
	{
		applied = null;
		refresh = true;
	}

	internal static void Invalidate()
	{
		refresh = true;
	}

	internal static bool Has(EntityStats stats, string id)
	{
		if (stats._careerHonours == null)
		{
			return false;
		}
		Il2CppSystem.Collections.Generic.List<CareerHonour>.Enumerator enumerator = stats._careerHonours.GetEnumerator();
		while (enumerator.MoveNext())
		{
			if (enumerator.Current.TournamentId == id)
			{
				return true;
			}
		}
		return false;
	}

	internal static bool Record(EntityStats stats, DataTournament metadata)
	{
		if (stats == null || Has(stats, metadata.Id))
		{
			return false;
		}
		stats.RecordCareerHonour(metadata, 1, isMvp: false);
		if (!Has(stats, metadata.Id))
		{
			throw new System.InvalidOperationException("Native trophy recorder did not retain " + metadata.Id);
		}
		return true;
	}

	internal static void Reconcile()
	{
		lock (Plugin.Gate)
		{
			if (Plugin.State == null || applied == Plugin.View)
			{
				return;
			}
			foreach (GrandSlamAchievement achievement in Plugin.State.Achievements)
			{
				string[] array = achievement.Recipients.Select((PrizeRecipient r) => r.PlayerId).ToArray();
				if (array.Length < 3)
				{
					throw new InvalidDataException("Confirmed award has no valid common core: " + achievement.Id);
				}
				string id = achievement.Id;
				DataTournament metadata = new DataTournament
				{
					Id = id,
					Name = "ESL Grand Slam",
					LogoKey = "ESL Grand Slam",
					Tier = TournamentType.T1,
					DateEnd = new Il2CppSystem.DateTime(achievement.Date)
				};
				bool flag = Record(DataBase<TeamStatsDatabase, EntityStats>.Get(achievement.WinnerTeamId), metadata);
				int num = 0;
				string[] array2 = array;
				for (int i = 0; i < array2.Length; i++)
				{
					if (Record(DataBase<PlayerStatsDatabase, EntityStats>.Get(array2[i]), metadata))
					{
						num++;
					}
				}
				if (!flag && num <= 0)
				{
					continue;
				}
				ManualLogSource log = Plugin.Instance.Log;
				log.LogInfo("[GrandSlam] GRAND SLAM CONFIRMED");
				BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(28, 2, out var isEnabled);
				if (isEnabled)
				{
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] Team: ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(achievement.WinnerName);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" [teamId=");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(achievement.WinnerTeamId);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("]");
				}
				log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
				bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(32, 2, out isEnabled);
				if (isEnabled)
				{
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] Race: ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(achievement.Race);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; achievement=");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(id);
				}
				log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
				log.LogInfo("[GrandSlam] Completion tournament: " + achievement.CompletionTournamentId);
				log.LogInfo("[GrandSlam] Eligible players:");
				array2 = array;
				foreach (string text in array2)
				{
					bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(26, 2, out isEnabled);
					if (isEnabled)
					{
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] - ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(DataBase<DataPlayers, DataPlayer>.Get(text)?.Nick);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" [playerId=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(text);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("]");
					}
					log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
				}
				log.LogInfo("[GrandSlam] Team trophy " + (flag ? "awarded" : "already present"));
				log.LogInfo("[GrandSlam] Player trophies awarded: " + num);
				log.LogInfo("[GrandSlam] Achievement recorded in native save data; disk persistence occurs with career save.");
				refresh = true;
			}
			applied = Plugin.View;
		}
	}

	internal static void Tick()
	{
		Initialize();
		if (ui == null || MainWindows.Instance == null || MainWindows.Instance._windows == null)
		{
			return;
		}
		lock (Plugin.Gate)
		{
			if (Plugin.State != null)
			{
				AwardPipeline.Flush();
			}
		}
		if (refresh)
		{
			refresh = false;
			ui.Type("ClubPage").GetField("_filledDay", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, System.DateTime.MinValue);
			ui.Type("PlayerMain").GetField("_cupFor", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);
			object obj = ui.Static("PlayerMain", "Active");
			if (obj is bool && (bool)obj)
			{
				ui.Type("PlayerMain").GetField("_heavyDue", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, 2);
			}
		}
	}

	private static bool Navigate(string __0)
	{
		if (__0 == null || !__0.StartsWith("egs:", System.StringComparison.Ordinal))
		{
			return true;
		}
		GrandSlamPanel.Open();
		return false;
	}

	private static bool NavigateMetadata(DataTournament __0)
	{
		if (__0 != null)
		{
			return Navigate(__0.Id);
		}
		return true;
	}

	private static void Filled(DataPlayer __0)
	{
		try
		{
			lock (Plugin.Gate)
			{
				Plugin.Ensure();
			}
			IList list = (IList)ui.Static("TrophiesTab", "_trophies");
			EntityStats entityStats = DataBase<PlayerStatsDatabase, EntityStats>.Get(__0.Id);
			if (entityStats == null)
			{
				return;
			}
			Il2CppArrayBase<CareerHonour> il2CppArrayBase = entityStats._careerHonours?.ToArray();
			foreach (CareerHonour item in (il2CppArrayBase != null) ? ((System.Collections.Generic.IEnumerable<CareerHonour>)(CareerHonour[]?)il2CppArrayBase) : ((System.Collections.Generic.IEnumerable<CareerHonour>)System.Array.Empty<CareerHonour>()))
			{
				if (!item.TournamentId.StartsWith("egs:", System.StringComparison.Ordinal))
				{
					continue;
				}
				string id = item.TournamentId;
				if (!list.Cast<object>().Any((object x) => (string)EmSkinUi.Field(x, "TourId") == id))
				{
					GrandSlamAchievement? obj = Plugin.State?.Achievements.FirstOrDefault((GrandSlamAchievement a) => a.Id == id);
					string value = obj?.WinnerTeamId ?? "";
					string value2 = obj?.WinnerName ?? "";
					long ticks = obj?.Date ?? new System.DateTime(item.Year, 1, 1).Ticks;
					object obj2 = System.Activator.CreateInstance(ui.Type("TourData+Entry"), nonPublic: true);
					EmSkinUi.Set(obj2, "Id", id);
					EmSkinUi.Set(obj2, "Done", true);
					EmSkinUi.Set(obj2, "Tier", 0);
					EmSkinUi.Set(obj2, "End", new System.DateTime(ticks));
					EmSkinUi.Set(obj2, "HasEnd", true);
					EmSkinUi.Set(obj2, "_tRead", true);
					EmSkinUi.Set(obj2, "_sRead", true);
					EmSkinUi.Set(obj2, "_t", new DataTournament
					{
						Id = id,
						Name = "ESL Grand Slam",
						Tier = TournamentType.T1,
						DateEnd = new Il2CppSystem.DateTime(ticks)
					});
					object obj3 = System.Activator.CreateInstance(ui.Type("TrophiesTab+Item"), nonPublic: true);
					EmSkinUi.Set(obj3, "Entry", obj2);
					EmSkinUi.Set(obj3, "TourId", id);
					EmSkinUi.Set(obj3, "Name", "ESL Grand Slam");
					EmSkinUi.Set(obj3, "Year", item.Year);
					EmSkinUi.Set(obj3, "Tier", 0);
					EmSkinUi.Set(obj3, "Place", 1);
					EmSkinUi.Set(obj3, "TeamId", value);
					EmSkinUi.Set(obj3, "Team", value2);
					list.Add(obj3);
				}
			}
			ui.Call("TrophiesTab", "Show");
		}
		catch (System.Exception e)
		{
			Plugin.Fail("Native player trophies", e);
		}
	}

	private static void FilledRow(object __0, object __1)
	{
		string obj = (string)EmSkinUi.Field(__1, "TourId");
		if (obj != null && obj.StartsWith("egs:", System.StringComparison.Ordinal))
		{
			EmSkinUi.Field<GameObject>(__0, "StatsBtn")?.SetActive(value: false);
		}
	}
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IamgriGrandSlam;
public sealed class Plugin : IamgriBetter.Module
{
	internal static Plugin Instance = null;

	internal static readonly object Gate = new object();

	internal static State? State;

	internal static Projection View = new Projection();

	internal static string Status = "Load a career to begin.";

	internal static string Notice = "";

	internal static DateTime NoticeUntil;

	private static string session = "";

	private static string stateDirectory = "";

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static readonly System.Collections.Generic.Dictionary<string, (string category, string logo)> Slots = new System.Collections.Generic.Dictionary<string, (string, string)>();

	private static MethodInfo? eventOf;

	private static Rules defaults = new Rules();

	private static bool panelCreated;

	private static GrandSlamPanel? screen;


	internal static ConfigEntry<bool> Panel = null;

	internal static ConfigEntry<bool> Notifications = null;

	internal static ConfigEntry<bool> Verbose = null;

	internal static string CareerKey => session;

	internal static string CareerFile => MessagePackStorage.GetMsgPackPath(SlotController.GetCurrentSlotPath());

	private static Assembly readyCore;
	private static Func<bool> skinOn, loading;

	internal static bool CareerReady
	{
		get
		{
			Assembly assembly = EmSkinUi.ActiveCore();
			if (assembly == null)
			{
				return false;
			}
			if(readyCore!=assembly){
				skinOn=AccessTools.PropertyGetter(assembly.GetType("Entry"),"SkinOn")?.CreateDelegate<Func<bool>>();
				loading=AccessTools.PropertyGetter(assembly.GetType("LoadingCover"),"Up")?.CreateDelegate<Func<bool>>();
				readyCore=assembly;
			}
			return skinOn?.Invoke()==true && loading?.Invoke()==false;
		}
	}

	private static System.Collections.Generic.IEnumerable<string> SlotLines()
	{
		string path=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"config","eligible_slots.csv");
		if(File.Exists(path)) return File.ReadAllLines(path);
		using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("IamgriBetter.eligible_slots.csv") ?? throw new InvalidDataException("Default calendar missing");
		using var reader=new StreamReader(stream);
		Instance.Log.LogWarning("[Better/GrandSlam] eligible_slots.csv missing; using embedded defaults.");
		return reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
	}
	public override void Load()
	{
		Instance = this;
		Panel = base.Config.Bind("Interface", "Enabled", defaultValue: true, "Enable the native EMSkin Grand Slam career page.");
		Notifications = base.Config.Bind("Interface", "Notifications", defaultValue: true, "Show in-game notices.");
		Verbose = base.Config.Bind("Diagnostics", "Verbose", defaultValue: false, "Log every accepted tournament.");
		defaults.GrandPrize = Math.Max(0L, base.Config.Bind("Rules", "GrandPrize", 1000000L, "Player award ledger; no club budget transfer.").Value);
		defaults.KillerPrize = Math.Max(0L, base.Config.Bind("Rules", "GiantKillerPrize", 100000L, "Giant killer player award ledger.").Value);
		defaults.Window = Math.Clamp(base.Config.Bind("Rules", "Window", 10, "Eligible events, not appearances. New careers only.").Value, 4, 100);
		foreach (string item in SlotLines().Skip(1))
		{
			string[] array = item.Split(';');
			if (array.Length == 3 && (array[1] == "Masters" || array[1] == "Championship"))
			{
				Slots[array[0].Trim()] = (array[1].Trim(), array[2].Trim());
			}
		}
		stateDirectory = Path.Combine(Paths.ConfigPath, "IamgriGrandSlam", "states");
		Directory.CreateDirectory(stateDirectory);
		Harmony h = new Harmony("local.iamgri.grandslam");
		Patch(h, typeof(DataTournament), "Finish", "Finished", prefix: false);
		Patch(h, typeof(SaveWriter), "Enqueue", "SaveSnapshot", prefix: true);
		ManualLogSource log = base.Log;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(104, 2, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("Grand Slam loaded; native trophies and CareerEarnings; load/reset methods untouched; Harmony ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(typeof(Harmony).Assembly.GetName().Version);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; interop ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(typeof(Il2CppClassPointerStore<>).Assembly.GetName().Version);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(".");
		}
		log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
	}

	private static float nextMaintenance;
    internal static void OnHostFrame()
	{
		if (!CareerReady)
		{
			if (State != null)
			{
				Reset();
			}
			return;
		}
		try
		{
			AwardPipeline.SaveIfReady();
			if(CalendarController.IsDayBeingComputed || CalendarController.Instance?.IsDayInProgress==true)return;
			if(Time.unscaledTime<nextMaintenance)return;
            nextMaintenance=Time.unscaledTime+0.5f;
            GrandSlamMail.Initialize();
            ResultRecovery.Tick();
			TrophyIntegration.Tick();
			GrandSlamMail.RefreshStoredMail();
		}
		catch (Exception e)
		{
			Fail("Achievement integration", e);
		}
		if (panelCreated)
		{
			screen?.Update();
			return;
		}
		panelCreated = true;
		try
		{
			screen = new GrandSlamPanel();
			screen.Update();
			Instance.Log.LogInfo("Grand Slam native page integration initialized on the Unity main thread.");
		}
		catch (Exception e2)
		{
			Fail("Panel creation", e2);
		}
	}

	internal static bool Eligible(string slot, string logo)
	{
		if (Slots.TryGetValue(slot, out (string, string) value))
		{
			return value.Item2 == logo;
		}
		return false;
	}

	internal static string Category(string slot, string logo)
	{
		if (!Eligible(slot, logo))
		{
			return "";
		}
		return Slots[slot].category;
	}

	private static void Patch(Harmony h, Type t, string name, string handler, bool prefix)
	{
		MethodInfo original = AccessTools.Method(t, name) ?? throw new MissingMethodException(t.FullName, name);
		HarmonyMethod harmonyMethod = new HarmonyMethod(typeof(Plugin), handler)
		{
			priority = 0
		};
		h.Patch(original, prefix ? harmonyMethod : null, prefix ? null : harmonyMethod);
	}

	private static string Hash(byte[] bytes)
	{
		return Convert.ToHexString(SHA256.HashData(bytes));
	}

	private static string SnapshotPath(string key, string fingerprint)
		=> Path.Combine(stateDirectory, key, fingerprint + ".json");

	private static string HashFile(string path)
	{
		using var stream=File.OpenRead(path);
		using var sha=SHA256.Create();
		return Convert.ToHexString(sha.ComputeHash(stream));
	}

	internal static void AtomicWrite(string path, string content)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		string text = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		File.WriteAllText(text, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		File.Move(text, path, overwrite: true);
	}

	internal static void Reset()
	{
		lock (Gate)
		{
			State = null;
			sessionPath = null;
			session = "";
			View = new Projection();
			Notice = "";
			Status = "Load a career to begin.";
			ResultRecovery.Reset();
            TrophyIntegration.Reset();
			AwardPipeline.Reset();
		}
	}

	private static string sessionPath;
	internal static bool Ensure()
	{
		if (string.IsNullOrWhiteSpace(SlotController.CurrentSlot) || GlobalValues.IsDefaultDB || string.IsNullOrWhiteSpace(GlobalValues.TeamId))
		{
			return false;
		}
		string careerFile = Path.GetFullPath(CareerFile);
		if (StringComparer.OrdinalIgnoreCase.Equals(sessionPath,careerFile) && State != null)
		{
            int seed=State.HistoricalSeed;
            NovemberRace.Seed(State);
            if(seed!=State.HistoricalSeed) View=Engine.Project(State);
			return true;
		}
		string text = Hash(Encoding.UTF8.GetBytes(careerFile.ToUpperInvariant()));
		string fingerprint = File.Exists(careerFile) ? HashFile(careerFile) : "new";
		string path = SnapshotPath(text, fingerprint);
		State = (File.Exists(path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(path), Json) : new State
		{
			Rules = defaults
		});
		if (State == null || State.Schema != 1)
		{
			throw new InvalidDataException("Unsupported Grand Slam state");
		}
		session = text;
		sessionPath = careerFile;
        NovemberRace.Seed(State);
		AwardPipeline.Restore();
		View = Engine.Project(State);
		Instance.Log.LogInfo("[GrandSlam] Loaded Grand Slam achievements: " + View.Awards.Count((Award a) => a.Kind == "Grand Slam Winner"));
		Status = (File.Exists(path) ? "Progress restored for this exact save." : "New race: results count from addon activation.");
		ManualLogSource log = Instance.Log;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(19, 3, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("Career ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(SlotController.CurrentSlot);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(": ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(Status);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" (");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(State.Results.Count);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" events)");
		}
		log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
		return true;
	}

	private static void SaveSnapshot(SaveWriter.Job __0)
	{
		try
		{
			lock (Gate)
			{
				if ((!CareerReady && State == null) || !Ensure() || __0?.Files == null)
				{
					return;
				}
				string fullPath = Path.GetFullPath(CareerFile);
				Il2CppSystem.Collections.Generic.List<SaveWriter.PendingFile>.Enumerator enumerator = __0.Files.GetEnumerator();
				while (enumerator.MoveNext())
				{
					SaveWriter.PendingFile current = enumerator.Current;
					if (!string.Equals(Path.GetFullPath(current.FinalPath), fullPath, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					string fingerprint;
					if (current.Bytes != null)
					{
						fingerprint = Convert.ToHexString(SHA256.HashData(current.Bytes.AsSpan()));
					}
					else
					{
						if (!File.Exists(current.TempPath))
						{
							throw new IOException("Pending metadata bytes are unavailable");
						}
						fingerprint = HashFile(current.TempPath);
					}
					AtomicWrite(SnapshotPath(session, fingerprint), JsonSerializer.Serialize(State, Json));
					Instance.Log.LogInfo("Grand Slam save snapshot prepared (career data hash).");
					Instance.Log.LogInfo("[GrandSlam] Achievement persisted with queued career save: " + View.Awards.Count((Award a) => a.Kind == "Grand Slam Winner"));
					if (State.Achievements.Count > 0)
					{
						Instance.Log.LogInfo("[GrandSlam] Payment persisted in queued SlotData (CareerEarnings + payment keys); achievements=" + State.Achievements.Count);
					}
					return;
				}
				Instance.Log.LogWarning("Grand Slam: career data absent from save job; snapshot not bound. Files: " + string.Join(", ", from x in __0.Files.ToArray()
					select x.FinalPath));
			}
		}
		catch (Exception e)
		{
			Fail("Save snapshot", e);
		}
	}

	internal static object? CalendarEvent(DataTournament t)
	{
		if (eventOf == null)
		{
			eventOf = EmSkinUi.ActiveCore()?.GetType("Calendar")?.GetMethod("EventOf", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		}
		if (eventOf?.DeclaringType?.Assembly != EmSkinUi.ActiveCore())
		{
			eventOf = EmSkinUi.ActiveCore()?.GetType("Calendar")?.GetMethod("EventOf", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		}
		return eventOf?.Invoke(null, new object[1] { t });
	}

	private static string Field(object o, string name)
	{
		return o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o)?.ToString() ?? "";
	}

	internal static bool EligibleTournament(DataTournament tournament, object calendarEvent) =>
		TryDescribe(tournament, calendarEvent, out _, out _);

	internal static bool TryDescribe(DataTournament? tournament, object? calendarEvent, out string slot, out string category)
	{
		slot = "";
		category = "";
		if (tournament == null) return false;
		string qualFor = calendarEvent != null ? Field(calendarEvent, "QualFor") : "";
		if (!TournamentEligibility.Accepts((int)tournament.Tier, qualFor, tournament.Name))
			return false;
		if (calendarEvent != null)
		{
			string calSlot = Field(calendarEvent, "Slot");
			string calLogo = Field(calendarEvent, "Logo");
			if (Eligible(calSlot, calLogo))
			{
				slot = calSlot;
				category = Slots[calSlot].category;
				return true;
			}
			if (!string.IsNullOrEmpty(Field(calendarEvent, "Name")))
				return false;
		}
		return TryClassifyLegacy(tournament, out slot, out category);
	}

	private static bool TryClassifyLegacy(DataTournament tournament, out string slot, out string category)
	{
		slot = "";
		category = "";
		string logo = tournament.LogoKey ?? "";
		string name = tournament.Name ?? "";
		int tier = (int)tournament.Tier;
		bool isEpl = string.Equals(logo, "ESL Pro League", StringComparison.OrdinalIgnoreCase)
			|| name.IndexOf("ESL Pro League", StringComparison.OrdinalIgnoreCase) >= 0;
		bool isIem = string.Equals(logo, "IEM", StringComparison.OrdinalIgnoreCase)
			|| name.StartsWith("IEM ", StringComparison.OrdinalIgnoreCase)
			|| name.IndexOf(" IEM ", StringComparison.OrdinalIgnoreCase) >= 0
			|| name.IndexOf("Intel Extreme Masters", StringComparison.OrdinalIgnoreCase) >= 0;
		bool isEslMajor = tier == 2 && (isIem
			|| string.Equals(logo, "ESL", StringComparison.OrdinalIgnoreCase)
			|| name.IndexOf("ESL", StringComparison.OrdinalIgnoreCase) >= 0
			|| name.IndexOf("Cologne", StringComparison.OrdinalIgnoreCase) >= 0
			|| name.IndexOf("Katowice", StringComparison.OrdinalIgnoreCase) >= 0
			|| name.IndexOf("Krak", StringComparison.OrdinalIgnoreCase) >= 0);
		if (!isEpl && !isIem && !isEslMajor)
			return false;
		bool championship = tier == 2
			|| name.IndexOf("Cologne", StringComparison.OrdinalIgnoreCase) >= 0
			|| name.IndexOf("Katowice", StringComparison.OrdinalIgnoreCase) >= 0
			|| name.IndexOf("Krak", StringComparison.OrdinalIgnoreCase) >= 0;
		category = championship ? "Championship" : "Masters";
		slot = championship ? "legacy-championship" : "legacy-masters";
		return true;
	}
	internal static void Finished(DataTournament __instance)
	{
		try
		{
			lock (Gate)
			{
				if(__instance==null || !TournamentEligibility.EligibleTier((int)__instance.Tier))return;
				object? obj = CalendarEvent(__instance);
				if (obj == null && Verbose.Value)
				{
					Instance.Log.LogWarning("No calendar mapping (using tournament fallback): " + __instance.Id);
				}
				if (!TryDescribe(__instance, obj, out string text, out string category) || !Ensure())
				{
					return;
				}
				string key = __instance.DateEnd.Year + ":" + __instance.Id;
				var existing=State.Results.FirstOrDefault(x=>x.Key==key);
                if (existing!=null && existing.WinnerPlayers.Distinct().Count()>=3)
				{
					return;
				}
				if(__instance.FinalList==null || __instance.FinalList.Count<2) return;
                TournamentFinalData winner = null;
				TournamentFinalData tournamentFinalData = null;
				Il2CppSystem.Collections.Generic.List<TournamentFinalData>.Enumerator enumerator = __instance.FinalList.GetEnumerator();
				while (enumerator.MoveNext())
				{
					TournamentFinalData current = enumerator.Current;
                    if(current==null)continue;
					if (current.Place == 1)
					{
						winner = current;
					}
					if (current.Place == 2)
					{
						tournamentFinalData = current;
					}
				}
				if (winner == null || tournamentFinalData == null)
				{
					throw new InvalidDataException("FinalList has no first/second place: " + __instance.Id);
				}
				DataMatch dataMatch = null;
				if(__instance.MatchIdList!=null) {
                Il2CppSystem.Collections.Generic.HashSet<string>.Enumerator enumerator2 = __instance.MatchIdList.GetEnumerator();
				while (enumerator2.MoveNext())
				{
					DataMatch dataMatch2 = ResultRecovery.ReadMatch(enumerator2.Current);
					if (dataMatch2 != null && dataMatch2.IsMatchOver && !(dataMatch2.WinnerId != winner.TeamId) && !(dataMatch2.LosserId != tournamentFinalData.TeamId) && (dataMatch2.Type & (TypeMatch.FINAL | TypeMatch.UB_GRAND_FINAL)) != 0 && (dataMatch == null || dataMatch2.Date.Ticks > dataMatch.Date.Ticks || (dataMatch2.Date.Ticks == dataMatch.Date.Ticks && string.CompareOrdinal(dataMatch2.Id, dataMatch.Id) > 0)))
					{
						dataMatch = dataMatch2;
					}
				}
				}
                string[] array = Array.Empty<string>();
				string[] loserPlayers = Array.Empty<string>();
				array = Roster(dataMatch, winner.TeamId);
				loserPlayers = Roster(dataMatch, tournamentFinalData.TeamId);
				Result result = new Result
				{
					Key = key,
					Slot = text,
					Name = __instance.Name,
					Category = category,
					Date = __instance.DateEnd.Ticks,
					Winner = winner.TeamId,
					WinnerName = (winner.Team?.Name ?? winner.TeamId),
					Loser = tournamentFinalData.TeamId,
					LoserName = (tournamentFinalData.Team?.Name ?? tournamentFinalData.TeamId),
					WinnerPlayers = array,
					LoserPlayers = loserPlayers
				};
				System.Collections.Generic.HashSet<string> old = View.Awards.Select((Award x) => x.Key).ToHashSet();
				if(existing!=null) { if(array.Length<3) return; State.Results.Remove(existing); }
                Engine.Add(State, result);
				View = Engine.Project(State);
				AtomicWrite(SnapshotPath(session, "active"), JsonSerializer.Serialize(State, Json));
				AtomicWrite(SnapshotPath(session, "awards"), JsonSerializer.Serialize(View.Awards, Json));
				if (array.Length < 3)
				{
					Status = "Final roster unavailable: event consumes a slot; its win cannot qualify.";
				}
				else
				{
					Status = "Last event: " + __instance.Name;
				}
				foreach (Award item in View.Awards.Where((Award x) => !old.Contains(x.Key)))
				{
					Notify($"{item.Kind}: {item.Name} — ${item.Amount:N0} (player award ledger)");
				}
				if (!View.Awards.Any((Award x) => x.Key.StartsWith(key + "/")) && View.Races.Any((Race x) => x.Team == winner.TeamId && x.Wins >= 3))
				{
					Notify("Grand Slam Contender: " + result.WinnerName);
				}
				if (Verbose.Value)
				{
					ManualLogSource log = Instance.Log;
					bool isEnabled;
					BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(30, 4, out isEnabled);
					if (isEnabled)
					{
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("Accepted ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(key);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" / ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(text);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(": ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(result.WinnerName);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(", final players=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(array.Length);
					}
					log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
				}
			}
		}
		catch (Exception e)
		{
			Fail("Tournament finish", e);
		}
	}

	private static string[] Roster(DataMatch match, string team)
	{
		System.Collections.Generic.HashSet<string> hashSet = new System.Collections.Generic.HashSet<string>();
		if (match != null && match.MapStats != null)
		{
			foreach (MapOverallRecord mapStat in match.MapStats)
			{
				if (mapStat == null || mapStat._playerStats == null)
				{
					continue;
				}
				foreach (string key in mapStat._playerStats.Keys)
				{
					if (!string.IsNullOrEmpty(key) && mapStat.GetPlayerTeam(key) == team)
					{
						hashSet.Add(key);
					}
				}
			}
		}
		if (hashSet.Count < 3)
		{
			string[] fallback = GetTeamRoster(team);
			foreach (string p in fallback)
			{
				hashSet.Add(p);
			}
		}
		return hashSet.OrderBy((string x) => x).ToArray();
	}

	private static string[] GetTeamRoster(string teamId)
	{
		if (string.IsNullOrEmpty(teamId))
		{
			return Array.Empty<string>();
		}
		System.Collections.Generic.HashSet<string> hashSet = new System.Collections.Generic.HashSet<string>();
		try
		{
			DataTeam t = DataBase<DataTeams, DataTeam>.Get(teamId);
			if (t != null)
			{
				Il2CppSystem.Collections.Generic.List<DataPlayer> mainSquad = t.GetMainSquadPlayers();
				if (mainSquad != null)
				{
					for (int i = 0; i < mainSquad.Count; i++)
					{
						DataPlayer p = mainSquad[i];
						if (p != null && !string.IsNullOrEmpty(((DataEntity)p).Id))
						{
							hashSet.Add(((DataEntity)p).Id);
						}
					}
				}
				if (hashSet.Count < 3)
				{
					Il2CppSystem.Collections.Generic.List<DataPlayer> allPlayers = t.GetAllPlayers();
					if (allPlayers != null)
					{
						for (int j = 0; j < allPlayers.Count; j++)
						{
							DataPlayer p2 = allPlayers[j];
							if (p2 != null && !string.IsNullOrEmpty(((DataEntity)p2).Id))
							{
								hashSet.Add(((DataEntity)p2).Id);
							}
						}
					}
				}
			}
		}
		catch
		{
		}
		return hashSet.OrderBy((string x) => x).ToArray();
	}

	private static void Notify(string text)
	{
		Instance.Log.LogInfo(text);
		if (Notifications.Value)
		{
			Notice = text;
			NoticeUntil = DateTime.UtcNow.AddSeconds(20.0);
		}
	}

	internal static void Fail(string context, Exception e)
	{
		Status = context + " failed; see BepInEx log.";
		Instance.Log.LogError(context + ": " + e);
	}
}

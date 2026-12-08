using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using Il2CppSystem.Collections.Generic;

namespace IamgriGrandSlam;

internal static class AwardPipeline
{
	private const string Anchor = "egs-achievement|";

	private static Projection? applied;

	private static State? appliedState;

	internal static bool SavePending;
	private static EmSkinUi saveUi;

	internal static void Reset()
	{
		applied = null;
		appliedState = null;
		SavePending = false;
	}

	internal static void SaveIfReady()
	{
		if (!SavePending || Plugin.State == null || MainWindows.Instance == null)
		{
			return;
		}
		Assembly assembly = EmSkinUi.ActiveCore();
		if (assembly == null)
		{
			return;
		}
		if(saveUi?.Core!=assembly)saveUi=new EmSkinUi(assembly);
		EmSkinUi emSkinUi=saveUi;
		object obj = emSkinUi.Static("Day", "Running");
		if (obj is bool && (bool)obj)
		{
			return;
		}
		obj = emSkinUi.Static("Autosave", "Saving");
		if (obj is bool && (bool)obj)
		{
			return;
		}
		SavePending = false;
		try
		{
			SlotController.AutoSave();
		}
		catch
		{
			SavePending = true;
			throw;
		}
	}

	internal static void Restore()
	{
		List<DataTeam> list = DataBase<DataTeams, DataTeam>.List.TryCast<List<DataTeam>>() ?? throw new InvalidOperationException("Native team registry unavailable");
		for (int i = 0; i < list.Count; i++)
		{
			DataTeam dataTeam = list[i];
			if (dataTeam.SentContractExpiryKeys == null)
			{
				continue;
			}
			foreach (string sentContractExpiryKey in dataTeam.SentContractExpiryKeys)
			{
				if (sentContractExpiryKey.StartsWith("egs-achievement|", StringComparison.Ordinal))
				{
					GrandSlamAchievement a = JsonSerializer.Deserialize<GrandSlamAchievement>(sentContractExpiryKey.Substring("egs-achievement|".Length));
					if (a != null && !Plugin.State.Achievements.Any((GrandSlamAchievement x) => x.Id == a.Id))
					{
						Plugin.State.Achievements.Add(a);
					}
				}
			}
		}
	}

	private static string RecipientNick(State state, string playerId)
	{
		string nick = DataBase<DataPlayers, DataPlayer>.Get(playerId)?.Nick;
		if (!string.IsNullOrEmpty(nick)) return nick;
		return state.Achievements.SelectMany(a => a.Recipients)
			.LastOrDefault(r => r.PlayerId == playerId && !string.IsNullOrEmpty(r.Nick))?.Nick ?? playerId;
	}
	internal static void Flush()
	{
		lock (Plugin.Gate)
		{
			State state = Plugin.State;
			if (state == null || (applied == Plugin.View && appliedState == state))
			{
				return;
			}
			bool isEnabled;
			foreach (Award award in Plugin.View.Awards.Where((Award award2) => award2.Kind == "Grand Slam Winner"))
			{
				if (state.Achievements.Any((GrandSlamAchievement grandSlamAchievement2) => grandSlamAchievement2.SourceKey == award.Key))
				{
					continue;
				}
				Result result = state.Results.Single((Result x) => award.Key == x.Key + "/Grand Slam Winner");
				string[] corePlayers = award.CorePlayers;
				if (corePlayers.Length < 3)
				{
					throw new InvalidDataException("Confirmed award has no common core");
				}
				long[] shares = PrizeSplit.Equal(award.Amount, corePlayers.Length);
				PrizeRecipient[] recipients = corePlayers.Select((string pid, int i) => new PrizeRecipient(pid, RecipientNick(state, pid), shares[i], Enumerable.Count(state.Achievements, (GrandSlamAchievement grandSlamAchievement2) => grandSlamAchievement2.Recipients.Any((PrizeRecipient r) => r.PlayerId == pid)) + 1)).ToArray();
				GrandSlamAchievement grandSlamAchievement = new GrandSlamAchievement(TrophyIntegration.LegacyId(award), award.Key, award.Team, award.Name, award.Season, Enumerable.Count(state.Achievements, (GrandSlamAchievement grandSlamAchievement2) => grandSlamAchievement2.WinnerTeamId == award.Team) + 1, award.Date, result.Key, result.Name, award.Events.ToArray(), recipients, award.Amount, RandomNumberGenerator.GetInt32(10), award.Team == GlobalValues.TeamId);
				state.Achievements.Add(grandSlamAchievement);
				SavePending = true;
				ManualLogSource log = Plugin.Instance.Log;
				BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(78, 3, out isEnabled);
				if (isEnabled)
				{
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] GRAND SLAM CONFIRMED; Team: ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(grandSlamAchievement.WinnerName);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; Achievement ID: ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(grandSlamAchievement.Id);
					bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; Eligible players: ");
					bepInExInfoLogInterpolatedStringHandler.AppendFormatted(string.Join(", ", corePlayers));
				}
				log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
			}
			TrophyIntegration.Reconcile();
			foreach (GrandSlamAchievement a in state.Achievements)
			{
				DataTeam dataTeam = DataBase<DataTeams, DataTeam>.Get(a.WinnerTeamId) ?? throw new InvalidDataException("Winner team unavailable");
				List<string> keys = dataTeam.SentContractExpiryKeys ?? (dataTeam.SentContractExpiryKeys = new List<string>());
				string item = "egs-achievement|" + JsonSerializer.Serialize(a);
				if (!keys.Contains(item))
				{
					keys.Add(item);
				}
				(PrizeRecipient, DataPlayer, string)[] array = (from r in a.Recipients
					select (r: r, p: DataBase<DataPlayers, DataPlayer>.Get(r.PlayerId), key: "egs-payment|" + a.Id + "|" + r.PlayerId) into x
					where !keys.Contains(x.key)
					select x).ToArray();
				(PrizeRecipient, DataPlayer, string)[] array2 = array;
				for (int num = 0; num < array2.Length; num++)
				{
					(PrizeRecipient, DataPlayer, string) tuple = array2[num];
					if (tuple.Item2 == null)
					{
						continue;
					}
					checked
					{
						_ = tuple.Item2.CareerEarnings + tuple.Item1.Amount;
					}
				}
				if (array.Length != 0)
				{
					ManualLogSource log2 = Plugin.Instance.Log;
					BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(45, 2, out isEnabled);
					if (isEnabled)
					{
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] Prize pool: $");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(a.PrizeMoney, "N0");
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; Prize recipients: ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(a.Recipients.Length);
					}
					log2.LogInfo(bepInExInfoLogInterpolatedStringHandler);
				}
				array2 = array;
				for (int num = 0; num < array2.Length; num++)
				{
					(PrizeRecipient, DataPlayer, string) tuple2 = array2[num];
					// Keep retired recipients in the ledger; no live earnings record exists.
					if (tuple2.Item2 == null)
					{
						keys.Add(tuple2.Item3);
						SavePending = true;
						Plugin.Instance.Log.LogInfo("[GrandSlam] Recipient unavailable; award retained for " + tuple2.Item1.Nick + " [" + tuple2.Item1.PlayerId + "]");
						continue;
					}
					long careerEarnings = tuple2.Item2.CareerEarnings;
					try
					{
						tuple2.Item2.CareerEarnings = checked(careerEarnings + tuple2.Item1.Amount);
						keys.Add(tuple2.Item3);
					}
					catch
					{
						tuple2.Item2.CareerEarnings = careerEarnings;
						throw;
					}
					ManualLogSource log3 = Plugin.Instance.Log;
					BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(67, 6, out isEnabled);
					if (isEnabled)
					{
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] Payment per recipient: ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(tuple2.Item1.Nick);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" [");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(tuple2.Item1.PlayerId);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("] $");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(tuple2.Item1.Amount, "N0");
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; CareerEarnings ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(careerEarnings);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" -> ");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(tuple2.Item2.CareerEarnings);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; key=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(tuple2.Item3);
					}
					log3.LogInfo(bepInExInfoLogInterpolatedStringHandler);
					SavePending = true;
				}
				string item2 = "egs-mail|" + a.Id;
				if (!keys.Contains(item2))
				{
					if (!DataEmails.Emails.ToArray().Any((DataEmail e) => GrandSlamMail.Read(e)?.Id == a.Id))
					{
						GrandSlamMail.Deliver(a);
					}
					keys.Add(item2);
					SavePending = true;
				}
			}
			applied = Plugin.View;
			appliedState = state;
		}
	}
}

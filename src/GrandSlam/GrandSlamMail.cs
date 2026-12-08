using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using HarmonyLib;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriGrandSlam;

internal static class GrandSlamMail
{
	private const string Marker = "<link=\"egs-news|";

	private static EmSkinUi? ui;

	private static bool custom;

	private static GameObject? cardRoot;

	private static readonly System.Collections.Generic.List<(object Card, object Photo)> playerCards = new System.Collections.Generic.List<(object, object)>();

	private static readonly System.Collections.Generic.List<System.IntPtr> portraitClicks = new System.Collections.Generic.List<System.IntPtr>();

	private static (string Slot,bool Russian,System.IntPtr List) mailScope;
	private static System.IntPtr mailFirst,mailLast;
	private static int mailCount;

	internal static readonly string[] Russian = new string[10] { "{0} завершает гонку ESL Grand Slam. Решающий шаг сделан на {1}.", "Четыре зачётных титула складываются в Grand Slam для {0}. Развязка — {1}.", "{0} достигает цели сезона Grand Slam после победы на {1}.", "За результатом {0} стоит общее ядро четырёх победных составов. Гонку закрыл турнир {1}.", "Титул на {1} приносит {0} подтверждённый ESL Grand Slam.", "{0} проходит все условия Grand Slam. Последняя победа в зачётной серии — {1}.", "Для {0} победа на {1} стала завершением пути к призу Grand Slam.", "Итоги {1} определили чемпиона очередной гонки ESL Grand Slam: {0}.", "{0} соединяет турнирные победы в один большой результат — ESL Grand Slam. Финальная точка: {1}.", "Гонка закрыта: {0} подтверждает Grand Slam на {1}. Награды получают участники общего ядра." };

	internal static readonly string[] English = new string[10] { "{0} complete the ESL Grand Slam, sealing the race at {1}.", "Four qualifying titles add up to an ESL Grand Slam for {0}. The deciding victory came at {1}.", "{0} reach the Grand Slam target following their victory at {1}.", "A shared player core links all four winning lineups for {0}. The race ended at {1}.", "The title at {1} secures a confirmed ESL Grand Slam for {0}.", "{0} satisfy every Grand Slam requirement. Their final qualifying victory came at {1}.", "For {0}, winning {1} completed the road to the Grand Slam prize.", "The outcome of {1} settles this ESL Grand Slam race: {0} are the champions.", "{0} turn four tournament victories into an ESL Grand Slam, completing the set at {1}.", "The race is complete: {0} secure their Grand Slam at {1}. The common core receives the awards." };

	internal static bool RussianLanguage => string.Equals(ui?.Static("Tr", "Lang")?.ToString(), "RU", System.StringComparison.OrdinalIgnoreCase);

	private static string Money(long value, bool ru)
	{
		return value.ToString("N0", CultureInfo.GetCultureInfo(ru ? "ru-RU" : "en-US"));
	}

	internal static string Article(GrandSlamAchievement a, bool ru)
	{
		string text = string.Format((ru ? Russian : English)[a.TemplateVariant], a.WinnerName, a.CompletionTournament);
		string text2 = a.TeamGrandSlamCount switch
		{
			1 => ru ? "Это первый Grand Slam команды в истории этой карьеры." : "This is the team's first Grand Slam in this career.", 
			2 => ru ? "Команда во второй раз выигрывает Grand Slam." : "The team have won the Grand Slam for a second time.", 
			3 => ru ? "Третий Grand Slam — редкое повторение большого достижения." : "A third Grand Slam marks a rare repeat achievement.", 
			4 => ru ? "Четвёртый Grand Slam подтверждает исторический масштаб достижений команды." : "A fourth Grand Slam underlines the team's remarkable record.", 
			_ => ru ? $"На счету команды уже {a.TeamGrandSlamCount} побед в Grand Slam." : $"The team's Grand Slam tally now stands at {a.TeamGrandSlamCount}.", 
		};
		string text3 = ((!a.UserTeam) ? "" : (ru ? "Поздравляем! Ваша команда выполнила все условия ESL Grand Slam.\n\n" : "Congratulations! Your team have completed every ESL Grand Slam requirement.\n\n"));
		return text3 + text + "\n\n" + text2 + "\n\n" + (ru ? "Призовой фонд игрокам: " : "Player prize pool: ") + "$" + Money(a.PrizeMoney, ru) + ". " + (ru ? "Год: " : "Year: ") + new System.DateTime(a.Date).Year + ".";
	}

	internal static GrandSlamAchievement? Read(DataEmail? email)
	{
		string text = email?.BodyAfterContent ?? "";
		int num = text.IndexOf("<link=\"egs-news|", System.StringComparison.Ordinal);
		if (num < 0)
		{
			return null;
		}
		num += "<link=\"egs-news|".Length;
		int num2 = text.IndexOf('"', num);
		if (num2 < 0)
		{
			return null;
		}
		try
		{
			return JsonSerializer.Deserialize<GrandSlamAchievement>(Encoding.UTF8.GetString(System.Convert.FromBase64String(text.Substring(num, num2 - num))));
		}
		catch
		{
			return null;
		}
	}

	internal static void Deliver(GrandSlamAchievement a)
	{
		bool russianLanguage = RussianLanguage;
		EmailAuthor emailAuthor = EmailAuthorFactory.CreateNews(NewsSource.EMTV);
		emailAuthor.Address = "grandslam@hltv.org";
		DataEmail email = new DataEmail(emailAuthor, isIncoming: true)
		{
			Date = new Il2CppSystem.DateTime(a.Date),
			IsRead = false
		};
		email.WithSubject(russianLanguage ? (a.WinnerName + " выигрывает ESL Grand Slam") : (a.WinnerName + " WINS THE ESL GRAND SLAM"));
		email.WithBodyBeforeContent(Article(a, russianLanguage));
		email.WithBodyAfterContent("<link=\"egs-news|" + System.Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(a))) + "\"></link>");
		DataEmails.Add(email);
		ManualLogSource log = Plugin.Instance.Log;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(71, 2, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] HLTV mail created; achievement=");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(a.Id);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; HLTV template variant: ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(a.TemplateVariant + 1);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("/10");
		}
		log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
	}

	internal static void Initialize()
	{
		Assembly assembly = EmSkinUi.ActiveCore();
		if (!(assembly == null) && !(ui?.Core == assembly))
		{
			new Harmony("local.iamgri.grandslam.mail").UnpatchSelf();
			ForgetPortraits();
			ui = new EmSkinUi(assembly);
			custom = false;
			cardRoot = null;
			mailScope = default;
			Harmony harmony = new Harmony("local.iamgri.grandslam.mail");
			harmony.Patch(AccessTools.Method(ui.Type("MailTop20"), "Is"), null, new HarmonyMethod(typeof(GrandSlamMail), "Is"));
			harmony.Patch(AccessTools.Method(ui.Type("MailTop20"), "Render"), new HarmonyMethod(typeof(GrandSlamMail), "Render"));
		}
	}

	internal static void RefreshStoredMail()
	{
		if (ui == null)
		{
			return;
		}
		var emails=DataEmails.Emails;
		if(emails==null)return;
		bool ru=RussianLanguage;
		var scope=(SlotController.CurrentSlot,ru,emails.Pointer);
		int count=emails.Count,begin=0,end=count;
		var first=count==0?System.IntPtr.Zero:emails[0]?.Pointer??System.IntPtr.Zero;
		var last=count==0?System.IntPtr.Zero:emails[count-1]?.Pointer??System.IntPtr.Zero;
		if(scope==mailScope && mailCount>0 && count>=mailCount){
			if(count==mailCount && first==mailFirst && last==mailLast)return;
			if(count>mailCount && first==mailFirst && emails[mailCount-1]?.Pointer==mailLast)begin=mailCount;
			else if(count>mailCount && last==mailLast && emails[count-mailCount]?.Pointer==mailFirst)end=count-mailCount;
		}
		int num = 0;
		for(int i=begin;i<end;i++)
		{
			DataEmail current = emails[i];
			GrandSlamAchievement grandSlamAchievement = Read(current);
			if (!(grandSlamAchievement == null))
			{
				string subject=ru ? (grandSlamAchievement.WinnerName + " выигрывает ESL Grand Slam") : (grandSlamAchievement.WinnerName + " WINS THE ESL GRAND SLAM");
				string body=Article(grandSlamAchievement,ru);
				if(current.Subject==subject && current.BodyBeforeContent==body && current.Author.Address=="grandslam@hltv.org")continue;
				num++;
				current.WithSubject(subject);
				current.WithBodyBeforeContent(body);
				EmailAuthor author = current.Author;
				author.Address = "grandslam@hltv.org";
				current.Author = author;
			}
		}
		mailScope=scope;mailCount=count;mailFirst=first;mailLast=last;
		if (num == 0)
		{
			return;
		}
		MainWindows instance = MainWindows.Instance;
		if (instance != null)
		{
			foreach (EmailView componentsInChild in instance.GetComponentsInChildren<EmailView>(includeInactive: true))
			{
				if (Read(componentsInChild._email) != null)
				{
					componentsInChild.SetupHeader(componentsInChild._email);
					componentsInChild.SetupBody(componentsInChild._email);
				}
			}
			foreach (EmailRow componentsInChild2 in instance.GetComponentsInChildren<EmailRow>(includeInactive: true))
			{
				if (Read(componentsInChild2._email) != null && componentsInChild2._subject != null)
				{
					componentsInChild2._subject.text = componentsInChild2._email.Subject;
				}
			}
		}
		string[] array = new string[2] { "_paneSig", "_listSig" };
		foreach (string name in array)
		{
			ui.Type("InboxPage").GetField(name, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, "");
		}
		ManualLogSource log = Plugin.Instance.Log;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(52, 2, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam] Mail localization refreshed: ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(ui.Static("Tr", "Lang"));
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; messages=");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(num);
		}
		log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
	}

	private static void Is(DataEmail __0, ref bool __result)
	{
		if (Read(__0) != null)
		{
			__result = true;
		}
	}

	private static bool Render(Transform __0, DataEmail __1, float __2, float __3, float __4, ref float __result)
	{
		GrandSlamAchievement grandSlamAchievement = Read(__1);
		if (grandSlamAchievement == null)
		{
			if (custom)
			{
				ForgetPortraits();
				ui.Call("MailTop20", "Teardown");
				custom = false;
				cardRoot = null;
			}
			return true;
		}
		try
		{
			bool russianLanguage = RussianLanguage;
			EmSkinUi emSkinUi = ui;
			float num = System.Math.Max(__4, (float)emSkinUi.Static("InboxPage", "BlockWidth"));
			emSkinUi.Call("MailTop20", "Build", __0, num);
			object obj = System.Activator.CreateInstance(emSkinUi.Type("MailTop20+Data"), nonPublic: true);
			EmSkinUi.Set(obj, "Id", "");
			EmSkinUi.Set(obj, "Nick", grandSlamAchievement.WinnerName);
			EmSkinUi.Set(obj, "Full", new System.DateTime(grandSlamAchievement.Date).Year.ToString());
			EmSkinUi.Set(obj, "Country", "");
			EmSkinUi.Set(obj, "Teams", grandSlamAchievement.WinnerName);
			EmSkinUi.Set(obj, "TeamId", grandSlamAchievement.WinnerTeamId);
			EmSkinUi.Set(obj, "Year", new System.DateTime(grandSlamAchievement.Date).Year);
			EmSkinUi.Set(obj, "StatsRead", true);
			object obj2 = System.Activator.CreateInstance(emSkinUi.Type("YearAwards+Winner"), nonPublic: true);
			EmSkinUi.Set(obj2, "Kind", System.Enum.Parse(emSkinUi.Type("YearAwards+Kind"), "Coach"));
			EmSkinUi.Set(obj2, "Year", new System.DateTime(grandSlamAchievement.Date).Year);
			EmSkinUi.Set(obj, "Award", obj2);
			System.Collections.Generic.List<string>[] obj3 = (System.Collections.Generic.List<string>[])EmSkinUi.Field(obj, "Podium");
			obj3[0].AddRange(grandSlamAchievement.Recipients.Select((PrizeRecipient r) => r.Nick + " · $" + r.Amount.ToString("N0")));
			obj3[1].AddRange(grandSlamAchievement.WinningEvents);
			obj3[2].AddRange(grandSlamAchievement.Recipients.Select((PrizeRecipient r) => r.Nick + " ×" + r.GrandSlamCount));
			float num2 = (float)emSkinUi.Call("MailTop20", "Draw", obj, num);
			Set("_rank", "GRAND SLAM\n<size=48%>" + (russianLanguage ? "ЧЕМПИОНЫ" : "CHAMPIONS") + "</size>");
			emSkinUi.Call("Fonts", "SetSize", (TMP_Text)emSkinUi.Static("MailTop20", "_rank"), 48f);
			emSkinUi.Place(((TMP_Text)emSkinUi.Static("MailTop20", "_rank")).gameObject, num - 380f, num2 - 160f, 360f, 130f);
			Set("_brand", "HLTV  /  ESL GRAND SLAM  /  " + new System.DateTime(grandSlamAchievement.Date).Year);
			IList list = (IList)emSkinUi.Static("MailTop20", "_podHead");
			string[] array = ((!russianLanguage) ? new string[3] { "WINNING CORE", "QUALIFYING TITLES", "GRAND SLAM" } : new string[3] { "ПОБЕДНЫЙ СОСТАВ", "ЗАЧЁТНЫЕ ТУРНИРЫ", "GRAND SLAM" });
			for (int i = 0; i < 3; i++)
			{
				emSkinUi.Call("PlayerMain", "SetText", (TMP_Text)list[i], array[i], 0u);
			}
			object obj4 = emSkinUi.Static("MailTop20", "_photo");
			Image image = EmSkinUi.Field<Image>(obj4, "Img");
			EmSkinUi.Field<Image>(emSkinUi.Static("MailTop20", "_staffPhoto"), "Img").gameObject.SetActive(value: false);
			image.gameObject.SetActive(value: true);
			Sprite sprite = (Sprite)emSkinUi.Call("Trophies", "For", grandSlamAchievement.Id, "ESL Grand Slam", 0);
			emSkinUi.CallOn(emSkinUi.Static("MailTop20", "_logos"), "SetSprite", obj4, grandSlamAchievement.Id, sprite);
			image.sprite = sprite;
			emSkinUi.Call("Trophies", "PlaceCentred", image.GetComponent<RectTransform>(), num - 340f, 18f, 320f, 320f);
			GameObject gameObject = (GameObject)emSkinUi.Static("MailTop20", "_root");
			Portraits(gameObject, grandSlamAchievement, num, russianLanguage);
			emSkinUi.Place(gameObject, __2, __3, num, num2);
			custom = true;
			__result = __3 + num2 + 16f;
			return false;
		}
		catch (System.Exception e)
		{
			Plugin.Fail("Native HLTV Awards render", e);
			__result = __3;
			return false;
		}
	}

	private static void Portraits(GameObject root, GrandSlamAchievement a, float w, bool ru)
	{
		EmSkinUi emSkinUi = ui;
		string[] array = new string[4] { "_podHead", "_podList", "_podBadge", "_podNum" };
		foreach (string name in array)
		{
			foreach (Component item4 in (IEnumerable)emSkinUi.Static("MailTop20", name))
			{
				item4.gameObject.SetActive(value: false);
			}
		}
		GameObject gameObject = (GameObject)emSkinUi.Static("MailTop20", "_achHead");
		emSkinUi.Call("PlayerMain", "SetText", gameObject.GetComponentInChildren<TMP_Text>(), ru ? "ПОБЕДНЫЙ СОСТАВ" : "WINNING ROSTER", 0u);
		if (cardRoot != root)
		{
			ForgetPortraits();
			cardRoot = root;
		}
		FieldInfo field = emSkinUi.Type("MailMonthly").GetField("_root", BindingFlags.Static | BindingFlags.NonPublic);
		object value = field.GetValue(null);
		try
		{
			field.SetValue(null, root);
			while (playerCards.Count < a.Recipients.Length)
			{
				System.Collections.Generic.List<System.IntPtr> list = (System.Collections.Generic.List<System.IntPtr>)emSkinUi.Static("MailMonthly", "_clickables");
				int count = list.Count;
				object obj = emSkinUi.Call("MailMonthly", "NewCard", playerCards.Count);
				portraitClicks.AddRange(list.Skip(count));
				list.RemoveRange(count, list.Count - count);
				GameObject gameObject2 = EmSkinUi.Field<GameObject>(obj, "Go");
				EmSkinUi.Field<GameObject>(EmSkinUi.Field(obj, "Photo"), "Go").SetActive(value: false);
				object item = emSkinUi.Call("Look", "NewPhoto", gameObject2.transform, "ProfilePortrait", emSkinUi.Static("MailTop20", "_logos"));
				playerCards.Add((obj, item));
			}
		}
		finally
		{
			field.SetValue(null, value);
		}
		int num = System.Math.Max(5, a.Recipients.Length);
		float num2 = (w - 340f - 68f - (float)(num - 1) * 10f) / (float)num;
		uint num3 = (uint)emSkinUi.Call("Theme", "TeamColour", a.WinnerTeamId);
		for (int j = 0; j < playerCards.Count; j++)
		{
			(object Card, object Photo) tuple = playerCards[j];
			object item2 = tuple.Card;
			object item3 = tuple.Photo;
			GameObject gameObject3 = EmSkinUi.Field<GameObject>(item2, "Go");
			gameObject3.SetActive(j < a.Recipients.Length);
			if (j < a.Recipients.Length)
			{
				PrizeRecipient prizeRecipient = a.Recipients[j];
				EmSkinUi.Set(item2, "Id", prizeRecipient.PlayerId);
				emSkinUi.Place(gameObject3, 28f + (float)j * (num2 + 10f), 180f, num2, 212f);
				float num4 = System.Math.Min(110f, num2 - 12f);
				emSkinUi.Call("Look", "PlacePhoto", item3, (num2 - num4) / 2f, 10f, num4);
				emSkinUi.Call("Look", "SetPhoto", item3, emSkinUi.Static("MailTop20", "_logos"), prizeRecipient.PlayerId, num3, a.WinnerTeamId);
				TMP_Text tMP_Text = EmSkinUi.Field<TMP_Text>(item2, "Nick");
				emSkinUi.Call("PlayerMain", "SetText", tMP_Text, prizeRecipient.Nick, 0u);
				emSkinUi.Place(tMP_Text, 4f, 128f, num2 - 8f, 22f);
				object obj2 = EmSkinUi.Field(item2, "Rating");
				emSkinUi.Call("Look", "PlacePill", obj2, 5f, 158f, num2 - 10f, 24f);
				emSkinUi.Call("PlayerMain", "SetText", EmSkinUi.Field<TMP_Text>(obj2, "T"), "$" + Money(prizeRecipient.Amount, ru), emSkinUi.Colour("Gold"));
				TMP_Text tMP_Text2 = EmSkinUi.Field<TMP_Text>(item2, "Maps");
				emSkinUi.Place(tMP_Text2, 4f, 188f, num2 - 8f, 18f);
				emSkinUi.Call("PlayerMain", "SetText", tMP_Text2, "Grand Slam ×" + prizeRecipient.GrandSlamCount, 0u);
			}
		}
	}

	private static void ForgetPortraits()
	{
		if (ui != null)
		{
			ui.Forget(portraitClicks);
		}
		playerCards.Clear();
	}

	private static void Set(string field, string text)
	{
		ui.Call("PlayerMain", "SetText", (TMP_Text)ui.Static("MailTop20", field), text, 0u);
	}
}

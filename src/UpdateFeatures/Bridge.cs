using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace IamgriUpdateFeatures;

internal static class Bridge
{
	private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static Type club = null;

	private static MethodInfo newButton = null;

	private static MethodInfo placeButton = null;

	private static GameObject? root;

	private static GameObject? stickerOverlay;

	private static object? kitButton;
	private static GameObject? kitObject;
	private static Func<bool> showsMine;
	private static float nextOwnershipCheck;

	private static OrganizationStickersSection? section;

	private static int previousTab;

	private static bool showing;

	private static int errors;

	private static int lastStickerBuildGeneration = -1;

	private static float nextQueueLog;

	private static MethodInfo placeTabs = null;

	private static MethodInfo selectTab = null;

	internal static void Attach(Assembly active, Harmony harmony)
	{
		Cleanup();
		club = active.GetType("ClubPage", throwOnError: true);
		showsMine=AccessTools.PropertyGetter(club,"ShowsMine").CreateDelegate<Func<bool>>();
		newButton = club.GetMethod("NewBtn", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		placeButton = club.GetMethod("PlaceBtn", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		Type type = active.GetType("Look", throwOnError: true);
		placeTabs = type.GetMethod("PlaceTabs", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		selectTab = type.GetMethod("SelectTab", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		harmony.Patch(type.GetMethod("NewTabs", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic), new HarmonyMethod(typeof(Bridge), "AddStickerTab"));
		harmony.Patch(AccessTools.Method(club, "Build"), null, new HarmonyMethod(typeof(Bridge), "Built"));
		harmony.Patch(AccessTools.Method(club, "Tick"), null, new HarmonyMethod(typeof(Bridge), "Ticked"));
		harmony.Patch(AccessTools.Method(club, "Select"), new HarmonyMethod(typeof(Bridge), "Selecting"));
		
		FastTournamentArchive.Attach(harmony);
		
		JerseyPreview.Attach(harmony);
	}

	private static object? Static(string name)
	{
		return club.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
	}

	private static T? Static<T>(string name) where T : class
	{
		return Static(name) as T;
	}

	private static object? Field(object item, string name)
	{
		return item.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item);
	}

	private static GameObject? Go(object? button)
	{
		if (button != null)
		{
			return Field(button, "Go") as GameObject;
		}
		return null;
	}

	private static string Local(string ru, string en)
	{
		Type type = club.Assembly.GetType("Tr");
		if (!(type?.GetField("Lang", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null)?.ToString() ?? type?.GetProperty("Lang", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null)?.ToString() ?? "EN").Equals("RU", StringComparison.OrdinalIgnoreCase))
		{
			return en;
		}
		return ru;
	}

	private static void AddStickerTab(string name, ref IList<string> labels, ref Action<int> picked)
	{
		if (name != "Tabs" || labels.Count != 7 || labels[0] != "Info" || labels[6] != "Stats")
		{
			return;
		}
		Action<int> original = picked;
		labels = new List<string>(labels) { Local("Наклейки", "Stickers"), Local("Инвентарь", "Inventory") };
		picked = delegate(int index)
		{
			if (index == 7)
			{
				OpenStickers();
			}
			else if (index == 8) { if (showsMine()) IamgriBetter.History.InventoryShop.OpenClubInventory(); else original(0); }
			else
			{
				original(index);
			}
		};
	}

	private static void Built()
	{
		Inject();
	}

	private static void Ticked(GameObject ____root, GameObject[] ____tabRoots)
	{
		try
		{
			GameObject gameObject = ____root;
			if (gameObject == null || !gameObject.activeInHierarchy)
			{
				if (showing)
				{
					CloseStickers();
				}
				return;
			}
			if (root == null || root.Pointer != gameObject.Pointer)
			{
				Inject();
			}
			if (Time.unscaledTime>=nextOwnershipCheck){
				nextOwnershipCheck=Time.unscaledTime+.2f;
				bool mine=showsMine();
				if(kitObject!=null && kitObject.activeSelf!=mine)kitObject.SetActive(mine);
			}
			if (!showing || !(stickerOverlay != null) || !stickerOverlay.activeSelf)
			{
				return;
			}
			GameObject[] array = ____tabRoots ?? Array.Empty<GameObject>();
			foreach (GameObject gameObject3 in array)
			{
				if (gameObject3 != null && gameObject3.activeSelf)
				{
					gameObject3.SetActive(value: false);
				}
			}
			object obj = Static("_tabs");
			if (obj != null && (int)Field(obj, "Sel") != 7)
			{
				selectTab.Invoke(null, new object[2] { obj, 7 });
			}
			if (section != null && section.gameObject.activeInHierarchy && section.IsStale && StickerArt.Generation != lastStickerBuildGeneration)
			{
				Plugin.Instance.Log.LogInfo("[UpdateFeatures][Sticker] native artwork released while away; close stale tab until next click");
				CloseStickers();
			}
			else if (Time.unscaledTime >= nextQueueLog)
			{
				QueueState("after open");
				nextQueueLog = float.MaxValue;
			}
		}
		catch (Exception e)
		{
			Warn(e);
		}
	}

	private static void Inject()
	{
		root = Static<GameObject>("_root");
		if (!(root == null))
		{
			showing = false;
			stickerOverlay = null;
			section = null;
			lastStickerBuildGeneration = -1;
			float num = (float)Static("_w");
			object obj = Static("_tabs");
			if (obj != null)
			{
				placeTabs.Invoke(null, new object[5]
				{
					obj,
					0f,
					420f,
					num - 210f,
					38f
				});
			}
			kitButton = newButton.Invoke(null, new object[5]
			{
				root.transform,
				"NativeKitEditor",
				Local("Редактор формы", "Kit editor"),
				false,
				new Action(OpenKit)
			});
			placeButton.Invoke(null, new object[5]
			{
				kitButton,
				num - 190f,
				420f,
				180f,
				38f
			});
			kitObject=Go(kitButton);
			nextOwnershipCheck=0;
			Plugin.Instance.Log.LogInfo("[UpdateFeatures] EMSkin sticker tab and kit action installed");
		}
	}

	private static OrganizationWindow? CurrentOrg()
	{
		return Static<OrganizationWindow>("_org");
	}

	private static void OpenKit()
	{
		try
		{
			OrganizationWindow organizationWindow = CurrentOrg();
			if (!(organizationWindow == null) && organizationWindow._team != null && showsMine())
			{
				organizationWindow.OpenKitEditor();
				Plugin.Instance.Log.LogInfo("[UpdateFeatures] Native OrganizationWindow.OpenKitEditor invoked");
			}
		}
		catch (Exception e)
		{
			Warn(e);
		}
	}

	private static void OpenStickers()
	{
		try
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			OrganizationWindow organizationWindow = CurrentOrg();
			if (organizationWindow?._team == null || root == null)
			{
				return;
			}
			if (showing)
			{
				CloseStickers();
				return;
			}
			StickerProfile.Start();
			GameObject transferHistoryGo = organizationWindow._transferHistoryGo;
			RectTransform transferHistoryHolder = organizationWindow._transferHistoryHolder;
			GameObject noTransfers = organizationWindow._noTransfers;
			TMP_Text noTransfersLabel = organizationWindow._noTransfersLabel;
			if (transferHistoryGo == null || transferHistoryHolder == null || noTransfers == null || noTransfersLabel == null)
			{
				throw new InvalidOperationException("Native transfer-section template unavailable");
			}
			Type type = club.Assembly.GetType("UiKit", throwOnError: true);
			MethodInfo methodInfo = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Single((MethodInfo m) => m.Name == "NewUI" && m.GetParameters().Length == 3);
			if ((object)stickerOverlay == null)
			{
				stickerOverlay = (GameObject)methodInfo.Invoke(null, new object[3] { "NativeStickersBridge", root.transform, false });
			}
			long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
			RectTransform component = stickerOverlay.GetComponent<RectTransform>();
			MethodInfo methodInfo2 = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Single((MethodInfo m) => m.Name == "Place" && m.GetParameters().Length == 5);
			methodInfo2.Invoke(null, new object[5]
			{
				component,
				0f,
				470f,
				(float)Static("_w"),
				(float)Static("_h") - 470f
			});
			if ((object)section == null)
			{
				section = OrganizationStickersSection.Create(transferHistoryGo, transferHistoryHolder, noTransfers, noTransfersLabel);
			}
			long num = stopwatch.ElapsedMilliseconds - elapsedMilliseconds;
			if (section == null)
			{
				throw new InvalidOperationException("Native sticker section creation returned null");
			}
			section.transform.SetParent(stickerOverlay.transform, worldPositionStays: false);
			RectTransform component2 = section.GetComponent<RectTransform>();
			if (component2 != null)
			{
				methodInfo2.Invoke(null, new object[5]
				{
					component2,
					0f,
					0f,
					(float)Static("_w"),
					(float)Static("_h") - 470f
				});
			}
			previousTab = (int)Static("_tab");
			showing = true;
			stickerOverlay.SetActive(value: true);
			section.gameObject.SetActive(value: true);
			Plugin.Instance.Log.LogInfo("[UpdateFeatures][Sticker] before Build generation=" + StickerArt.Generation + " stale=" + section.IsStale + " active=" + section.gameObject.activeInHierarchy);
			BuildStickers(organizationWindow._team);
			long num2 = stopwatch.ElapsedMilliseconds - elapsedMilliseconds - num;
			lastStickerBuildGeneration = StickerArt.Generation;
			nextQueueLog = Time.unscaledTime + 2f;
			QueueState("after Build");
			stickerOverlay.transform.SetAsLastSibling();
			GameObject[] array = Static("_tabRoots") as GameObject[] ?? Array.Empty<GameObject>();
			foreach (GameObject gameObject in array)
			{
				if (gameObject != null)
				{
					gameObject.SetActive(value: false);
				}
			}
			Plugin.Instance.Log.LogInfo("[UpdateFeatures] Native sticker section opened for " + organizationWindow._team.Id + "; payouts=" + (organizationWindow._team.StickerPayouts?.Count ?? 0));
			Plugin.Instance.Log.LogInfo("[UpdateFeatures][StickerPerf] Team=" + organizationWindow._team.Id + " Shell=" + elapsedMilliseconds + "ms Create=" + num + "ms Build=" + num2 + "ms Total=" + stopwatch.ElapsedMilliseconds + "ms");
			StickerProfile.Report(organizationWindow._team.Id);
		}
		catch (Exception e)
		{
			StickerProfile.Report("failed");
			Warn(e);
			CloseStickers();
		}
	}

	private static void BuildStickers(DataTeam team)
	{
		// Keep native wrappers rooted throughout sorting and UI creation. Avoid
		// the native Build routine, while retaining its full Card/Cell/zoom UI.
		var payouts = new List<StickerPayout>();
		var source = team.StickerPayouts;
		if (source != null)
			for (int i = 0; i < source.Count; i++)
			{
				var payout = source[i];
				if (payout != null) payouts.Add(payout);
			}
		payouts.Sort((left, right) => right.PaidDate.Ticks.CompareTo(left.PaidDate.Ticks));
		section.ClearRows();
		section._empty.SetActive(payouts.Count == 0);
		if (payouts.Count == 0)
		{
			section._emptyLabel.text = Local("У клуба пока нет наклеек", "This club has no stickers yet");
			section._builtGeneration = StickerArt.Generation;
			return;
		}
		long total = 0;
		foreach (var payout in payouts) total += payout.Earned;
		section.SummaryStrip(total, payouts.Count);
		var text = CreatorDataEmails.Emails;
		var culture = Il2CppSystem.Globalization.CultureInfo.CurrentCulture;
		string caption = string.IsNullOrEmpty(team.Nick) ? team.Name : team.Nick;
		foreach (var payout in payouts)
			section.Card(payout, text, caption, culture);
		section._builtGeneration = StickerArt.Generation;
		GC.KeepAlive(payouts);
		GC.KeepAlive(source);
		GC.KeepAlive(team);
	}

	private static void Selecting()
	{
		if (showing)
		{
			CloseStickers();
		}
	}

	private static void CloseStickers()
	{
		showing = false;
		if (stickerOverlay != null)
		{
			stickerOverlay.SetActive(value: false);
		}
		if (Static("_tabRoots") is GameObject[] array && previousTab >= 0 && previousTab < array.Length && array[previousTab] != null)
		{
			array[previousTab].SetActive(value: true);
		}
	}

	private static void Cleanup()
	{
		if (stickerOverlay != null) UnityEngine.Object.Destroy(stickerOverlay);
		showing = false;
		root = null;
		section = null;
		stickerOverlay = null;
		lastStickerBuildGeneration = -1;
		kitButton = null;
		kitObject = null;
	}

	private static void QueueState(string at)
	{
		StickerBakeQueue runner = StickerBakeQueue._runner;
		Plugin.Instance.Log.LogInfo("[UpdateFeatures][Sticker] " + at + " generation=" + StickerArt.Generation + " stale=" + section?.IsStale + " built=" + section?._builtGeneration + " waiting=" + StickerBakeQueue.Waiting?.Count + " runner=" + ((runner == null) ? "null" : (runner.enabled + "/" + runner.gameObject.activeInHierarchy)) + " cache=" + StickerArt.Cache?.Count);
	}

	private static void Warn(Exception e)
	{
		if (errors++ < 20)
		{
			Plugin.Instance.Log.LogError("[UpdateFeatures] " + e);
		}
	}
}



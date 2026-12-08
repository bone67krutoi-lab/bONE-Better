using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IamgriGrandSlam;

internal static class NavigationDiagnostics
{
	private static EmSkinUi? ui;

	private static float next;

	internal static void Install(EmSkinUi bridge, Harmony harmony)
	{
		ui = bridge;
        if(!Plugin.Verbose.Value)return;
		harmony.Patch(AccessTools.Method(bridge.Type("Sidebar"), "Pick"), new HarmonyMethod(typeof(NavigationDiagnostics), "Pick"));
		harmony.Patch(AccessTools.Method(typeof(MainWindows), "SwitchWindows", new Type[1] { typeof(string) }), new HarmonyMethod(typeof(NavigationDiagnostics), "Navigate"), new HarmonyMethod(typeof(NavigationDiagnostics), "Navigated"), null, new HarmonyMethod(typeof(NavigationDiagnostics), "NavigationError"), null);
		harmony.Patch(AccessTools.Method(typeof(MainWindows), "Show"), new HarmonyMethod(typeof(NavigationDiagnostics), "Show"));
		harmony.Patch(AccessTools.Method(typeof(MainWindows), "Leave"), new HarmonyMethod(typeof(NavigationDiagnostics), "Leave"));
		harmony.Patch(AccessTools.Method(typeof(Button), "OnPointerClick"), new HarmonyMethod(typeof(NavigationDiagnostics), "PointerClick"));
	}

	internal static void Log(string value)
	{
		Plugin.Instance.Log.LogInfo("[GrandSlam] " + value);
	}

	private static bool Interested(string key)
	{
		if (!(key == "emgrandslam") && !(key == "inbox"))
		{
			return key == "home";
		}
		return true;
	}

	internal static string PathOf(Transform? t)
	{
		if (t == null)
		{
			return "<null>";
		}
		System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>();
		Transform transform = t;
		while (transform != null)
		{
			list.Add(transform.name);
			transform = transform.parent;
		}
		list.Reverse();
		return string.Join("/", list);
	}

	private static void Pick(object __0)
	{
		string text = EmSkinUi.Field<string>(__0, "Key");
		if (Interested(text))
		{
			Log("Sidebar.Pick key=" + text + ", Locked=" + EmSkinUi.Field(__0, "Locked"));
			Dump(text);
		}
	}

	private static void PointerClick(Button __instance, PointerEventData eventData)
	{
		GameObject gameObject = __instance.gameObject;
		if (!(gameObject.name != "Nav-emgrandslam") || !(gameObject.name != "Nav-inbox") || !(gameObject.name != "Nav-home"))
		{
			Log("Menu button clicked: " + PathOf(gameObject.transform));
			Delegate @delegate = (ui?.Static("UiClicks", "_click") as IDictionary)?[__instance.Pointer] as Delegate;
			Log("Button.onClick persistent=" + __instance.onClick.GetPersistentEventCount() + ", EMSkin runtime callback=" + (((object)@delegate == null) ? "<missing>" : (@delegate.Method.DeclaringType?.FullName + "." + @delegate.Method.Name)));
			object obj = __instance.onClick.GetType().GetProperty("m_Calls", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(__instance.onClick);
			object obj2 = obj?.GetType().GetProperty("m_RuntimeCalls", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			Log("UnityEvent runtime listener count=" + ((obj2?.GetType().GetProperty("Count")?.GetValue(obj2))?.ToString() ?? "unavailable") + "; native handlers are stored in UiClicks._click.");
		}
	}

	private static void Navigate(MainWindows __instance, string __0)
	{
		if (Interested(__0))
		{
			Log("Navigation requested: " + __0 + "; Previous page = " + __instance._currentWindowName);
			Dump(__0);
		}
	}

	private static void Navigated(MainWindows __instance, string __0)
	{
		if (Interested(__0))
		{
			Log("Navigation returned: requested=" + __0 + ", current=" + __instance._currentWindowName + ", Page instance = " + (__instance._currentWindow?.Pointer.ToString() ?? "<null>"));
			Dump(__0);
		}
	}

	private static Exception? NavigationError(string __0, Exception? __exception)
	{
		if (Interested(__0) && __exception != null)
		{
			Plugin.Instance.Log.LogError("[GrandSlam] Navigation exception: " + __exception);
		}
		return __exception;
	}

	private static void Show(Windows __0)
	{
		Log("MainWindows.Show activating page: " + PathOf(__0?.transform));
	}

	private static void Leave(Windows __0)
	{
		Log("MainWindows.Leave previous page: " + PathOf(__0?.transform));
	}

	internal static void Dump(string key)
	{
		MainWindows instance = MainWindows.Instance;
		if (instance == null)
		{
			Log("Navigation manager = <null>");
			return;
		}
		Il2CppSystem.Collections.Generic.Dictionary<string, Windows> windows = instance._windows;
		Windows value = null;
		bool flag = windows?.TryGetValue(key, out value) ?? false;
		Log("Registry key=" + key + ", registered=" + flag + ", count=" + (windows?.Count ?? 0));
		Transform transform = instance.transform.Find("Windows/EMGrandSlamPage");
		Log("Page instance = " + (value?.Pointer.ToString() ?? "<not registered>") + "; Content root = " + PathOf(transform) + "; Page active = " + (transform != null && transform.gameObject.activeInHierarchy));
		if (transform != null)
		{
			Log("Content parent active=" + transform.parent.gameObject.activeInHierarchy + ", sibling=" + transform.GetSiblingIndex() + ", rect=" + transform.GetComponent<RectTransform>().rect.ToString());
		}
		Windows inbox = instance._inbox;
		if (inbox != null)
		{
			Log("Mail path=" + PathOf(inbox.transform) + ", parent=" + PathOf(inbox.transform.parent) + ", canvas=" + (inbox.GetComponentInParent<Canvas>()?.name ?? "<null>") + ", sibling=" + inbox.transform.GetSiblingIndex() + ", rect=" + inbox.GetComponent<RectTransform>().rect.ToString() + ", active=" + inbox.gameObject.activeInHierarchy);
		}
	}

	internal static void Tick()
	{
		if (Plugin.Verbose.Value && !(Time.unscaledTime < next) && !(MainWindows.Instance == null))
		{
			next = Time.unscaledTime + 15f;
			if (!string.IsNullOrWhiteSpace(SlotController.CurrentSlot))
			{
				Dump("emgrandslam");
			}
		}
	}
}

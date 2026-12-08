using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriUpdateFeatures;

internal static class JerseyPreview
{
	private static IntPtr editor;

	private static bool positioned;

	private static int attempts;

	private static GameObject? hiddenStudio;

	private static Transform? studioParent;

	private static bool studioWasActive;

	private static RawImage? pageBackground;

	private static Color pageBackgroundColor;

	private static bool pageBackgroundEnabled;

	internal static void Attach(Harmony harmony)
	{
		harmony.Patch(AccessTools.Method(typeof(KitEditorWindow), "OnEnable"), null, new HarmonyMethod(typeof(JerseyPreview), "Opened"));
		harmony.Patch(AccessTools.Method(typeof(KitEditorWindow), "LateUpdate"), null, new HarmonyMethod(typeof(JerseyPreview), "Tick"));
		harmony.Patch(AccessTools.Method(typeof(KitEditorWindow), "OnDisable"), null, new HarmonyMethod(typeof(JerseyPreview), "Closed"));
		harmony.Patch(AccessTools.Method(typeof(KitEditorWindow), "OnDestroy"), new HarmonyMethod(typeof(JerseyPreview), "Closed"));
	}

	private static void Opened(KitEditorWindow __instance)
	{
		Closed();
		editor = __instance.Pointer;
		positioned = false;
		attempts = 0;
		hiddenStudio = null;
		studioParent = null;
	}

	internal static void Closed()
	{
		RestorePageBackground();
		if (hiddenStudio != null)
		{
			hiddenStudio.transform.SetParent(studioParent, worldPositionStays: true);
			hiddenStudio.SetActive(studioWasActive);
		}
		hiddenStudio = null;
		studioParent = null;
		positioned = false;
		attempts = 0;
	}

	internal static void RestorePageBackground()
	{
		if (pageBackground != null)
		{
			pageBackground.color = pageBackgroundColor;
			pageBackground.enabled = pageBackgroundEnabled;
			Plugin.Instance.Log.LogInfo("[UpdateFeatures][Jersey3D] EMSkin EMPageBg restored");
		}
		pageBackground = null;
	}

	private static void ExposeNativePreview()
	{
		if (!(pageBackground != null))
		{
			RawImage rawImage = MainWindows.Instance?.transform.Find("EMPageBg")?.GetComponent<RawImage>();
			if (!(rawImage == null) && rawImage.gameObject.activeInHierarchy)
			{
				pageBackground = rawImage;
				pageBackgroundColor = rawImage.color;
				pageBackgroundEnabled = rawImage.enabled;
				rawImage.enabled = false;
				Plugin.Instance.Log.LogInfo("[UpdateFeatures][Jersey3D] EMSkin EMPageBg graphic hidden for native preview");
			}
		}
	}

	private static void Tick(KitEditorWindow __instance)
	{
		if (editor != __instance.Pointer)
		{
			editor = __instance.Pointer;
			positioned = false;
		}
		if (positioned)
		{
			return;
		}
		try
		{
			ShirtController shirt = __instance._shirt;
			GameObject gameObject = shirt?.shirtGo;
			RectTransform shirtAnchor = __instance._shirtAnchor;
			if (!(shirt == null) && !(gameObject == null) && !(shirtAnchor == null) && !(shirt._kitTexture == null))
			{
				GameObject gameObject2 = gameObject.transform.parent?.gameObject;
				shirt.UpdatePosition(visible: true, shirtAnchor, updateX: true, updateY: true, faceFront: true);
				if (gameObject2 != null && !gameObject2.activeInHierarchy)
				{
					hiddenStudio = gameObject2;
					studioParent = gameObject2.transform.parent;
					studioWasActive = gameObject2.activeSelf;
					gameObject2.transform.SetParent(null, worldPositionStays: true);
					gameObject2.SetActive(value: true);
				}
				ExposeNativePreview();
				positioned = gameObject.activeInHierarchy;
				if (attempts++ < 4)
				{
					Plugin.Instance.Log.LogInfo("[UpdateFeatures][Jersey3D] Native UpdatePosition -> self=" + gameObject.activeSelf + " hierarchy=" + gameObject.activeInHierarchy + " studio=" + gameObject2?.name + "/" + gameObject2?.activeInHierarchy);
				}
			}
		}
		catch (Exception ex)
		{
			positioned = true;
			Plugin.Instance.Log.LogError("[UpdateFeatures][Jersey3D] Native positioning failed: " + ex);
		}
	}
}

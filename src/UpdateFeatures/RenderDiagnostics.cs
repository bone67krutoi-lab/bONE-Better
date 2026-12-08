using System;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriUpdateFeatures;

internal static class RenderDiagnostics
{
	private static int kitLogs;

	private static int stickerLogs;

	private static int loggedGeneration = -1;

	private static bool logoLogged;

	private static bool faceLogged;

	private static bool layersLogged;

	internal static void Attach(Harmony harmony)
	{
		harmony.Patch(AccessTools.Method(typeof(KitEditorWindow), "BuildStage"), null, new HarmonyMethod(typeof(RenderDiagnostics), "KitStage"));
		harmony.Patch(AccessTools.Method(typeof(KitEditorWindow), "LateUpdate"), null, new HarmonyMethod(typeof(RenderDiagnostics), "KitFrame"));
		harmony.Patch(AccessTools.Method(typeof(StickerView), "Apply"), null, new HarmonyMethod(typeof(RenderDiagnostics), "StickerApplied"));
		harmony.Patch(AccessTools.Method(typeof(OrganizationStickersSection), "OnEnable"), null, new HarmonyMethod(typeof(RenderDiagnostics), "StickerSectionEnabled"));
		harmony.Patch(AccessTools.Method(typeof(OrganizationStickersSection), "OnDisable"), null, new HarmonyMethod(typeof(RenderDiagnostics), "StickerSectionDisabled"));
	}

	private static void KitStage(KitEditorWindow __instance)
	{
		Kit(__instance, "BuildStage");
	}

	private static void KitFrame(KitEditorWindow __instance)
	{
		if (kitLogs < 8)
		{
			Kit(__instance, "LateUpdate");
		}
	}

	private static void Kit(KitEditorWindow editor, string at)
	{
		if (kitLogs++ >= 8)
		{
			return;
		}
		try
		{
			ShirtController shirt = editor._shirt;
			GameObject gameObject = shirt?.shirtGo;
			Camera camera = shirt?.mainCamera;
			Renderer renderer = gameObject?.GetComponentInChildren<Renderer>(includeInactive: true);
			Vector3 vector = ((renderer == null || camera == null) ? Vector3.zero : camera.WorldToScreenPoint(renderer.bounds.center));
			Canvas canvas = editor._shirtAnchor?.GetComponentInParent<Canvas>();
			ManualLogSource log = Plugin.Instance.Log;
			string[] obj = new string[44]
			{
				"[UpdateFeatures][Jersey3D] ",
				at,
				" editor=",
				editor.gameObject.name,
				" shirt=",
				(shirt == null) ? "null" : shirt.gameObject.name,
				" model=",
				(gameObject == null) ? "null" : gameObject.name,
				" self=",
				(gameObject == null) ? "null" : gameObject.activeSelf.ToString(),
				" active=",
				(gameObject == null) ? "null" : gameObject.activeInHierarchy.ToString(),
				" parent=",
				(gameObject?.transform.parent == null) ? "null" : (gameObject.transform.parent.name + "/" + gameObject.transform.parent.gameObject.activeInHierarchy),
				" renderer=",
				(renderer == null) ? "null" : (renderer.name + "/" + renderer.enabled),
				" camera=",
				(camera == null) ? "null" : (camera.name + "/" + camera.enabled),
				" cameraActive=",
				(camera == null) ? "null" : camera.gameObject.activeInHierarchy.ToString(),
				" cameraDepth=",
				(camera == null) ? "null" : camera.depth.ToString(),
				" cameraRect=",
				(camera == null) ? "null" : camera.pixelRect.ToString(),
				" display=",
				(camera == null) ? "null" : camera.targetDisplay.ToString(),
				" culling=",
				(camera == null || renderer == null) ? "unknown" : ((camera.cullingMask & (1 << renderer.gameObject.layer)) != 0).ToString(),
				" material=",
				(renderer == null) ? "null" : (renderer.sharedMaterial?.name + "/" + renderer.sharedMaterial?.shader?.name),
				" modelLayer=",
				(renderer == null) ? "null" : renderer.gameObject.layer.ToString(),
				" screen=",
				null,
				null,
				null,
				null,
				null,
				null,
				null,
				null,
				null,
				null,
				null
			};
			Vector3 vector2 = vector;
			obj[33] = vector2.ToString();
			obj[34] = " bounds=";
			obj[35] = ((renderer == null) ? "null" : renderer.bounds.size.ToString());
			obj[36] = " canvas=";
			obj[37] = ((canvas == null) ? "null" : (canvas.renderMode.ToString() + "/" + canvas.sortingOrder));
			obj[38] = " target=";
			obj[39] = ((camera?.targetTexture == null) ? "null" : camera.targetTexture.name);
			obj[40] = " anchor=";
			obj[41] = ((editor._shirtAnchor == null) ? "null" : editor._shirtAnchor.name);
			obj[42] = " kitTexture=";
			obj[43] = ((shirt?._kitTexture == null) ? "null" : shirt._kitTexture.name);
			log.LogInfo(string.Concat(obj));
			if (!layersLogged && gameObject != null && gameObject.activeInHierarchy)
			{
				layersLogged = true;
				CoveringGraphics(vector);
			}
		}
		catch (Exception ex)
		{
			Plugin.Instance.Log.LogWarning("[UpdateFeatures][Jersey3D] Diagnostic failed: " + ex.Message);
		}
	}

	private static void CoveringGraphics(Vector3 screen)
	{
		try
		{
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			foreach (Graphic item in Resources.FindObjectsOfTypeAll<Graphic>())
			{
				if (item == null)
				{
					continue;
				}
				num++;
				if (!item.gameObject.activeInHierarchy || item.color.a < 0.05f)
				{
					continue;
				}
				num2++;
				Canvas componentInParent = item.GetComponentInParent<Canvas>();
				if (componentInParent == null)
				{
					continue;
				}
				bool flag = RectTransformUtility.RectangleContainsScreenPoint(item.rectTransform, new Vector2(screen.x, screen.y), null);
				if (flag)
				{
					num3++;
				}
				if (flag || !(item.rectTransform.rect.width < 600f))
				{
					Plugin.Instance.Log.LogInfo("[UpdateFeatures][Jersey3D] covering graphic=" + item.gameObject.name + " parent=" + item.transform.parent?.name + " type=" + item.GetType().Name + " alpha=" + item.color.a + " hit=" + flag + " canvas=" + componentInParent.name + "/" + componentInParent.renderMode.ToString() + "/" + componentInParent.sortingOrder + " size=" + item.rectTransform.rect.size.ToString() + " pos=" + item.rectTransform.position.ToString());
					if (++num4 >= 32)
					{
						break;
					}
				}
			}
			Plugin.Instance.Log.LogInfo("[UpdateFeatures][Jersey3D] graphics total=" + num + " active=" + num2 + " hits=" + num3);
		}
		catch (Exception ex)
		{
			Plugin.Instance.Log.LogWarning("[UpdateFeatures][Jersey3D] Graphic scan failed: " + ex.Message);
		}
	}

	private static void StickerApplied(StickerView __instance, StickerArt.Set art, StickerRarity rarity)
	{
		if (loggedGeneration != StickerArt.Generation)
		{
			loggedGeneration = StickerArt.Generation;
			stickerLogs = 0;
			faceLogged = false;
		}
		if (stickerLogs++ >= 8)
		{
			return;
		}
		try
		{
			Sprite sprite = art?.Face;
			PerspectiveImage turnedFace = __instance._turnedFace;
			Sprite sprite2 = turnedFace?.sprite;
			Image sticker = __instance._sticker;
			Sprite sprite3 = sticker?.sprite;
			Material rendered = __instance._rendered;
			if (!logoLogged && !string.IsNullOrEmpty(__instance._teamId))
			{
				logoLogged = true;
				Sprite sprite4 = StickerArt.ResolveLogoSprite(__instance._teamId);
				GameObject loaderHost = StickerArt._loaderHost;
				Image loaderImage = StickerArt._loaderImage;
				Plugin.Instance.Log.LogInfo("[UpdateFeatures][Sticker] resolved logo team=" + __instance._teamId + " sprite=" + ((sprite4 == null) ? "null" : (sprite4.name + "/" + sprite4.texture?.name + "/" + sprite4.rect.ToString() + "/readable=" + sprite4.texture?.isReadable)) + " loaderHost=" + ((loaderHost == null) ? "null" : (loaderHost.name + "/" + loaderHost.activeInHierarchy)) + " loaderImage=" + ((loaderImage == null) ? "null" : (loaderImage.name + "/" + loaderImage.enabled + "/" + loaderImage.sprite?.name)) + " holders=" + StickerArt.Holders?.Count + " cache=" + StickerArt.Cache?.Count + " logoPixels=" + Pixels(sprite4?.texture));
			}
			if (!faceLogged && sprite != null)
			{
				faceLogged = true;
				Plugin.Instance.Log.LogInfo("[UpdateFeatures][Sticker] facePixels=" + ReadbackPixels(sprite.texture));
			}
			Plugin.Instance.Log.LogInfo("[UpdateFeatures][Sticker] team=" + __instance._teamId + " nick=" + __instance._nick + " variant=" + rarity.ToString() + " face=" + ((sprite == null) ? "null" : (sprite.name + "/" + sprite.texture?.name)) + " view=" + ((sprite2 == null) ? "null" : (sprite2.name + "/" + sprite2.texture?.name)) + " flat=" + ((sprite3 == null) ? "null" : (sprite3.name + "/" + sprite3.texture?.name)) + " flatEnabled=" + ((sticker == null) ? "null" : sticker.enabled.ToString()) + " faceEnabled=" + ((turnedFace == null) ? "null" : turnedFace.enabled.ToString()) + " flatMaterial=" + ((sticker?.material == null) ? "null" : sticker.material.name) + " material=" + ((rendered == null) ? "null" : rendered.name) + " shader=" + ((rendered?.shader == null) ? "null" : rendered.shader.name) + " pending=" + __instance._pending);
		}
		catch (Exception ex)
		{
			Plugin.Instance.Log.LogWarning("[UpdateFeatures][Sticker] Diagnostic failed: " + ex.Message);
		}
	}

	private static string ReadbackPixels(Texture? texture)
	{
		if (texture == null)
		{
			return "null";
		}
		RenderTexture renderTexture = null;
		Texture2D texture2D = null;
		RenderTexture active = RenderTexture.active;
		try
		{
			renderTexture = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32);
			Graphics.Blit(texture, renderTexture);
			RenderTexture.active = renderTexture;
			texture2D = new Texture2D(16, 16, TextureFormat.RGBA32, mipChain: false);
			texture2D.ReadPixels(new Rect(0f, 0f, 16f, 16f), 0, 0);
			texture2D.Apply();
			return Pixels(texture2D);
		}
		catch (Exception ex)
		{
			return "error:" + ex.Message;
		}
		finally
		{
			RenderTexture.active = active;
			if (texture2D != null)
			{
				UnityEngine.Object.Destroy(texture2D);
			}
			if (renderTexture != null)
			{
				RenderTexture.ReleaseTemporary(renderTexture);
			}
		}
	}

	private static string Pixels(Texture2D? texture)
	{
		if (texture == null)
		{
			return "null";
		}
		if (!texture.isReadable)
		{
			return "unreadable";
		}
		try
		{
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < 16; i++)
			{
				for (int j = 0; j < 16; j++)
				{
					Color pixel = texture.GetPixel(j * texture.width / 16, i * texture.height / 16);
					if (pixel.a > 0.1f)
					{
						num++;
					}
					if (pixel.a > 0.1f && (pixel.r < 0.85f || pixel.g < 0.85f || pixel.b < 0.85f))
					{
						num2++;
					}
				}
			}
			return texture.width + "x" + texture.height + " visible=" + num + " ink=" + num2;
		}
		catch (Exception ex)
		{
			return "error:" + ex.Message;
		}
	}

	private static void StickerSectionEnabled(OrganizationStickersSection __instance)
	{
		Section("OnEnable", __instance);
	}

	private static void StickerSectionDisabled(OrganizationStickersSection __instance)
	{
		Section("OnDisable", __instance);
	}

	private static void Section(string at, OrganizationStickersSection section)
	{
		try
		{
			Plugin.Instance.Log.LogInfo("[UpdateFeatures][Sticker] " + at + " section=" + section.gameObject.name + " hierarchy=" + section.gameObject.activeInHierarchy + " generation=" + StickerArt.Generation + " stale=" + section.IsStale);
		}
		catch (Exception ex)
		{
			Plugin.Instance.Log.LogWarning("[UpdateFeatures][Sticker] Section diagnostic failed: " + ex.Message);
		}
	}
}

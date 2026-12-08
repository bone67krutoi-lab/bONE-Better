using System;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IamgriUpdateFeatures;
public sealed class Plugin : IamgriBetter.Module
{
	internal static Plugin Instance;


	private readonly Harmony harmony = new Harmony("local.iamgri.updatefeatures");

	private Assembly? core;

	private float next;

	public override void Load()
	{
		Instance = this;
		base.Log.LogInfo("[UpdateFeatures] Addon loaded. Native kit and sticker systems remain authoritative.");
	}

	public override bool Unload()
	{
		JerseyPreview.Closed();
		harmony.UnpatchSelf();
		return true;
	}

	internal void Poll()
	{
		if (Time.unscaledTime < next)
		{
			return;
		}
		next = Time.unscaledTime + 0.5f;
		try
		{
			Assembly assembly = ActiveCore();
			if (!(assembly == null) && !(assembly == core))
			{
				harmony.UnpatchSelf();
				
				JerseyPreview.Closed();
				Bridge.Attach(assembly, harmony);
                core = assembly;
				base.Log.LogInfo("[UpdateFeatures] Attached to EMSkinCore generation " + assembly.FullName);
			}
		}
		catch (Exception ex)
		{
			base.Log.LogError("[UpdateFeatures] Attach: " + ex);
			next = Time.unscaledTime + 5f;
		}
	}


	private static Assembly? ActiveCore() => IamgriBetter.BetterPlugin.ActiveCore();
}

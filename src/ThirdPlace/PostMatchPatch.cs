using System;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine.UI;

namespace IamgriThirdPlace;

public static class PostMatchPatch
{
	private static Type _pmType;

	private static FieldInfo _cupSpriteField;

	private static FieldInfo _cupField;

	private static FieldInfo _stageField;

	private static FieldInfo _stageTxtField;

	private static FieldInfo _givenField;

	public static void Init(Type pmType)
	{
		_pmType = pmType;
		if (!(pmType == null))
		{
			_cupSpriteField = AccessTools.Field(pmType, "_cupSprite");
			_cupField = AccessTools.Field(pmType, "_cup");
			_stageField = AccessTools.Field(pmType, "_stage");
			_stageTxtField = AccessTools.Field(pmType, "_stageTxt");
			_givenField = AccessTools.Field(pmType, "_given");
		}
	}

	public static void Load_Postfix(DataMatch m)
	{
		if (m != null && ThirdPlaceManager.IsDeciderMatch(m))
		{
			SuppressCup();
			UpdateStageText("3RD PLACE DECIDER");
		}
	}

	public static bool PlaceCup_Prefix()
	{
		object obj = _givenField?.GetValue(null);
		DataMatch dataMatch = (DataMatch)((obj is DataMatch) ? obj : null);
		if (dataMatch != null && ThirdPlaceManager.IsDeciderMatch(dataMatch))
		{
			SuppressCup();
			UpdateStageText("3RD PLACE DECIDER");
			return false;
		}
		return true;
	}

	public static bool StageName_Prefix(TypeMatch t, ref string __result)
	{
		object obj = _givenField?.GetValue(null);
		DataMatch dataMatch = (DataMatch)((obj is DataMatch) ? obj : null);
		if (dataMatch != null && ThirdPlaceManager.IsDeciderMatch(dataMatch))
		{
			__result = "3rd Place Decider";
			return false;
		}
		return true;
	}

	private static void SuppressCup()
	{
		try
		{
			_cupSpriteField?.SetValue(null, null);
			object obj = _cupField?.GetValue(null);
			Image image = (Image)((obj is Image) ? obj : null);
			if (image != null && image.gameObject != null)
			{
				image.gameObject.SetActive(value: false);
			}
		}
		catch
		{
		}
	}

	private static void UpdateStageText(string text)
	{
		try
		{
			_stageField?.SetValue(null, text);
			object obj = _stageTxtField?.GetValue(null);
			TMP_Text tMP_Text = (TMP_Text)((obj is TMP_Text) ? obj : null);
			if (tMP_Text != null)
			{
				tMP_Text.text = text;
			}
		}
		catch
		{
		}
	}
}

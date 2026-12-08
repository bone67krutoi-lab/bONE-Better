using System;
using BepInEx.Configuration;

namespace IamgriThirdPlace;

public static class TournamentFilter
{
	public static ConfigEntry<bool> EnableESL;

	public static ConfigEntry<bool> EnableIEM;

	public static ConfigEntry<bool> EnablePGL;

	public static ConfigEntry<bool> EnableEWC;

	public static ConfigEntry<bool> EnableThunderpick;

	public static ConfigEntry<bool> EnableFissure;

	public static ConfigEntry<bool> EnablePerfectWorld;

	public static ConfigEntry<string> CustomKeywords;

	public static void InitConfig(ConfigFile config)
	{
		EnableESL = config.Bind("Tournaments", "EnableESL", defaultValue: true, "Enable 3rd place deciders for ESL Pro League");
		EnableIEM = config.Bind("Tournaments", "EnableIEM", defaultValue: true, "Enable 3rd place deciders for Intel Extreme Masters (IEM)");
		EnablePGL = config.Bind("Tournaments", "EnablePGL", defaultValue: true, "Enable 3rd place deciders for PGL tournaments & PGL Majors (Singapore)");
		EnableEWC = config.Bind("Tournaments", "EnableEWC", defaultValue: true, "Enable 3rd place deciders for Esports World Cup");
		EnableThunderpick = config.Bind("Tournaments", "EnableThunderpick", defaultValue: true, "Enable 3rd place deciders for Thunderpick World Championship");
		EnableFissure = config.Bind("Tournaments", "EnableFissure", defaultValue: true, "Enable 3rd place deciders for FISSURE Playground");
		EnablePerfectWorld = config.Bind("Tournaments", "EnablePerfectWorld", defaultValue: true, "Enable 3rd place deciders for CS Asia Championships / Perfect World");
		CustomKeywords = config.Bind("Tournaments", "CustomKeywords", "", "Additional comma-separated tournament name keywords");
	}

	public static bool IsEligible(DataTournament tournament)
	{
		if (tournament == null)
		{
			return false;
		}
		if (!IamgriGrandSlam.TournamentEligibility.Accepts((int)tournament.Tier, "", tournament.Name)) return false;
		string text = tournament.LogoKey ?? "";
		string text2 = tournament.Name ?? "";
		if (tournament.Tier == TournamentType.Major || text2.IndexOf("Major", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			if (EnablePGL.Value && text2.IndexOf("Singapore", StringComparison.OrdinalIgnoreCase) >= 0 && (text2.IndexOf("PGL", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("PGL", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				return true;
			}
			return false;
		}
		if (EnableESL.Value && (text.Equals("ESL Pro League", StringComparison.OrdinalIgnoreCase) || text2.IndexOf("ESL Pro League", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			return true;
		}
		if (EnableIEM.Value && (text.Equals("IEM", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("IEM ", StringComparison.OrdinalIgnoreCase) || text2.IndexOf("Intel Extreme Masters", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			return true;
		}
		if (EnablePGL.Value && (text.StartsWith("PGL", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("PGL ", StringComparison.OrdinalIgnoreCase) || (text2.IndexOf("Singapore", StringComparison.OrdinalIgnoreCase) >= 0 && text2.IndexOf("Major", StringComparison.OrdinalIgnoreCase) >= 0)))
		{
			return true;
		}
		if (EnableEWC.Value && (text.Equals("Esports World Cup", StringComparison.OrdinalIgnoreCase) || text2.IndexOf("Esports World Cup", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			return true;
		}
		if (EnableThunderpick.Value && (text.IndexOf("Thunderpick", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("Thunderpick", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			return true;
		}
		if (EnableFissure.Value && (text.IndexOf("FISSURE", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("FISSURE", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			return true;
		}
		if (EnablePerfectWorld.Value && (text.IndexOf("CS Asia Championships", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("CS Asia Championships", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Perfect World", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("Perfect World", StringComparison.OrdinalIgnoreCase) >= 0))
		{
			return true;
		}
		string value = CustomKeywords.Value;
		if (!string.IsNullOrEmpty(value))
		{
			string[] array = value.Split(new char[1] { ',' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array.Length; i++)
			{
				string value2 = array[i].Trim();
				if (!string.IsNullOrEmpty(value2) && text2.IndexOf(value2, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
			}
		}
		try
		{
			string tierRow = tournament.TierRow;
			if (!string.IsNullOrEmpty(tierRow) && tierRow.Contains("|3:") && tierRow.Contains("|4:"))
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}
}

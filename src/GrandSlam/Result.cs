using System;

namespace IamgriGrandSlam;

public sealed class Result
{
	public string Key { get; set; } = "";


	public string Slot { get; set; } = "";


	public string Name { get; set; } = "";


	public long Date { get; set; }

	public string Category { get; set; } = "Masters";


	public string Winner { get; set; } = "";


	public string WinnerName { get; set; } = "";


	public string Loser { get; set; } = "";


	public string LoserName { get; set; } = "";


	public string[] WinnerPlayers { get; set; } = Array.Empty<string>();


	public string[] LoserPlayers { get; set; } = Array.Empty<string>();

}

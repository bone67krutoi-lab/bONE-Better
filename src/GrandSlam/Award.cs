using System;

namespace IamgriGrandSlam;

public sealed class Award
{
	public string Key { get; set; } = "";


	public string Kind { get; set; } = "";


	public string Team { get; set; } = "";


	public string Name { get; set; } = "";


	public int Season { get; set; }

	public long Amount { get; set; }

	public string[] Players { get; set; } = Array.Empty<string>();


	public string[] CorePlayers { get; set; } = Array.Empty<string>();


	public string[] EventKeys { get; set; } = Array.Empty<string>();


	public string[] Events { get; set; } = Array.Empty<string>();


	public long Date { get; set; }
}

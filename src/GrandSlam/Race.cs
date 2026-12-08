using System;

namespace IamgriGrandSlam;

public sealed class Race
{
	public string Team = "";

	public string Name = "";

	public int Wins;

	public int Remaining;

	public int Masters;

	public int Championships;

	public string[] Events = Array.Empty<string>();

	public string[] EventKeys = Array.Empty<string>();
}

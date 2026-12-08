using System.Collections.Generic;

namespace IamgriGrandSlam;

public sealed class State
{
	public int Schema { get; set; } = 1;
    public int InitialRace { get; set; } = 1;
    public int HistoricalSeed { get; set; }


	public Rules Rules { get; set; } = new Rules();


	public List<Result> Results { get; set; } = new List<Result>();


	public List<GrandSlamAchievement> Achievements { get; set; } = new List<GrandSlamAchievement>();

}

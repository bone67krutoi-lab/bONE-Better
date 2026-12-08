using System;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private static float FaceitCombatStrength(Player player)
    {
        float ability = Math.Clamp(player.Rating, 1, 20);
        float reserve = Math.Max(0, Math.Clamp(player.Potential, 1, 20) - ability);
        // Mechanical pub skill can precede professional role/decision-making maturity.
        float youth = player.Age is >= 15 and <= 21 ? .75f : player.Age <= 23 && player.Age >= 15 ? .45f : 0;
        float talent = Math.Clamp((player.Potential - 14) / 3, 0, 1);
        float pubSkill = ability + reserve * youth * talent;
        // DbIndex checks the shipped player identity (including birth date).
        // Professional role ability is not on the same scale as public matchmaking.
        if (player.DatabasePlayer) pubSkill = Math.Max(pubSkill, 12 + ability * .25f);
        return Math.Clamp(pubSkill, 1, 20);
    }
    private static int TalentBaseline(Player player)
    {
        float skill = FaceitCombatStrength(player);
        // The game pool consists of aspiring/pro players, not the general public.
        // Calibrate that pool separately from the imported real account snapshots.
        return Math.Clamp((int)Math.Round(2001 + (skill - 9.5) * 250), 100, 4200);
    }
}

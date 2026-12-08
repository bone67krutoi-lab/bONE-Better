using System;
namespace IamgriGrandSlam;
internal static class TournamentEligibility
{
    internal static bool EligibleTier(int tier) => tier==0 || tier==2;
    internal static bool Accepts(int tier, string qualFor, string name)
    {
        return EligibleTier(tier) && string.IsNullOrEmpty(qualFor)
            && (name ?? "").IndexOf("qual", StringComparison.OrdinalIgnoreCase) < 0
            && (name ?? "").IndexOf("квал", StringComparison.OrdinalIgnoreCase) < 0;
    }
}

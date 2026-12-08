using System;
namespace IamgriBetter.History;
internal static class FaceitEloRules
{
    internal static int Change(bool won, double expected, double rating, double teamRating)
    {
        double quality = .6 * Math.Clamp((rating - 1) / .6, -1, 1) + .4 * Math.Clamp((rating - teamRating) / .4, -1, 1);
        double magnitude = 50 * (won ? 1 - expected : expected);
        magnitude *= won ? 1 + .35 * quality : 1 - .35 * quality;
        int amount = Math.Clamp((int)Math.Round(magnitude), 5, 50);
        return won ? amount : -amount;
    }
}

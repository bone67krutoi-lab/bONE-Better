using System;
namespace IamgriBetter.History;
internal static partial class FaceitScouting
{
    private static double FaceitActivityWeight(Player player, long day) =>
        player.TournamentUntil > 0 && day >= player.TournamentFrom && day <= player.TournamentUntil ? .7 : 1;

    private static int[] PickFaceitLobby(Player[] pool, int from, int span, long day, Random random)
    {
        var indices = new int[span];
        for (int i = 0; i < span; i++) indices[i] = from + i;
        for (int i = 0; i < 10; i++)
        {
            double sum = 0;
            for (int j = i; j < span; j++) sum += FaceitActivityWeight(pool[indices[j]], day);
            double draw = random.NextDouble() * sum;
            int chosen = span - 1;
            for (int j = i; j < span; j++)
            {
                draw -= FaceitActivityWeight(pool[indices[j]], day);
                if (draw < 0) { chosen = j; break; }
            }
            (indices[i], indices[chosen]) = (indices[chosen], indices[i]);
        }
        return indices;
    }
}

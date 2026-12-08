using System;
namespace IamgriClassicOdds;
internal static class OddsMath
{
    internal static string Display(float p,int side,bool percentages)
    {
        if(!float.IsFinite(p) || p<0 || p>1)return "–";
        int first=(int)Math.Round(100d*p,MidpointRounding.AwayFromZero);
        if(percentages)return (side==0?first:100-first)+"%";
        float probability=side==0?p:1f-p;
        return probability<=0?"∞":Math.Max(1.01,1d/(1.06*probability)).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',');
    }
    internal static int Percent(double probability) => (int)Math.Round(Math.Clamp(double.IsFinite(probability) ? probability : 0.5, 0.01, 0.99) * 100, MidpointRounding.AwayFromZero);
    internal static double Series(double mapChance, int bestOf)
    {
        if (!double.IsFinite(mapChance)) return 0.5;
        double p = Math.Clamp(mapChance, 0, 1);
        if (bestOf < 1 || bestOf > 9 || bestOf % 2 == 0) bestOf = 1;
        int need = bestOf / 2 + 1;
        double sum = 0;
        for (int wins = need; wins <= bestOf; wins++)
        {
            double choose = 1;
            for (int j = 1; j <= wins; j++) choose = choose * (bestOf - j + 1) / j;
            sum += choose * Math.Pow(p, wins) * Math.Pow(1-p, bestOf-wins);
        }
        return Math.Clamp(sum, 0.02, 0.98);
    }
}

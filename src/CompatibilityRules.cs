using System;
namespace IamgriBetter;
internal static class CompatibilityRules
{
    internal static (int third,int fourth) SplitThirdFourth(int third,int fourth)
    {
        if (third<0 || fourth<0) throw new ArgumentOutOfRangeException();
        if (third!=fourth) return (third,fourth);
        long total=(long)third+fourth;
        int winner=checked((int)(total*3/5));
        return (winner,checked((int)(total-winner)));
    }
}

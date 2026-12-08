using System;
using System.Collections.Generic;

namespace IamgriBetter.History;

// A holding period has a stable purchase and sale date. Looking up one player
// costs the same on the first day and ten seasons later, including after reload.
internal static class PersonalSkinHoldings
{
    private static uint Mix(uint value)
    {
        unchecked
        {
            value ^= value >> 16;
            value *= 0x7feb352d;
            value ^= value >> 15;
            value *= 0x846ca68b;
            return value ^ (value >> 16);
        }
    }

    internal static int LoadoutIndex(uint seed, int day, uint group, int count)
    {
        uint key = Mix(seed ^ group);
        int period = 5 + (int)(Mix(seed) % 40) + (int)(key % 12);
        int cycle = (day + (int)(Mix(key) % (uint)period)) / period;
        return (int)(Mix(key ^ Mix((uint)cycle)) % (uint)count);
    }

    internal static IEnumerable<int> At(uint playerSeed, int day, int catalogSize)
    {
        if (catalogSize <= 0) yield break;
        uint seed = Mix(playerSeed);
        int pace = 3 + (int)(seed % 33);
        int slots = 3 + (int)(Mix(seed + 1) % 8);
        for (int slot = 0; slot < slots; slot++)
        {
            uint key = Mix(unchecked(seed + 131u * (uint)(slot + 1)));
            int period = pace + (int)(key % (uint)pace);
            int shiftedDay = day + (int)(Mix(key) % (uint)period);
            uint purchase = Mix(key ^ Mix((uint)(shiftedDay / period)));
            // Keep one slot occupied. Other skins can be sold before the next purchase.
            if (slot != 0 && shiftedDay % period >= period - 1 - (int)(purchase % (uint)Math.Max(1, period / 3)))
                continue;
            yield return (int)(purchase % (uint)catalogSize);
        }
    }
}

using System;
using System.Linq;

namespace IamgriGrandSlam;

public static class PrizeSplit
{
	public static long[] Equal(long total, int count)
	{
		if (total < 0 || count <= 0)
		{
			throw new ArgumentOutOfRangeException();
		}
		return (from i in Enumerable.Range(0, count)
			select total / count + ((i < total % count) ? 1 : 0)).ToArray();
	}
}

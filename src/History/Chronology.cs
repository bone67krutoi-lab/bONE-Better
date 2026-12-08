using System;
using System.Collections.Generic;
using System.Linq;
namespace IamgriBetter.History;
internal static class Chronology
{
    internal static T[] NewestFirst<T>(IEnumerable<T> items,Func<T,DateTime> date) => items.OrderByDescending(date).ToArray();
}

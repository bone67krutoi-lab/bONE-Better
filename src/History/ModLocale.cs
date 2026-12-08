using System;
using System.Globalization;
using System.Reflection;

namespace IamgriBetter.History;

internal static class ModLocale
{
    internal static bool Russian
    {
        get
        {
            try
            {
                var core = BetterPlugin.ActiveCore();
                if (core != null)
                {
                    var tr = core.GetType("Tr", false);
                    if (tr?.GetProperty("Lang", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) is string lang &&
                        !string.IsNullOrEmpty(lang))
                        return string.Equals(lang, "RU", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
            }
            try
            {
                return string.Equals(CreatorDataEmails.Emails?.GetIl2CppType().Name, "EmailsDataBaseRU", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    internal static string Pick(string ru, string en) => Russian ? ru : en;

    internal static CultureInfo Culture => CultureInfo.GetCultureInfo(Russian ? "ru-RU" : "en-US");
}

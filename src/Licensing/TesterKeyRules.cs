using System;
using System.Security.Cryptography;
using System.Text;

namespace IamgriBetter.Licensing;

internal static class TesterKeyRules
{
    internal static string Normalize(string value)
    {
        value = (value ?? "").Trim().ToUpperInvariant();
        if (value.Length == 19)
        {
            if (value[4] != '-' || value[9] != '-' || value[14] != '-') return null;
            value = value.Replace("-", "");
        }
        if (value.Length != 16) return null;
        foreach (char c in value) if ("ABCDEFGHJKLMNPQRSTUVWXYZ23456789".IndexOf(c) < 0) return null;
        return value;
    }
    internal static string Hash(string normalized) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes("bONE-Better/testers/20261201/" + normalized)));
}

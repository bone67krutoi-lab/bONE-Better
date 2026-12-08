using System;
namespace IamgriBetter.History;
internal static class DevelopmentRules
{
    internal static float Value(float current, float before, float potential, float ability, bool trained, float focus, float coach)
    {
        float value = Math.Max(current, before);
        if (trained && focus > 0 && ability < potential && before < Math.Min(20, potential))
        {
            float gain = Math.Min(potential - ability, .01f * Math.Clamp(coach, .5f, 1.5f) * Math.Min(1, focus));
            value = Math.Max(value, Math.Min(potential, before + gain));
        }
        return Math.Min(20, value);
    }
}

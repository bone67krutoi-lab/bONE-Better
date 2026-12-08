using System;
using System.Collections.Generic;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;
internal static class PlayerDevelopmentFix
{
    private static EmSkinUi ui;
    private sealed class Before
    {
        public float[] Values;
        public float[] Focus;
        public float Potential;
        public float Coach = 1;
        public bool HasCoach;
    }
    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        patches.Patch(AccessTools.Method(ui.Type("Growth"), "Step"),
            prefix: new HarmonyMethod(typeof(PlayerDevelopmentFix), nameof(Capture)),
            postfix: new HarmonyMethod(typeof(PlayerDevelopmentFix), nameof(Apply)));
    }
    private static void Capture(DataPlayer __0, bool __2, out Before __state)
    {
        __state = null;
        if (!__2 || __0?.Attributes == null) return;
        var state = new Before { Values = new float[20] };
        for (int i = 0; i < 20; i++) state.Values[i] = __0.Attributes.GetValue((AttributeType)i);
        var plan = ui.Call("Growth", "PlanOf", __0);
        state.Potential = EmSkinUi.Field<float>(plan, "Pot");
        if (ui.Static("Growth", "_focus") is Dictionary<IntPtr, float[]> focus && focus.TryGetValue(__0.Pointer, out var selected)) state.Focus = (float[])selected.Clone();
        if (ui.Static("Growth", "_coach") is Dictionary<IntPtr, (float, int)> coaches && coaches.TryGetValue(__0.Pointer, out var coach) && coach.Item2 > 0) { state.Coach = coach.Item1 / coach.Item2; state.HasCoach = true; }
        __state = state;
    }
    private static void Apply(DataPlayer __0, Before __state)
    {
        if (__state == null || __0?.Attributes == null) return;
        // Stop Growth's weekly attribute losses without changing injuries/form or
        // overriding the game's other event systems.
        float ability = FaceitCareerData.Strength(__0);
        for (int i = 0; i < 20; i++)
        {
            float current = __0.Attributes.GetValue((AttributeType)i);
            bool trained = __state.HasCoach && __state.Focus != null && __state.Focus.Length > i &&
                !string.IsNullOrEmpty(__0.TeamId);
            float value = DevelopmentRules.Value(current, __state.Values[i], __state.Potential,
                ability, trained, trained ? __state.Focus[i] : 0, __state.Coach);
            if (value > current) __0.Attributes.SetValue((AttributeType)i, Math.Min(20, value));
        }
    }
}


using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class BracketListRecovery
{
    private static Type boundEntryType;
    private static FieldInfo placeField, nameField, prizeField, vrsField;
    private static MethodInfo trFormatMethod;

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        BracketCandidates.Attach(ui, patches);
        var bracketPage = ui.Type("TournamentBracketPage");
        patches.Patch(AccessTools.Method(bracketPage, "Final"),
            transpiler: new HarmonyMethod(typeof(BracketListRecovery), nameof(AllocateCurrentArray)));
        // After an EMSkinCore reload, Enumerable.Take/Skip().ToList() over the reloaded
        // private StandingsView.Entry type can throw EntryPointNotFoundException in .NET 6.
        patches.Patch(AccessTools.Method(bracketPage, "Fit"),
            prefix: new HarmonyMethod(typeof(BracketListRecovery), nameof(SafeFit)));
    }

    private static bool BindEntryType(Type entryType)
    {
        if (entryType == null) return false;
        if (entryType == boundEntryType) return placeField != null;
        boundEntryType = entryType;
        placeField = AccessTools.Field(entryType, "Place");
        nameField = AccessTools.Field(entryType, "Name");
        prizeField = AccessTools.Field(entryType, "Prize");
        vrsField = AccessTools.Field(entryType, "Vrs");
        var trType = entryType.Assembly.GetType("Tr");
        trFormatMethod = trType != null ? AccessTools.Method(trType, "F", new[] { typeof(string), typeof(object[]) }) : null;
        return placeField != null && nameField != null && prizeField != null && vrsField != null && trFormatMethod != null;
    }

    private static bool SafeFit(IList __0, float __1, ref object __result)
    {
        if (__0 == null) return true;
        int cap = Math.Max(4, (int)((__1 - 58f - 12f) / 52f));
        if (__0.Count <= cap)
        {
            __result = __0;
            return false;
        }
        var listType = __0.GetType();
        var entryType = listType.IsGenericType ? listType.GetGenericArguments()[0] : null;
        if (!BindEntryType(entryType)) return true;

        int keep = cap - 1;
        var result = (IList)Activator.CreateInstance(listType, keep + 1);
        for (int i = 0; i < keep; i++)
            result.Add(__0[i]);

        string firstPlace = ((placeField.GetValue(__0[keep]) as string) ?? "").Split('-')[0];
        string lastRaw = (placeField.GetValue(__0[__0.Count - 1]) as string) ?? "";
        string[] lastParts = lastRaw.Split('-');
        string lastPlace = lastParts.Length > 0 ? lastParts[lastParts.Length - 1] : "";

        var prizes = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = keep; i < __0.Count; i++)
        {
            string prize = (prizeField.GetValue(__0[i]) as string) ?? "";
            if (prize.Length > 0 && seen.Add(prize))
                prizes.Add(prize);
        }

        var summary = Activator.CreateInstance(entryType);
        placeField.SetValue(summary, firstPlace + "-" + lastPlace);
        int tailCount = __0.Count - keep;
        nameField.SetValue(summary, (string)trFormatMethod.Invoke(null, new object[] { "{0} teams", new object[] { tailCount } }));
        string prizeText = prizes.Count == 1 ? prizes[0] : (prizes.Count > 1 ? prizes[prizes.Count - 1] + " - " + prizes[0] : "");
        prizeField.SetValue(summary, prizeText);
        vrsField.SetValue(summary, "");
        result.Add(summary);
        __result = result;
        return false;
    }

    private static IEnumerable<CodeInstruction> AllocateCurrentArray(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Newobj && instruction.operand is ConstructorInfo ctor &&
                ctor.GetParameters().Length == 0 && ctor.DeclaringType.IsGenericType &&
                ctor.DeclaringType.GetGenericTypeDefinition() == typeof(List<>) &&
                ctor.DeclaringType.GetGenericArguments()[0].DeclaringType?.Name == "StandingsView")
            {
                // Avoid the shared empty backing array for a private type from a
                // reloadable core assembly. Allocate storage for this generation.
                var capacity = new CodeInstruction(OpCodes.Ldc_I4, 64);
                capacity.labels.AddRange(instruction.labels);
                instruction.labels.Clear();
                capacity.blocks.AddRange(instruction.blocks);
                instruction.blocks.Clear();
                yield return capacity;
                instruction.operand = ctor.DeclaringType.GetConstructor(new[] { typeof(int) });
            }
            yield return instruction;
        }
    }
}

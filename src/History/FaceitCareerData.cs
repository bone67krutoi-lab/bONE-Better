using System;
using System.Linq.Expressions;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class FaceitCareerData
{
    internal static bool CanOpenGameProfile(DataPlayer player)
    {
        if (player == null) return false;
        // Free agents must remain reachable from the public player market.
        // Opening their profile does not grant scouting knowledge or reveal attributes.
        string team = player.TeamId;
        return string.IsNullOrEmpty(team) || DataBase<DataTeams,DataTeam>.Get(team) == null
            || Own(player) || Known(player);
    }
    internal static Func<DataPlayer, float> Strength;
    internal static Func<DataPlayer, bool> Known, Own;
    internal static Func<DataPlayer, bool> DatabasePlayer;
    internal static Func<DataPlayer, string> Verdict, CantScout, Assign;
    internal static Func<DataPlayer, (string Role, float Rating)> Shown;
    internal static Func<string, bool> InWatchlist;
    internal static Action<string> Toggle;
    internal static Func<DataPlayer, (float Pot, float Onset, float Peak)> Growth;
    internal static Func<DataPlayer, (float Low, float High, float Exact, float Abi, float AbiLo, float AbiHi)> View;
    internal static Func<DataPlayer, int> MarketValue, KnowledgePct;

    internal static void Bind(EmSkinUi ui)
    {
        T Method<T>(string type, string name, Type argument) where T : Delegate =>
            AccessTools.Method(ui.Type(type), name, new[] { argument }).CreateDelegate<T>();
        Strength = Method<Func<DataPlayer, float>>("RoleStars", "Of", typeof(DataPlayer));
        DatabasePlayer = Method<Func<DataPlayer, bool>>("DbIndex", "Has", typeof(DataPlayer));
        Known = Method<Func<DataPlayer, bool>>("ScoutKnow", "Known", typeof(DataPlayer));
        Verdict = Method<Func<DataPlayer, string>>("ScoutKnow", "Verdict", typeof(DataPlayer));
        CantScout = Method<Func<DataPlayer, string>>("ScoutKnow", "CantScout", typeof(DataPlayer));
        Assign = Method<Func<DataPlayer, string>>("ScoutKnow", "Assign", typeof(DataPlayer));
        InWatchlist = Method<Func<string, bool>>("Watchlist", "Has", typeof(string));
        Toggle = Method<Action<string>>("Watchlist", "Toggle", typeof(string));
        Own = Method<Func<DataPlayer, bool>>("ScoutKnow", "Own", typeof(DataPlayer));
        Shown = Projection<(string, float)>(ui.Type("RolePrefs"), "ShownOf", "Text", "Rating");
        Growth = Projection<(float, float, float)>(ui.Type("Growth"), "PlanOf", "Pot", "Onset", "Peak");
        View = Projection<(float, float, float, float, float, float)>(ui.Type("ScoutKnow"), "View", "PotLo", "PotHi", "Pot", "Abi", "AbiLo", "AbiHi");
        MarketValue = SafeMethod(ui.Type("MarketPrice"), "Of");
        KnowledgePct = SafeMethod(ui.Type("ScoutKnow"), "HiddenKnowledge");
    }

    private static Func<DataPlayer, int> SafeMethod(Type type, string name)
    {
        try
        {
            var m = AccessTools.Method(type, name, new[] { typeof(DataPlayer) });
            if (m != null && m.ReturnType == typeof(int)) return m.CreateDelegate<Func<DataPlayer, int>>();
        }
        catch { }
        return _ => 0;
    }

    private static Func<DataPlayer, T> Projection<T>(Type type, string method, params string[] fields)
    {
        var player = Expression.Parameter(typeof(DataPlayer));
        var reader = AccessTools.Method(type, method, new[] { typeof(DataPlayer) });
        var value = Expression.Variable(reader.ReturnType);
        var values = Array.ConvertAll(fields, field => (Expression)Expression.Field(value, field));
        Expression projection = Expression.New(typeof(T).GetConstructors()[0], values);
        if (!value.Type.IsValueType)
            projection = Expression.Condition(Expression.Equal(value, Expression.Constant(null, value.Type)),
                Expression.Default(typeof(T)), projection);
        return Expression.Lambda<Func<DataPlayer, T>>(Expression.Block(new[] { value },
            Expression.Assign(value, Expression.Call(reader, player)), projection), player).Compile();
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;

namespace IamgriBetter.History;

internal static class PlayerTeamHistory
{
    private static EmSkinUi ui;
    private static readonly HashSet<object> tournamentRows = new();
    private static readonly HashSet<object> unknownEndRows = new();
    private static readonly Dictionary<object, (string From, string To)> approximateDates = new();
    private static readonly Dictionary<object, string> clubKeys = new();

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        var type = ui.Type("TeamsTab");
        patches.Patch(AccessTools.Method(type,"Fill"), postfix:new(typeof(PlayerTeamHistory),nameof(Fill)));
        patches.Patch(AccessTools.Method(type,"FillRow"), postfix:new(typeof(PlayerTeamHistory),nameof(FormatRow)));
        patches.Patch(AccessTools.Method(type,"Show"), postfix:new(typeof(PlayerTeamHistory),nameof(FormatHeader)));
    }

    private static DateTime From(object row) => EmSkinUi.Field<DateTime>(row,"From");
    private static DateTime To(object row) => EmSkinUi.Field<DateTime>(row,"To");
    private static string Id(object row) => EmSkinUi.Field<string>(row,"TeamId");
    private static string TeamKey(string team) => HistoryRules.TeamKey(team) switch
    {
        "tsacademy" or "teamspiritacademy" => "spiritacademy",
        "navijunior" or "natusvincerejunior" => "naviacademy",
        "bcgameesports" => "bcgame",
        "betboomteam" => "betboom",
        "winstriketeam" => "winstrike",
        "elementsprogaming" => "epg",
        "qbf" => "quantumbellatorfire",
        var key => key
    };
    private static string Key(object row) => clubKeys.TryGetValue(row, out var key)
        ? key : TeamKey(EmSkinUi.Field<string>(row,"Team"));

    private static object NewRow(string team, string id, DateTime from, DateTime to, bool loan)
    {
        var row = Activator.CreateInstance(ui.Type("TeamsTab+Stint"), true);
        EmSkinUi.Set(row,"Team",team);
        EmSkinUi.Set(row,"TeamId",id);
        EmSkinUi.Set(row,"From",from);
        EmSkinUi.Set(row,"To",to);
        EmSkinUi.Set(row,"Loan",loan);
        return row;
    }

    private static void Fill(DataPlayer __0, object __1)
    {
        tournamentRows.Clear();
        unknownEndRows.Clear();
        approximateDates.Clear();
        clubKeys.Clear();
        if (__0 == null || ui.Static("TeamsTab","_stints") is not IList native) return;
        try
        {
            var start = new DateTime(GlobalValues.StartGameDate.Ticks).Date;
            var today = new DateTime(GlobalValues.CurrentDate.Ticks).Date;
            var rows = native.Cast<object>().ToList();
            bool fixedLoans = CompleteLoans(__0, rows, today);
            bool changed = fixedLoans;
            if (!GlobalValues.IsDefaultDB && start.Year > 1900)
                changed |= AddArchive(__0, rows, start);
            if (!changed) return;
            if (fixedLoans) ReassignGameTrophies(rows, __1);
            native.Clear();
            foreach (var row in rows.OrderByDescending(From).ThenByDescending(To)) native.Add(row);
            var type = ui.Type("TeamsTab");
            AccessTools.Field(type,"_teams").SetValue(null, rows.Select(Key).Distinct().Count());
            AccessTools.Field(type,"_daysTotal").SetValue(null,
                CountDays(rows.Where(row=>!tournamentRows.Contains(row) && !approximateDates.ContainsKey(row))));
            var current = rows.FirstOrDefault(row=>EmSkinUi.Field<bool>(row,"Current"));
            AccessTools.Field(type,"_daysCurrent").SetValue(null, current == null ? -1 : CountDays(new[]{current}));
            ui.Call("TeamsTab","Show");
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Teams] "+ex);
        }
    }

    private static bool AddArchive(DataPlayer player, List<object> rows, DateTime start)
    {
        var wins = ProfileEnhancements.PastTeamWins(player,start).OrderBy(win=>win.Date).ToArray();
        var periods = TeamHistoryArchive.For(player);
        if (wins.Length == 0 && periods.Count == 0) return false;
        var oldest = rows.OrderBy(From).FirstOrDefault();
        var needed = wins.Select(win=>TeamKey(win.Team)).Concat(periods.Select(period=>TeamKey(period.Team))).ToHashSet();
        var teams = new Dictionary<string,DataTeam>();
        var db = DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        if (db != null)
            foreach (var team in db)
            {
                if (team == null) continue;
                string key = TeamKey(team.Nick);
                if (!needed.Contains(key)) key = TeamKey(team.Name);
                if (needed.Contains(key)) teams.TryAdd(key,team);
            }

        foreach (var period in periods.Where(period=>period.From<start).OrderByDescending(period=>period.From))
        {
            string key = TeamKey(period.Team);
            var team = period.TeamId == null ? teams.GetValueOrDefault(key) : DataBase<DataTeams,DataTeam>.Get(period.TeamId);
            if (period.FromMonth == null && (period.To == null || period.To > start) && oldest != null && From(oldest).Date == start &&
                (team != null ? Id(oldest) == team.Id : Key(oldest) == key) &&
                period.Loan == EmSkinUi.Field<bool>(oldest,"Loan"))
            {
                EmSkinUi.Set(oldest,"From",period.From);
                continue;
            }
            bool unknownEnd = period.To == null;
            DateTime end = unknownEnd ? period.From : period.To.Value < start ? period.To.Value : start;
            var row = NewRow(team?.Nick ?? period.Team, team?.Id, period.From, end, period.Loan);
            clubKeys[row] = key;
            if (unknownEnd) unknownEndRows.Add(row);
            string endMonth = end == period.To ? period.ToMonth : null;
            if (period.FromMonth != null || endMonth != null) approximateDates[row] = (period.FromMonth, endMonth);
            rows.Add(row);
        }

        object evidence = null;
        foreach (var win in wins)
        {
            string key = TeamKey(win.Team);
            var row = rows.Where(r=>!tournamentRows.Contains(r) && Key(r)==key && From(r)<=win.Date &&
                    (win.Date<=To(r) || unknownEndRows.Contains(r)))
                .OrderByDescending(From).FirstOrDefault();
            if (row != null) evidence = null;
            else if (evidence != null && Key(evidence) == key)
            {
                row = evidence;
                EmSkinUi.Set(row,"To",win.Date);
            }
            else
            {
                var team = teams.GetValueOrDefault(key);
                string label = team?.Nick ?? TeamLabel(win.Team);
                row = evidence = NewRow(label,team?.Id,win.Date,win.Date,false);
                tournamentRows.Add(row);
                clubKeys[row] = key;
                rows.Add(row);
            }
            AddTrophy(row,HistoricalDisplay.TeamTrophy(win));
        }
        return true;
    }

    private static string TeamLabel(string key) => key switch
    {
        "natusvincere" => "Natus Vincere", "ninjasinpyjamas" => "Ninjas in Pyjamas",
        "faze" => "FaZe", "virtuspro" => "Virtus.pro", "cloud9" => "Cloud9",
        "g2" => "G2", "mouz" => "MOUZ", "ldlc" => "LDLC", "sk" => "SK Gaming",
        "envy" => "EnVyUs", "themongolz" => "The MongolZ",
        _ => char.ToUpperInvariant(key[0]) + key[1..]
    };

    private static bool CompleteLoans(DataPlayer player, List<object> rows, DateTime today)
    {
        if (player.Contract == null || !rows.Any(row=>EmSkinUi.Field<bool>(row,"Loan"))) return false;
        var offers = PlayerTransferWindow.BuildCareerRows(player.Contract)?.ToArray();
        if (offers == null) return false;
        bool changed = false;
        foreach (var row in rows.Where(row=>EmSkinUi.Field<bool>(row,"Loan")).ToArray())
        {
            var offer = offers.FirstOrDefault(o=>o!=null && o.TypeContract==TypeContract.LOAN && o.TeamInput==Id(row)
                && new DateTime(o.TransferDate.Ticks).Date==From(row).Date);
            if (offer == null || EmSkinUi.Field<bool>(row,"Current")) continue;
            var end = new DateTime(offer.GetLoanEndDate().Ticks).Date;
            if (end <= From(row).Date || end > today || string.IsNullOrEmpty(offer.TeamOutput)) continue;
            var next = rows.Where(r=>r!=row && From(r)>=From(row)).OrderBy(From).FirstOrDefault();
            bool syntheticReturn = next != null && Id(next)==offer.TeamOutput &&
                From(next)==From(row) && To(row)==From(row);
            if (syntheticReturn && To(next)>=end)
                EmSkinUi.Set(next,"From",end);
            else if (To(row)>end && next != null && From(next)>end && Id(next)!=offer.TeamOutput)
            {
                var lender = DataBase<DataTeams,DataTeam>.Get(offer.TeamOutput);
                if (lender == null) continue;
                rows.Add(NewRow(lender.Nick,lender.Id,end,From(next),false));
            }
            else continue;
            EmSkinUi.Set(row,"To",end);
            changed = true;
        }
        return changed;
    }

    private static void ReassignGameTrophies(List<object> rows, object supplied)
    {
        if (supplied is not IEnumerable trophies) return;
        foreach (var trophy in trophies)
        {
            var entry = EmSkinUi.Field(trophy,"Item1");
            var teamId = EmSkinUi.Field<string>(trophy,"Item2");
            if (entry == null || string.IsNullOrEmpty(teamId)) continue;
            var end = EmSkinUi.Field<DateTime>(entry,"End");
            var row = rows.Where(r=>Id(r)==teamId && !tournamentRows.Contains(r) &&
                (!EmSkinUi.Field<bool>(entry,"HasEnd") || (From(r).Date<=end.Date && end.Date<=To(r).Date)))
                .OrderByDescending(From).FirstOrDefault();
            if (row == null) continue;
            foreach (var other in rows.Where(r=>r!=row))
                EmSkinUi.Field<IList>(other,"Trophies").Remove(entry);
            AddTrophy(row,entry);
        }
    }

    private static void AddTrophy(object row, object trophy)
    {
        var entries = EmSkinUi.Field<IList>(row,"Trophies");
        string id = EmSkinUi.Field<string>(trophy,"Id");
        if (!entries.Cast<object>().Any(entry=>EmSkinUi.Field<string>(entry,"Id")==id)) entries.Add(trophy);
    }

    private static int CountDays(IEnumerable<object> rows)
    {
        int days = 0;
        var last = DateTime.MinValue;
        foreach (var row in rows.OrderBy(From))
        {
            var from = From(row)>last ? From(row) : last;
            if (To(row)<=from) continue;
            days += (To(row)-from).Days;
            last = To(row);
        }
        return days;
    }

    private static void FormatRow(object __0, object __1)
    {
        bool ru = TournamentBulletins.Russian;
        bool evidence = tournamentRows.Contains(__1);
        bool current = EmSkinUi.Field<bool>(__1,"Current");
        var period = EmSkinUi.Field<TMP_Text>(__0,"Period");
        string from = From(__1).ToString("dd.MM.yyyy",CultureInfo.InvariantCulture);
        string to = current ? (ru ? "н. в." : "Present") :
            unknownEndRows.Contains(__1) ? "?" : To(__1).ToString("dd.MM.yyyy",CultureInfo.InvariantCulture);
        if (approximateDates.TryGetValue(__1,out var approx))
        {
            from = approx.From ?? from;
            to = approx.To ?? to;
        }
        string dates = evidence && from==to ? from : from+" – "+to;
        period.text = evidence ? dates+"\n"+(ru ? "По турнирам" : "Tournament records") : dates;
        var name = EmSkinUi.Field<TMP_Text>(__0,"Team");
        if (ru && EmSkinUi.Field<bool>(__1,"Loan")) name.text = name.text.Replace("(loan)","(аренда)");
        EmSkinUi.Field<GameObject>(__0,"StatsBtn").SetActive(!string.IsNullOrEmpty(Id(__1)));
    }

    private static void FormatHeader()
    {
        if (ui.Static("TeamsTab","_heads") is not TMP_Text[] headings || headings[0] == null) return;
        string title = TournamentBulletins.Russian ? "ПЕРИОД" : "TIME PERIOD";
        if (headings[0].text != title) headings[0].text = title;
    }
}

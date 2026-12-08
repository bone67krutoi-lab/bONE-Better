using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

// Only newly created careers using the exact supplied November databases.
// Existing careers retain their transfers, contracts and chosen lineups.
internal static class DatabaseSquads
{
    private static bool pending;
    internal static void Initialize(Harmony patches) => patches.Patch(AccessTools.Method(typeof(CareerStartYear),"Apply"),postfix:new HarmonyMethod(typeof(DatabaseSquads),nameof(NewCareer)));
    private static string[][] pendingRows;
    private static void NewCareer(){pending=true;pendingRows=null;}
    internal static void Attach(EmSkinUi ui,Harmony patches) => patches.Patch(AccessTools.Method(ui.Type("Vrs"),"KeepStart"),prefix:new HarmonyMethod(typeof(DatabaseSquads),nameof(Apply)));
    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.TrimStart('\uFEFF').Replace("\r\n","\n").Trim()))).ToLowerInvariant();
    internal static void Apply()
    {
        if(!pending || GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot)) return;
        if(File.Exists(Path.Combine(BepInEx.Paths.ConfigPath,"emskin-vrs",SlotController.CurrentSlot+"-start.csv"))) { pending=false; return; }
        if(pendingRows==null){
        if(!EmdbCsvOverride.TryGet("Players.csv",out string players) || !EmdbCsvOverride.TryGet("Staff.csv",out string staff)) return;
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("IamgriBetter.database_squads.csv");
        using var reader=new StreamReader(stream);
        string ph=Hash(players),sh=Hash(staff);
        pendingRows=reader.ReadToEnd().Split('\n').Skip(1).Where(l=>!string.IsNullOrWhiteSpace(l)).Select(l=>l.TrimEnd('\r').Split(';')).Where(a=>a.Length==6 && a[1]==ph && a[2]==sh).ToArray();
        }
        var records=pendingRows;
        if(records.Length==0) { pending=false; return; }
        // Wait until all team/player records exist; never leave a partly changed world.
        foreach(var r in records)
        {
            var t=DataBase<DataTeams,DataTeam>.Get(r[3]);if(t==null || t.MainSquad==null || t.FullStaff==null)return;
            foreach(string id in r[4].Split('|',StringSplitOptions.RemoveEmptyEntries))
            { var p=DataBase<DataPlayers,DataPlayer>.Get(id);if(p==null || p.TeamId!=t.Id)return; }
        }
        foreach(var r in records)
        {
            var t=DataBase<DataTeams,DataTeam>.Get(r[3]);
            t.MainSquad.Clear();
            foreach(string id in r[4].Split('|',StringSplitOptions.RemoveEmptyEntries))t.MainSquad.Add(id);
            foreach(string id in r[5].Split('|',StringSplitOptions.RemoveEmptyEntries))t.FullStaff.Remove(id);
            t.RaiseMainSquadChanged();
        }
        pending=false;
        BetterPlugin.Instance.Log.LogInfo("[Better/Database] Applied November main squads and benches before the initial VRS core snapshot; contracts retained.");
    }
}

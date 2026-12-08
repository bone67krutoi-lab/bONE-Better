using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
namespace IamgriBetter.History;
internal static class MajorArtwork
{
    private const string Prefix="better-major-art|";
    private static readonly Harmony patches=new("local.iamgri.better.major-art");
    private static readonly ConcurrentQueue<(string Slot,string Id,string Name,string Logo)> pending=new();
    private static readonly System.Collections.Generic.Dictionary<string,string> byToken=new(StringComparer.Ordinal);
    private static (string Slot,IntPtr Teams,int Generation) ledgerScope;
    private static int generation;
    private static void SlotChanged()=>System.Threading.Interlocked.Increment(ref generation);
    private static readonly System.Collections.Generic.HashSet<string> checkedEvents=new(StringComparer.Ordinal);
    private static long checkedDay;
    private static void ResetIndex(){ledgerScope=default;byToken.Clear();checkedEvents.Clear();checkedDay=0;}
    internal static void Attach()
    {
        patches.UnpatchSelf();ResetIndex();
        patches.Patch(AccessTools.Method(typeof(SlotController),"SetCurrentSlot"),postfix:new HarmonyMethod(typeof(MajorArtwork),nameof(SlotChanged)));
        patches.Patch(AccessTools.Method(typeof(DataTournament),nameof(DataTournament.Start)),postfix:new HarmonyMethod(typeof(MajorArtwork),nameof(Started)));
    }
    private static bool Ready => !GlobalValues.IsDefaultDB && !string.IsNullOrEmpty(SlotController.CurrentSlot) && !string.IsNullOrEmpty(GlobalValues.TeamId);
    private static string Token(string id) => Prefix+Convert.ToBase64String(Encoding.UTF8.GetBytes(id))+"|";
    private static void Started(DataTournament __instance)
    {
        try
        {
            if(__instance==null || __instance.Tier!=TournamentType.Major || __instance.State!=TournamentState.InProgress || __instance.DateEnd.Year<2026 || !Ready) return;
            // Start can run on the simulation worker. Only the UI thread touches the save ledger.
            pending.Enqueue((SlotController.CurrentSlot,__instance.Id,__instance.Name,__instance.LogoKey));
        }
        catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Major art] Start: "+e.Message); }
    }
    internal static void Tick()
    {
        if(pending.IsEmpty || !Ready) return;
        while(pending.TryDequeue(out var item))
            if(item.Slot==SlotController.CurrentSlot) Ensure(item.Id,item.Name,item.Logo);
    }
    private static string Existing(string id)
    {
        var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        if(teams==null || teams.Count==0)return null;
        var scope=(SlotController.CurrentSlot,teams.Pointer,System.Threading.Volatile.Read(ref generation));
        if(ledgerScope!=scope){
            ResetIndex();
            foreach(var team in teams){
                var entries=team?.SentContractExpiryKeys;
                if(entries==null)continue;
                foreach(string entry in entries){
                    if(entry==null || !entry.StartsWith(Prefix,StringComparison.Ordinal))continue;
                    int split=entry.IndexOf('|',Prefix.Length);
                    if(split<0)continue;
                    string file=entry.Substring(split+1);
                    if(MajorArtRules.AllowedFile(file))byToken.TryAdd(entry.Substring(0,split+1),file);
                }
            }
            ledgerScope=scope;
        }
        return byToken.TryGetValue(Token(id),out var art)?art:null;
    }
    private static string Ensure(string id,string name,string logo)
    {
        if(!Ready || string.IsNullOrEmpty(id)) return null;
        string old=Existing(id); if(old!=null) return old;
        var owner=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId); if(owner==null) return null;
        string selected=MajorArtRules.Choose(null,name,logo,RandomNumberGenerator.GetInt32);
        if(selected==null) return null;
        var ledger=owner.SentContractExpiryKeys??(owner.SentContractExpiryKeys=new Il2CppSystem.Collections.Generic.List<string>());
        string token=Token(id);
        ledger.Add(token+selected);
        byToken[token]=selected;
        BetterPlugin.Instance.Log.LogInfo("[Better/Major art] "+name+" ["+id+"]: selected "+selected+"; retained in native career ledger.");
        return selected;
    }
    internal static string FileFor(string id,int tier)
    {
        if(tier!=2 || !Ready || string.IsNullOrEmpty(id) || HistoryRules.IsHistorical(id)) return null;
        string stored=Existing(id); if(stored!=null) return stored;
        // On installation during a running Major, choose once on its first display.
        // Previously finished events retain their existing artwork.
        long day=GlobalValues.CurrentDate.Ticks;
        if(checkedDay!=day){checkedEvents.Clear();checkedDay=day;}
        if(checkedEvents.Contains(id))return null;
        var tournament=ChunkedStorage<DataTournaments,DataTournament>.Get(id);
        if(tournament==null)return null;
        if(tournament.DateEnd.Year<2026 || tournament.State!=TournamentState.InProgress){checkedEvents.Add(id);return null;}
        return Ensure(id,tournament.Name,tournament.LogoKey);
    }
}

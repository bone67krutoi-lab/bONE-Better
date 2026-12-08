using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using IamgriGrandSlam;

namespace IamgriBetter.History;

// Repeated quotes in a single AI pass share inputs until a contract/offer changes.
internal static class TransferCalculationCache
{
    [ThreadStatic] static int depth;
    [ThreadStatic] static long observed;
    [ThreadStatic] static Dictionary<(IntPtr,int),int> prices;
    [ThreadStatic] static Dictionary<IntPtr,int> wages;
    [ThreadStatic] static Dictionary<IntPtr,float> awpers;
    [ThreadStatic] static Dictionary<IntPtr,float> stars;
    [ThreadStatic] static Dictionary<IntPtr,List<DataPlayer>> squads;
    [ThreadStatic] static Dictionary<object,bool> eligibility;
    [ThreadStatic] static Dictionary<IntPtr,string> listingIds;
    [ThreadStatic] static Dictionary<IntPtr,int> listingSquadSizes;
    [ThreadStatic] static Il2CppArrayBase<DataTeam> listingNativeTeams;
    [ThreadStatic] static DataTeam[] listingTeams;
    [ThreadStatic] static DataTeam[] listingEligibleTeams;
    [ThreadStatic] static bool listingFilterEligible;
    [ThreadStatic] static IntPtr listingTeamList;
    [ThreadStatic] static int listingTeamVersion;
    [ThreadStatic] static Dictionary<IntPtr,int> listingPending;
    [ThreadStatic] static Dictionary<(string,int),bool> listingCooldowns;
    [ThreadStatic] static (long Offers, int ContractVer, int TransferVer, int MoveVer, IntPtr Rows, int RowVer, IntPtr TeamList, int TeamVer) listingOfferState;
    [ThreadStatic] static DateTime? cachedToday;
    [ThreadStatic] static (IntPtr p, IntPtr t, float val) lastStarsError;
    [ThreadStatic] static Dictionary<(IntPtr p, IntPtr t), bool> identityTakes;
    [ThreadStatic] static int mutationDepth;
    static long revision;
    static Func<DataTeam,bool> dormant;
    static Func<DataTeam,List<DataPlayer>> readSquad;
    static Func<DataTeam,int> readSquadSize;

    internal static void Attach(EmSkinUi ui,Harmony harmony)
    {
        if(BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins.ContainsKey("local.em2026.perfboost"))return;
        HarmonyMethod Hook(string name)=>new(typeof(TransferCalculationCache),name);
        dormant=AccessTools.Method(ui.Type("Dormant"),"Is",new[]{typeof(DataTeam)}).CreateDelegate<Func<DataTeam,bool>>();
        foreach(string name in new[]{"BuildAITransfersBuckets","BuildAIOptimisationBuckets"})
            harmony.Patch(AccessTools.Method(typeof(AiAcquisitionPasses),name),postfix:Hook(nameof(PruneDormant)));
        // Install invalidation before enabling memoization. Invalidate on entry and exit,
        // including failures that changed part of a contract before throwing.
        foreach(var item in new (Type Type,string Name)[]{
            (typeof(DataOffers),"BumpOfferActivityVersion"),
            (typeof(DataOffers),"MarkPricelistAdded"),
            (typeof(DataOffers),"ClearPricelistAdded"),
            (typeof(ContractEngine),"CreateNewContractPlayer"),
            (typeof(AiDealSettlement),"ApplyAIDeal"),
            (typeof(DataTeam),"AddUser"),
            (typeof(DataTeam),"RemoveUser"),
            (typeof(DataPlayer),"SetIGL"),
            (typeof(DataPlayer),"SetMainRole"),
            (typeof(DataPlayer),"SetSecondaryRole")}){
            var method=AccessTools.Method(item.Type,item.Name)??throw new MissingMethodException(item.Type.Name,item.Name);
            harmony.Patch(method,prefix:Hook(nameof(BeginMutation)),finalizer:Hook(nameof(EndMutation)));
        }
        harmony.Patch(AccessTools.Method(typeof(AiMarketRules),"SilentAINegotiation"),postfix:Hook(nameof(Negotiated)));
        var money=ui.Type("PlayerMoney");
        var roleStars=ui.Type("RoleStars");
        harmony.Patch(AccessTools.Method(money,"Value",new[]{typeof(DataPlayer),typeof(int)}),prefix:Hook(nameof(Value)),postfix:Hook(nameof(KeepValue)));
        harmony.Patch(AccessTools.Method(money,"Wage",new[]{typeof(DataPlayer)}),prefix:Hook(nameof(Wage)),postfix:Hook(nameof(KeepWage)));
        harmony.Patch(AccessTools.Method(roleStars,"AsAwper",new[]{typeof(DataPlayer)}),prefix:Hook(nameof(Awper)),postfix:Hook(nameof(KeepAwper)));
        var starsOf=AccessTools.Method(roleStars,"Of",new[]{typeof(DataPlayer)});
        if(starsOf!=null)harmony.Patch(starsOf,prefix:Hook(nameof(Stars)),postfix:Hook(nameof(KeepStars)));
        var homeToday=AccessTools.Method(ui.Type("HomeData"),"Today");
        if(homeToday!=null)harmony.Patch(homeToday,prefix:Hook(nameof(ReadToday)),postfix:Hook(nameof(KeepToday)));
        var starsError=AccessTools.Method(ui.Type("AiSight"),"StarsError",new[]{typeof(DataPlayer),typeof(DataTeam)});
        if(starsError!=null)harmony.Patch(starsError,prefix:Hook(nameof(ReadStarsError)),postfix:Hook(nameof(KeepStarsError)));
        var identity=ui.Type("AiIdentity");
        var takesMethod=AccessTools.Method(identity,"Takes",new[]{typeof(DataPlayer),typeof(DataTeam)});
        if(takesMethod!=null)harmony.Patch(takesMethod,prefix:Hook(nameof(ReadIdentityTakes)),postfix:Hook(nameof(KeepIdentityTakes)));
        readSquad=AccessTools.Method(identity,"Players",new[]{typeof(DataTeam)}).CreateDelegate<Func<DataTeam,List<DataPlayer>>>();
        harmony.Patch(AccessTools.Method(identity,"Awpers"),transpiler:Hook(nameof(ReuseSquadReads)));
        harmony.Patch(AccessTools.Method(identity,"Gettable"),prefix:Hook(nameof(Gettable)),postfix:Hook(nameof(KeepGettable)));
        var listedPicker = AccessTools.Method(ui.Type("ListedSales"), "PickTimed");
        var squadSize = AccessTools.Method(ui.Type("SquadNeeds"), "SquadOf", new[] { typeof(DataTeam) });
        if (listedPicker != null && squadSize != null)
        {
            readSquadSize = squadSize.CreateDelegate<Func<DataTeam,int>>();
            harmony.Patch(listedPicker,
                prefix: Hook(nameof(CheckListingOfferState)),
                transpiler: Hook(nameof(ReuseListingReads)),
                finalizer: Hook(nameof(EndListingPick)));
        }
        foreach(string name in new[]{"AITransfers","AIYouthProspectPickupPass","AIElitePoachingPass","AIOptimisationPass","AITopFreeAgentPickupPass"}){
            var method=AccessTools.Method(typeof(AiAcquisitionPasses),name);
            if(method!=null)harmony.Patch(method,prefix:Hook(nameof(Begin)),finalizer:Hook(nameof(End)));
        }
        foreach(string name in new[]{"AIListedPlayerInterestPass","AIPricelistInterestPass"}){
            var method=AccessTools.Method(typeof(AiListingPasses),name);
            if(method!=null)harmony.Patch(method,prefix:Hook(nameof(Begin)),finalizer:Hook(nameof(End)));
        }
    }
    static void Changed()=>Interlocked.Increment(ref revision);
    static void BeginMutation(){mutationDepth++;Changed();}
    static void EndMutation(){Changed();mutationDepth--;}
    static void Negotiated(bool __result){if(__result)Changed();}

    static IEnumerable<CodeInstruction> ReuseSquadReads(IEnumerable<CodeInstruction> instructions){
        var original=readSquad.Method;
        var replacement=AccessTools.Method(typeof(TransferCalculationCache),nameof(ReadSquad));
        foreach(var instruction in instructions){
            if(instruction.Calls(original))instruction.operand=replacement;
            yield return instruction;
        }
    }

    static List<DataPlayer> ReadSquad(DataTeam team){
        if(team==null || !Active())return readSquad(team);
        var cache=squads??=new Dictionary<IntPtr,List<DataPlayer>>();
        IntPtr key=team.Pointer;
        if(cache.TryGetValue(key,out var players))return players;
        long before=observed;
        players=readSquad(team);
        if(before==Volatile.Read(ref revision))cache[key]=players;
        return players;
    }
    static void PruneDormant(){
        Prune(AiAcquisitionPasses._scratchPriorityTeams);
        Prune(AiAcquisitionPasses._scratchOtherTeams);
    }
    static void Prune(Il2CppSystem.Collections.Generic.List<DataTeam> teams){
        if(teams==null)return;
        for(int i=teams.Count-1;i>=0;i--){
            var team=teams[i];
            if(team!=null && dormant(team))teams.RemoveAt(i);
        }
    }
    static void Clear()
    {
        prices?.Clear(); wages?.Clear(); awpers?.Clear(); stars?.Clear(); squads?.Clear(); eligibility?.Clear();
        listingIds?.Clear(); listingSquadSizes?.Clear();
        listingPending?.Clear(); listingCooldowns?.Clear();
        listingNativeTeams = null;
        listingTeams = null;
        listingEligibleTeams = null;
        listingFilterEligible = false;
        listingTeamList = IntPtr.Zero;
        cachedToday = null;
        lastStarsError = default;
        identityTakes?.Clear();
    }

    static IEnumerable<CodeInstruction> ReuseListingReads(IEnumerable<CodeInstruction> instructions)
    {
        var replacements = new Dictionary<MethodInfo,MethodInfo>
        {
            [AccessTools.PropertyGetter(typeof(DataEntity), nameof(DataEntity.Id))] = AccessTools.Method(typeof(TransferCalculationCache), nameof(ListingEntityId)),
            [readSquadSize.Method] = AccessTools.Method(typeof(TransferCalculationCache), nameof(ListingSquadSize)),
            [AccessTools.Method(typeof(DataOffers), nameof(DataOffers.IsTeamInAISigningCooldown), new[] { typeof(string), typeof(int) })] =
                AccessTools.Method(typeof(TransferCalculationCache), nameof(ListingSigningCooldown)),
            [AccessTools.Method(typeof(AiMarketRules), nameof(AiMarketRules.CountPendingIncomingTransfers), new[] { typeof(DataTeam) })] =
                AccessTools.Method(typeof(TransferCalculationCache), nameof(ListingPendingTransfers)),
            [AccessTools.Method(typeof(Il2CppSystem.Collections.Generic.List<DataTeam>), "ToArray")] = AccessTools.Method(typeof(TransferCalculationCache), nameof(ListingNativeTeams)),
            [AccessTools.Method(typeof(Il2CppArrayBase<DataTeam>), "op_Implicit", new[] { typeof(Il2CppArrayBase<DataTeam>) })] =
                AccessTools.Method(typeof(TransferCalculationCache), nameof(ListingManagedTeams))
        };
        foreach (var instruction in instructions)
        {
            if (instruction.operand is MethodInfo called && replacements.TryGetValue(called, out var replacement))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            yield return instruction;
        }
    }

    static void CheckListingOfferState(object __2)
    {
        listingFilterEligible = __2 == null;
        if (!Active()) return;
        var rows = DataOffers.AITeamSigningCooldowns;
        var teams = DataBase<DataTeams, DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        var state = (
            DataOffers.OfferActivityVersion,
            DataOffers.ContractOffers?._version ?? 0,
            DataOffers.TransferOffers?._version ?? 0,
            DataOffers.ContractTransfers?._version ?? 0,
            rows?.Pointer ?? IntPtr.Zero,
            rows?._version ?? 0,
            teams?.Pointer ?? IntPtr.Zero,
            teams?._version ?? 0);
        if (state == listingOfferState) return;
        listingOfferState = state;
        listingPending?.Clear();
        listingCooldowns?.Clear();
        listingEligibleTeams = null;
    }

    static void EndListingPick() => listingFilterEligible = false;

    static bool ListingSigningCooldown(string teamId, int days)
    {
        if (!Active()) return DataOffers.IsTeamInAISigningCooldown(teamId, days);
        var cache = listingCooldowns ??= new Dictionary<(string,int),bool>();
        var key = (teamId, days);
        if (!cache.TryGetValue(key, out bool active)) cache[key] = active = DataOffers.IsTeamInAISigningCooldown(teamId, days);
        return active;
    }

    static int ListingPendingTransfers(DataTeam team)
    {
        if (!Active() || team == null) return AiMarketRules.CountPendingIncomingTransfers(team);
        var cache = listingPending ??= new Dictionary<IntPtr,int>();
        if (!cache.TryGetValue(team.Pointer, out int pending)) cache[team.Pointer] = pending = AiMarketRules.CountPendingIncomingTransfers(team);
        return pending;
    }

    static string ListingEntityId(DataEntity entity)
    {
        if (!Active() || entity == null) return entity.Id;
        var cache = listingIds ??= new Dictionary<IntPtr,string>();
        if (!cache.TryGetValue(entity.Pointer, out var id)) cache[entity.Pointer] = id = entity.Id;
        return id;
    }

    static int ListingSquadSize(DataTeam team)
    {
        if (!Active() || team == null) return readSquadSize(team);
        var cache = listingSquadSizes ??= new Dictionary<IntPtr,int>();
        if (!cache.TryGetValue(team.Pointer, out int size)) cache[team.Pointer] = size = readSquadSize(team);
        return size;
    }

    static Il2CppArrayBase<DataTeam> ListingNativeTeams(Il2CppSystem.Collections.Generic.List<DataTeam> teams)
    {
        if (!Active()) return teams.ToArray();
        int version = teams._version;
        if (listingNativeTeams != null && listingTeamList == teams.Pointer && listingTeamVersion == version)
            return listingNativeTeams;
        listingTeamList = teams.Pointer;
        listingTeamVersion = version;
        listingTeams = null;
        listingEligibleTeams = null;
        return listingNativeTeams = teams.ToArray();
    }

    static DataTeam[] ListingManagedTeams(Il2CppArrayBase<DataTeam> teams)
    {
        if (!Active() || !ReferenceEquals(teams, listingNativeTeams)) return teams;
        var all = listingTeams ??= teams;
        if (!listingFilterEligible || all == null) return all;
        return listingEligibleTeams ??= BuildEligibleListingTeams(all);
    }

    static DataTeam[] BuildEligibleListingTeams(DataTeam[] all)
    {
        string userTeam = GlobalValues.TeamId;
        string academyTeam = GlobalValues.DataTeam?.GetAcademyTeam()?.Id;
        var idCache = listingIds ??= new Dictionary<IntPtr, string>(all.Length);
        var squadCache = listingSquadSizes ??= new Dictionary<IntPtr, int>(all.Length);
        var pendingCache = listingPending ??= new Dictionary<IntPtr, int>(all.Length);
        var cooldownCache = listingCooldowns ??= new Dictionary<(string, int), bool>(all.Length);
        var kept = new List<DataTeam>(96);
        for (int i = 0; i < all.Length; i++)
        {
            var t = all[i];
            if (t == null) continue;
            if (dormant != null && dormant(t)) continue;
            if (!idCache.TryGetValue(t.Pointer, out string id))
                idCache[t.Pointer] = id = t.Id;
            if (id == userTeam || id == academyTeam) continue;
            if (!squadCache.TryGetValue(t.Pointer, out int squad))
                squadCache[t.Pointer] = squad = readSquadSize(t);
            if (squad > 6) continue;
            var cdKey = (id, 60);
            if (!cooldownCache.TryGetValue(cdKey, out bool cooling))
                cooldownCache[cdKey] = cooling = DataOffers.IsTeamInAISigningCooldown(id, 60);
            if (cooling) continue;
            if (!pendingCache.TryGetValue(t.Pointer, out int pending))
                pendingCache[t.Pointer] = pending = AiMarketRules.CountPendingIncomingTransfers(t);
            if (squad + pending > 6) continue;
            kept.Add(t);
        }
        return kept.ToArray();
    }
    static void Begin(){if(depth++==0){Clear();observed=Volatile.Read(ref revision);}}
    static void End(){if(--depth==0)Clear();}
    static bool Active(){
        if(depth==0 || mutationDepth!=0)return false;
        long now=Volatile.Read(ref revision);
        if(observed!=now){Clear();observed=now;}
        return true;
    }
    static bool Value(DataPlayer __0,int __1,ref int __result,out long __state){
        __state=-1;
        if(__0==null || !Active())return true;
        __state=observed;
        return prices==null || !prices.TryGetValue((__0.Pointer,__1),out __result);
    }
    static void KeepValue(DataPlayer __0,int __1,int __result,long __state){
        if(__state<0 || __state!=Volatile.Read(ref revision))return;
        (prices??=new())[(__0.Pointer,__1)]=__result;
    }
    static bool Wage(DataPlayer __0,ref int __result,out long __state){
        __state=-1;
        if(__0==null || !Active())return true;
        __state=observed;
        return wages==null || !wages.TryGetValue(__0.Pointer,out __result);
    }
    static void KeepWage(DataPlayer __0,int __result,long __state){
        if(__state<0 || __state!=Volatile.Read(ref revision))return;
        (wages??=new())[__0.Pointer]=__result;
    }
    static bool Awper(DataPlayer __0,ref float __result,out long __state){
        __state=-1;
        if(__0==null || !Active())return true;
        __state=observed;
        return awpers==null || !awpers.TryGetValue(__0.Pointer,out __result);
    }
    static void KeepAwper(DataPlayer __0,float __result,long __state){
        if(__state<0 || __state!=Volatile.Read(ref revision))return;
        (awpers??=new())[__0.Pointer]=__result;
    }
    static bool Stars(DataPlayer __0,ref float __result,out long __state){
        __state=-1;
        if(__0==null || !Active())return true;
        __state=observed;
        return stars==null || !stars.TryGetValue(__0.Pointer,out __result);
    }
    static void KeepStars(DataPlayer __0,float __result,long __state){
        if(__state<0 || __state!=Volatile.Read(ref revision))return;
        (stars??=new())[__0.Pointer]=__result;
    }
    static bool ReadToday(ref DateTime __result){
        if(!Active() || !cachedToday.HasValue)return true;
        __result=cachedToday.Value;return false;
    }
    static void KeepToday(DateTime __result){if(Active())cachedToday=__result;}
    static bool ReadStarsError(DataPlayer __0,DataTeam __1,ref float __result,out long __state){
        __state=-1;
        if(__0==null || __1==null || !Active())return true;
        __state=observed;
        if(lastStarsError.p==__0.Pointer && lastStarsError.t==__1.Pointer){__result=lastStarsError.val;return false;}
        return true;
    }
    static void KeepStarsError(DataPlayer __0,DataTeam __1,float __result,long __state){
        if(__state<0 || __state!=Volatile.Read(ref revision) || __0==null || __1==null)return;
        lastStarsError=(__0.Pointer,__1.Pointer,__result);
    }
    static bool ReadIdentityTakes(DataPlayer __0,DataTeam __1,ref bool __result,out long __state){
        __state=-1;
        if(__0==null || __1==null || !Active())return true;
        __state=observed;
        return identityTakes==null || !identityTakes.TryGetValue((__0.Pointer,__1.Pointer),out __result);
    }
    static void KeepIdentityTakes(DataPlayer __0,DataTeam __1,bool __result,long __state){
        if(__state<0 || __state!=Volatile.Read(ref revision) || __0==null || __1==null)return;
        (identityTakes??=new())[(__0.Pointer,__1.Pointer)]=__result;
    }

    static bool Gettable(object __0,ref bool __result,out long __state)
    {
        __state=-1;
        if(__0==null || !Active())return true;
        __state=observed;
        return eligibility==null || !eligibility.TryGetValue(__0,out __result);
    }

    static void KeepGettable(object __0,bool __result,long __state)
    {
        if(__state<0 || __state!=Volatile.Read(ref revision))return;
        (eligibility??=new Dictionary<object,bool>(ReferenceEqualityComparer.Instance))[__0]=__result;
    }
}

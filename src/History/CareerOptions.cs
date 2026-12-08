using System;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using IamgriGrandSlam;
namespace IamgriBetter.History;

internal static class CareerOptions
{
    internal static ConfigEntry<int> FreezeMonths;
    private static int? contractMonths;
    internal static int ContractMonths
    {
        get => contractMonths ?? FreezeMonths.Value;
        set => contractMonths = CareerOptionRules.Months(value);
    }
    internal static ConfigEntry<bool> DefaultCompatriots;
    private static bool? contractCompatriots;
    internal static bool ContractCompatriots
    {
        get => contractCompatriots ?? DefaultCompatriots.Value;
        set => contractCompatriots = value;
    }
    private static void ResetContract()
    {
        contractMonths = null;
        contractCompatriots = null;
    }
    internal static ConfigEntry<bool> IncludeSupporters,IncludeFictional;
    private static CareerChoice pending;
    private static string pendingSlot,pendingTeam;
    private static string scope;
    private static IntPtr teamPointer;
    private static CareerChoice current;
    internal static void Initialize(Harmony patches,ConfigFile config)
    {
        FreezeMonths=config.Bind("NewCareer","AiTransferFreezeMonths",0,new ConfigDescription("AI player transfer freeze after career start, 0–999 months. Applies to newly created careers.",new AcceptableValueRange<int>(0,999)));
        DefaultCompatriots=config.Bind("NewCareer","CompatriotsOnlyDefault",false,"Restrict transfers to compatriots (players from each club's country) in newly created careers.");
        IncludeSupporters=config.Bind("NewCareer","IncludeSupporterPlayers",true,"Include players added as iamgri/Boosty supporters in new careers.");
        IncludeFictional=config.Bind("NewCareer","IncludeFictionalFreeAgents",true,"Include fictional free agents with generated portraits in new careers. Real players and existing careers are retained.");
        // Importing the database also applies its start year. Only AddNewSlot is
        // an actual new career; loading or leaving a save must not adopt defaults.
        patches.Patch(AccessTools.Method(typeof(ContractView),"Confirm"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(CaptureContract)));
        patches.Patch(AccessTools.Method(typeof(SlotController),"AddNewSlot"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(Created)),finalizer:new HarmonyMethod(typeof(CareerOptions),nameof(CreationEnded)));
        foreach (string entry in new[]{"SetupContract","ReturnToClubChoice","StartRandomTeam","BeginTutorial"})
            patches.Patch(AccessTools.Method(typeof(MainMenuInitializer),entry),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(ResetContract)));
        patches.Patch(AccessTools.Method(typeof(AiMarketRules),"AiMarketFrozen"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(Frozen)));
        patches.Patch(AccessTools.Method(typeof(AiMarketRules),"CanEverSign"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(CompatriotsCanEverSign)));
        patches.Patch(AccessTools.Method(typeof(AiMarketRules),"SilentAINegotiation"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(Candidate)));
        patches.Patch(AccessTools.Method(typeof(AiMarketRules),"MayAiSignFreeAgent"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(Candidate)));
        patches.Patch(AccessTools.Method(typeof(LoanEngine),"SilentAILoanNegotiation"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(LoanCandidate)));
        patches.Patch(AccessTools.Method(typeof(ContractEngine),"TryRouteAIBidToUserAsNegotiable"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(AiBid)));
        patches.Patch(AccessTools.Method(typeof(ContractEngine),"CreateAIOfferToUserPlayer"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(AiOfferToUser)));
        patches.Patch(AccessTools.Method(typeof(ContractEngine),"CreateNewContractPlayer"),prefix:new HarmonyMethod(typeof(CareerOptions),nameof(ContractTransferCheck)));
        foreach(string name in new[]{"AiAcquisitionPasses","AiEventReactionPasses"})
        {
            var type=typeof(AiMarketRules).Assembly.GetType(name);
            if(type==null){BetterPlugin.Instance.Log.LogWarning("[Better/Career] Optional native transfer pass type absent: "+name);continue;}
            foreach(var m in type.GetMethods(BindingFlags.Public|BindingFlags.Static).Where(m=>m.ReturnType==typeof(void) && m.Name.StartsWith("AI",StringComparison.Ordinal)))
                patches.Patch(m,prefix:new HarmonyMethod(typeof(CareerOptions),nameof(Acquire)));
        }
    }
    private static void CaptureContract(ContractView __instance)
    {
        if(__instance!=null) contractCompatriots=__instance._compatriotsOnly;
    }
    private static void Created(string __0,DataTeam __1)
    {
        bool compatriots=ContractCompatriots;
        pending=new(ContractMonths,IncludeSupporters.Value,IncludeFictional.Value,contractMonths.HasValue,compatriots);
        if(pending.ExactPeriod) GlobalValues.FreezeAiMarketDurationMonths=pending.Months;
        GlobalValues.CompatriotsOnly=compatriots;
        ResetContract();
        pendingSlot=__0;pendingTeam=__1?.Id;
        scope=null;current=null;
    }
    private static Exception CreationEnded(Exception __exception)
    {
        if(__exception!=null){pending=null;pendingSlot=pendingTeam=null;}
        return __exception;
    }
    internal static void Tick(EmSkinUi ui)
    {
        if(GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot))return;
        if(ui.Static("Day","Running") is true)return;
        var team=DataBase<DataTeams,DataTeam>.Get(GlobalValues.TeamId);if(team==null)return;
        string key=SlotController.CurrentSlot+"|"+GlobalValues.TeamId;
        if(pending!=null && pendingSlot==SlotController.CurrentSlot && pendingTeam==GlobalValues.TeamId)
        {
            var keys=team.SentContractExpiryKeys??(team.SentContractExpiryKeys=new Il2CppSystem.Collections.Generic.List<string>());
            if(!keys.ToArray().Any(x=>x?.StartsWith(CareerOptionRules.Anchor,StringComparison.Ordinal)==true))
            {
                if(pending.ExactPeriod) GlobalValues.FreezeAiMarketDurationMonths=pending.Months;
                if(pending.CompatriotsOnly.HasValue) GlobalValues.CompatriotsOnly=pending.CompatriotsOnly.Value;
                StartingPeople.Apply(pending);
                keys.Add(CareerOptionRules.Encode(pending));
                BetterPlugin.Instance.Log.LogInfo("[Better/Career] Options saved for "+key+": AI freeze "+pending.Months+" months; supporters="+pending.Supporters+"; fictional free agents="+pending.Fictional+"; compatriotsOnly="+GlobalValues.CompatriotsOnly);
            }
            pending=null;pendingSlot=pendingTeam=null;scope=null;
        }
        if(scope!=key || teamPointer!=team.Pointer)
        {
            current=ReadChoice(team);
            scope=key;teamPointer=team.Pointer;
            if(current.CompatriotsOnly.HasValue && GlobalValues.CompatriotsOnly!=current.CompatriotsOnly.Value)
                GlobalValues.CompatriotsOnly=current.CompatriotsOnly.Value;
        }
        if(current.ExactPeriod && GlobalValues.FreezeAiMarketDurationMonths!=current.Months)
            GlobalValues.FreezeAiMarketDurationMonths=current.Months;
    }
    private static bool frozenCacheValid;
    private static int frozenCacheDayKey;
    private static string frozenCacheSlot, frozenCacheTeam;
    private static bool frozenCacheVal;
    internal static bool IsFrozen
    {
        get
        {
            if(GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot))return false;
            var curDate = GlobalValues.CurrentDate;
            int dayKey = curDate.Year * 1000 + curDate.DayOfYear;
            string slot = SlotController.CurrentSlot;
            string tid = GlobalValues.TeamId ?? "";
            if (pending == null && frozenCacheValid && dayKey == frozenCacheDayKey
                && string.Equals(slot, frozenCacheSlot, StringComparison.Ordinal)
                && string.Equals(tid, frozenCacheTeam, StringComparison.Ordinal))
                return frozenCacheVal;
            // Native market predicates can run while the day is being simulated.
            // They may read the selected policy, never remove people or write keys.
            string key=slot+"|"+tid;
            var team=DataBase<DataTeams,DataTeam>.Get(tid);if(team==null)return false;
            if(scope!=key || teamPointer!=team.Pointer)
            {
                current=ReadChoice(team);
                scope=key;teamPointer=team.Pointer;
            }
            int months=pending!=null && pendingSlot==slot && pendingTeam==tid?pending.Months:current.Months;
            bool result = CareerOptionRules.Frozen(new DateTime(GlobalValues.StartGameDate.Ticks),new DateTime(curDate.Ticks),months);
            if (pending == null)
            {
                frozenCacheDayKey = dayKey;
                frozenCacheSlot = slot;
                frozenCacheTeam = tid;
                frozenCacheVal = result;
                frozenCacheValid = true;
            }
            return result;
        }
    }
    private static bool Frozen(ref bool __result){if(!IsFrozen)return true;__result=true;return false;}
    private static CareerChoice ReadChoice(DataTeam owner)
    {
        var selected=owner.SentContractExpiryKeys?.ToArray().Select(CareerOptionRules.Decode).FirstOrDefault(x=>x!=null);
        if(selected!=null)return selected;
        // The manager can change clubs. The policy belongs to the career world,
        // and its original owner remains in that world's serialized team database.
        var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
        if(teams!=null)foreach(var team in teams)
        {
            selected=team?.SentContractExpiryKeys?.ToArray().Select(CareerOptionRules.Decode).FirstOrDefault(x=>x!=null);
            if(selected!=null)return selected;
        }
        return new CareerChoice(0,true,true);
    }
    private static bool Acquire()=>!IsFrozen;
    private static bool SameCountryAllowed(DataTeam team,DataPlayer player)
    {
        if(!GlobalValues.CompatriotsOnly || GlobalValues.IsDefaultDB || team==null || player==null)return true;
        if(!string.IsNullOrEmpty(player.TeamId) && player.TeamId==team.Id)return true;
        string clubCountry=ResolveClubCountry(team);
        if(string.IsNullOrWhiteSpace(clubCountry))return true;
        if(string.IsNullOrWhiteSpace(player.Country))return false;
        return string.Equals(clubCountry.Trim(),player.Country.Trim(),StringComparison.OrdinalIgnoreCase);
    }
    private static string ResolveClubCountry(DataTeam team)
    {
        if(!string.IsNullOrWhiteSpace(team.Country))return team.Country;
        if(team.IsAcademy)
        {
            if(!string.IsNullOrEmpty(team.OriginTeamId))
            {
                var origin=DataBase<DataTeams,DataTeam>.Get(team.OriginTeamId);
                if(!string.IsNullOrWhiteSpace(origin?.Country))return origin.Country;
            }
            var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
            if(teams!=null)foreach(var candidate in teams)
                if(candidate!=null && !candidate.IsAcademy && candidate.GetAcademyTeam()?.Id==team.Id && !string.IsNullOrWhiteSpace(candidate.Country))
                    return candidate.Country;
        }
        return null;
    }
    private static bool CompatriotsCanEverSign(DataPlayer __0,DataTeam __1,ref bool __result)
    {
        if(SameCountryAllowed(__1,__0))return true;
        __result=false;return false;
    }
    private static bool Candidate(DataPlayer __0,DataTeam __1,ref bool __result)
    {
        if(!SameCountryAllowed(__1,__0)){__result=false;return false;}
        if(!IsFrozen || __1==null || __1.Id==GlobalValues.TeamId || __0?.TeamId==__1.Id)return true;
        __result=false;return false;
    }
    private static bool LoanCandidate(DataPlayer __0,DataTeam __1,ref bool __result)
    {
        if(SameCountryAllowed(__1,__0))return true;
        __result=false;return false;
    }
    private static bool AiOfferToUser(DataTeam __0,DataPlayer __1)=>SameCountryAllowed(__0,__1);
    private static bool ContractTransferCheck(ContractOffer __0)
    {
        if(!GlobalValues.CompatriotsOnly || GlobalValues.IsDefaultDB || __0==null || __0.IsStaffDeal || string.IsNullOrEmpty(__0.TeamInput))return true;
        var buyer=DataBase<DataTeams,DataTeam>.Get(__0.TeamInput);
        var player=__0._user?.TryCast<DataPlayer>() ?? (string.IsNullOrEmpty(__0.UserId)?null:DataBase<DataPlayers,DataPlayer>.Get(__0.UserId));
        return SameCountryAllowed(buyer,player);
    }
    private static bool AiBid(ref bool __result){if(!IsFrozen)return true;__result=false;return false;}
}

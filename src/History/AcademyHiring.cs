using System;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

// Destination belongs to the signed offer, never to the currently open squad tab.
internal static class AcademyHiring
{
    [ThreadStatic] static ContractOffer activeOffer;
    [ThreadStatic] static (string Candidate, DataTeam Team) offerDestination;
    private static EmSkinUi ui;

    internal static void Attach(EmSkinUi bridge, Harmony h)
    {
        ui = bridge;
        HarmonyMethod Hook(string name) => new(typeof(AcademyHiring), name);
        h.Patch(AccessTools.Method(typeof(ContractOfferPopup), "CanChooseDestination"), postfix: Hook(nameof(CanChoose)));
        h.Patch(AccessTools.Method(typeof(ContractOfferPopup), "CanStillDeliverToAcademy"), postfix: Hook(nameof(CanDeliver)));
        h.Patch(AccessTools.Method(typeof(ContractOfferPopup), "ResolveToAcademy"), postfix: Hook(nameof(ResolveDestination)));
        h.Patch(AccessTools.Method(typeof(ContractOfferPopup), "RefreshDestinationOptions"), postfix: Hook(nameof(ShowDestinations)));
        h.Patch(AccessTools.Method(typeof(ContractOfferPopup), "CreateOffer"), prefix: Hook(nameof(CheckPopup)), finalizer: Hook(nameof(RestoreDestination)));
        h.Patch(AccessTools.Method(typeof(ContractEngine), "CreateContractOffer"), prefix: Hook(nameof(CheckOffer)), finalizer: Hook(nameof(RestoreDestination)));
        h.Patch(AccessTools.Method(typeof(ContractEngine), "TryReplaceIncumbentStaff"), prefix: Hook(nameof(CheckArrival)), finalizer: Hook(nameof(End)));
        h.Patch(AccessTools.Method(typeof(ContractEngine), "CreateNewContractPlayer"), prefix: Hook(nameof(Begin)), finalizer: Hook(nameof(End)));
        h.Patch(AccessTools.Method(typeof(ContractEngine), "ResolveStaffPost"), prefix: Hook(nameof(ResolvePost)));
        h.Patch(AccessTools.Method(typeof(DataTeam), "AddUser"), prefix: Hook(nameof(AddToDestination)));
    }

    static bool Supported(DataUser user)
    {
        var staff = user?.TryCast<DataStaff>();
        return staff != null && (staff.Role == StaffRole.Coach || staff.Role == StaffRole.Psychologist || staff.Role == StaffRole.Physiotherapist);
    }

    static void CanChoose(DataUser __0, DataTeam __2, ref bool __result)
    {
        if (Supported(__0) && __2?.GetAcademyTeam() != null && __0.TeamId != __2.Id && __0.TeamId != __2.GetAcademyTeam().Id)
            __result = true;
    }

    static void CanDeliver(DataUser __0, bool __1, DataTeam __2, ref bool __result)
    {
        if (Supported(__0)) __result = __1 && __2?.GetAcademyTeam() != null;
    }

    static void ResolveDestination(ContractOfferPopup __instance, ref bool __result)
    {
        // Renewals have no destination picker. Keep academy staff in their own
        // squad rather than checking the occupied post in the parent club.
        var academy = GlobalValues.DataTeam?.GetAcademyTeam();
        if (Supported(__instance?._user) && academy != null && __instance._user.TeamId == academy.Id)
        {
            __result = true;
            return;
        }
        if (Supported(__instance?._user) && __instance._canChooseDestination)
            __result = __instance.IsAcademyDestinationChosen() && GlobalValues.DataTeam?.GetAcademyTeam() != null;
    }

    static void ShowDestinations(ContractOfferPopup __instance, bool __0)
    {
        var main = GlobalValues.DataTeam;
        var staff = __instance._user;
        bool canChoose = false;
        CanChoose(staff, main, ref canChoose);
        if (!canChoose || __instance._destinationDropdown == null || __instance._destinationContainer == null) return;

        var dropdown = __instance._destinationDropdown;
        __instance._canChooseDestination = true;
        __instance._destinationContainer.SetActive(true);
        string mainLabel = Local("Основной состав", "Main team");
        string academyLabel = Local("Академия", "Academy");
        int academyIndex = ContractOfferPopup.AcademyDestinationIndex;
        var labels = new Il2CppSystem.Collections.Generic.List<string>();
        labels.Add(academyIndex == 0 ? academyLabel : mainLabel);
        labels.Add(academyIndex == 0 ? mainLabel : academyLabel);
        dropdown.ClearOptions();
        dropdown.AddOptions(labels);
        dropdown.SetValueWithoutNotify(__0 ? academyIndex : 1 - academyIndex);
        dropdown.RefreshShownValue();
    }

    static bool CheckPopup(ContractOfferPopup __instance, out (string Candidate, DataTeam Team) __state)
    {
        __state = offerDestination;
        var staff = __instance._user;
        if (!Supported(staff)) return true;
        var main = GlobalValues.DataTeam;
        var destination = __instance.ResolveToAcademy() ? main?.GetAcademyTeam() : main;
        var incumbent = Incumbent(destination, staff);
        if (incumbent == null)
        {
            offerDestination = (staff.Id, destination);
            return true;
        }
        __instance.ShowWarning(Occupied(destination, main, incumbent));
        return false;
    }

    static bool CheckOffer(DataUser __0, ref bool __10, out (string Candidate, DataTeam Team) __state)
    {
        __state = offerDestination;
        if (!Supported(__0)) return true;
        var main = GlobalValues.DataTeam;
        var academy = main?.GetAcademyTeam();
        if (academy != null && __0.TeamId == academy.Id) __10 = true;
        var destination = __10 ? main?.GetAcademyTeam() : main;
        if (destination == null || Incumbent(destination, __0) != null) return false;
        offerDestination = (__0.Id, destination);
        return true;
    }

    static void RestoreDestination((string Candidate, DataTeam Team) __state) => offerDestination = __state;

    static string Occupied(DataTeam destination, DataTeam main, DataStaff incumbent)
    {
        string role = incumbent.Role switch
        {
            StaffRole.Coach => Local("тренера", "coach"),
            StaffRole.Psychologist => Local("психолога", "psychologist"),
            _ => Local("физиотерапевта", "physiotherapist")
        };
        return destination.Id == main.Id
            ? Local($"В основном составе уже занята должность {role}: {incumbent.Nick}.", $"The main team already has a {role}: {incumbent.Nick}.")
            : Local($"В академии уже занята должность {role}: {incumbent.Nick}.", $"The academy already has a {role}: {incumbent.Nick}.");
    }

    static string Local(string ru, string en) =>
        (ui.Static("Tr", "Culture") as System.Globalization.CultureInfo)?.TwoLetterISOLanguageName == "ru" ? ru : en;

    static void Begin(ContractOffer __0, out ContractOffer __state)
    {
        __state = activeOffer;
        activeOffer = __0;
    }

    static void End(ContractOffer __state) => activeOffer = __state;

    static bool CheckArrival(ContractOffer __0, DataStaff __1, out ContractOffer __state, ref bool __result)
    {
        Begin(__0, out __state);
        if (Incumbent(Destination(__1), __1) == null) return true;
        __result = false;
        return false;
    }

    static DataTeam Destination(DataUser user)
    {
        var offer = activeOffer;
        if (offer == null || offer.UserId != user?.Id || !Supported(user)) return null;
        var main = GlobalValues.DataTeam;
        if (main == null) return null;
        var academy = main?.GetAcademyTeam();
        if (offer.TeamInput != main.Id && offer.TeamInput != academy?.Id) return null;
        return offer.ToAcademy || offer.TeamInput == academy?.Id ? academy : main;
    }

    static bool ResolvePost(DataUser __0, ref DataStaff __1, ref ContractEngine.StaffPostVerdict __result)
    {
        var team = __0?.Id == offerDestination.Candidate ? offerDestination.Team : Destination(__0);
        if (team == null) return true;
        __1 = Incumbent(team, __0);
        __result = __1 == null ? ContractEngine.StaffPostVerdict.Free : ContractEngine.StaffPostVerdict.Blocked;
        return false;
    }

    static DataStaff Incumbent(DataTeam team, DataUser candidate)
    {
        if (team?.FullStaff == null || candidate?.TryCast<DataStaff>() is not DataStaff staff) return null;
        var role = staff.Role;
        foreach (var id in team.FullStaff)
        {
            var incumbent = DataBase<DataStaffs, DataStaff>.Get(id);
            if (incumbent != null && incumbent.Id != candidate.Id && incumbent.TeamId == team.Id && incumbent.Role == role)
                return incumbent;
        }
        return null;
    }

    static bool AddToDestination(DataTeam __instance, DataUser __0)
    {
        var destination = Destination(__0);
        if (destination == null || __instance.Id == destination.Id || __instance.Id != GlobalValues.TeamId) return true;
        destination.AddUser(__0);
        return false;
    }
}

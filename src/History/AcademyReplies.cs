using HarmonyLib;

namespace IamgriBetter.History;

internal static class AcademyReplies
{
    private static string academyId;

    internal static void Tick()
    {
        academyId = GlobalValues.DataTeam?.GetAcademyTeam()?.Id;
    }

    internal static void Attach(Harmony patches)
    {
        HarmonyMethod Hook(string name) => new(typeof(AcademyReplies), name);
        patches.Patch(AccessTools.Method(typeof(TalkContent), "AnswersOffered"), postfix: Hook(nameof(KeepNativeAnswers)));
        patches.Patch(AccessTools.Method(typeof(TalkContent), "Renew"), postfix: Hook(nameof(RestoreQuestion)));
        patches.Patch(AccessTools.Method(typeof(DataTalks), "IsHaveUnAnswerDialog"), postfix: Hook(nameof(RequireReply)));
        patches.Patch(AccessTools.Method(typeof(DataTalks), "CanBeAnswered", new[]{typeof(DataUser)}), postfix: Hook(nameof(AllowAcademy)));
    }

    private static void AllowAcademy(DataUser __0, ref bool __result)
    {
        if (IsAcademyStaff(__0)) __result = true;
    }

    private static void RequireReply(ref bool __result)
    {
        if (__result || DataTalks.Talks == null) return;
        foreach (var talk in DataTalks.Talks)
        {
            if (talk == null || !IsAcademyStaff(talk.User)) continue;
            var messages = talk.Messages;
            if (messages == null || messages.Count == 0) continue;
            var last = messages[messages.Count - 1];
            if (last?.Message?.Type == TypeMessage.QUESTION && last.UserId == talk.UserId &&
                TalkContent.AnswersOffered(last, talk.User)?.Count > 0) { __result = true; return; }
        }
    }

    private static bool IsAcademyStaff(DataUser user)
    {
        if (string.IsNullOrEmpty(academyId)) return false;
        var staff = user?.TryCast<DataStaff>();
        return staff != null && staff.Role is StaffRole.Coach or StaffRole.Psychologist or StaffRole.Physiotherapist
            && staff.TeamId == academyId;
    }

    // Old saves can contain real questions whose answer list was filtered for the academy.
    // Resolve their choices from the game's own dialogue table when the native list is empty.
    private static void KeepNativeAnswers(TalkMessage __0, DataUser __1, ref Il2CppSystem.Collections.Generic.List<ChatMessage> __result)
    {
        if (__0?.Message?.Type != TypeMessage.QUESTION || (__result?.Count ?? 0) != 0 || !IsAcademyStaff(__1)) return;
        var ids = __0.Message.NextMessagesId;
        if (ids == null) return;
        var choices = new Il2CppSystem.Collections.Generic.List<ChatMessage>();
        for (int index = 0; index < ids.Count; index++)
        {
            var option = DataChatDialogs.ReturnMessageById(__0.IdDialog, ids[index]);
            if (option != null && option.Type is TypeMessage.ANSWER_POSITIVE or TypeMessage.ANSWER_NEGATIVE or TypeMessage.ANSWER_NEUTRAL)
                choices.Add(option);
        }
        if (choices.Count > 0) __result = choices;
    }

    private static void RestoreQuestion(TalkContent __instance)
    {
        var talk = __instance._dialog;
        var messages = talk?.Messages;
        if (messages == null || messages.Count == 0 || !IsAcademyStaff(talk.User)) return;
        var question = messages[messages.Count - 1];
        if (question?.Message?.Type != TypeMessage.QUESTION || question.UserId != talk.UserId) return;

        var panel = __instance._answerButtons;
        if (panel == null || panel.gameObject.activeSelf) return;
        var choices = TalkContent.AnswersOffered(question, talk.User);
        if (choices == null || choices.Count == 0) return;
        talk.IsEnd = false;
        __instance._lastMessage = question;
        panel.gameObject.SetActive(true);
        panel.Init(__instance, choices);
    }
}






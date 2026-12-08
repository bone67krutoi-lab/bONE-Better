using System;
using System.Linq;


using HarmonyLib;

namespace IamgriBetter.History;

internal static class GameReleaseLeave
{
    const string QuestionId = "better-gta6-request";
    const string YesId = "better-gta6-yes";
    const string NoId = "better-gta6-no";
    const string StateId = "better-gta6-event:";
    static readonly string[] Requests = {
        "Здравствуйте, босс. Вышла GTA VI, игра, которую я ждал 13 лет. Могу ли я взять отпуск на пару дней, чтобы насладиться ей?",
        "Босс, сегодня вышла GTA VI! Я столько лет ждал этот день. Можно взять два дня отпуска? Потом вернусь к тренировкам.",
        "Здравствуйте! Хочу попросить два выходных: наконец вышла GTA VI. Очень хочется спокойно поиграть на релизе. Отпустите?",
        "Босс, есть небольшая просьба. Мы с друзьями ждали GTA VI целую вечность и договорились вместе встретить релиз. Можно мне два дня отпуска?",
        "Здравствуйте, босс. GTA VI уже можно запускать, а я до сих пор не верю, что дождался. Можно на пару дней уйти в отпуск и исполнить мечту?"
    };
    static readonly string[] RequestsEn = {
        "Hey boss, GTA VI is finally out — I've been waiting 13 years for this. Could I take a couple days off to enjoy it?",
        "Boss, GTA VI dropped today! Been waiting so many years for this day. Could I get two days of leave? I'll be right back at practice after.",
        "Hey! Can I ask for two days off? GTA VI is finally here and I'd love to play it calmly on release. Let me go?",
        "Boss, small favor: my friends and I waited an eternity for GTA VI and planned to play the launch together. Could I have two days off?",
        "Hey boss, GTA VI is live now and I still can't believe it's real. Can I take a couple days off to live the dream?"
    };

    internal static void Attach(Harmony h)
    {
        HarmonyMethod Hook(string name) => new(typeof(GameReleaseLeave), name);
        h.Patch(AccessTools.Method(typeof(TalkEventEngine), "NextDay"), postfix: Hook(nameof(Tick)));
        h.Patch(AccessTools.Method(typeof(TalkContent), "AnswersOffered"), prefix: Hook(nameof(Answers)));
        h.Patch(AccessTools.Method(typeof(TalkContent), "Renew"), postfix: Hook(nameof(RestoreButtons)));
        h.Patch(AccessTools.Method(typeof(TalkContent), "ClickAnswer"), prefix: Hook(nameof(Answer)));
        h.Patch(AccessTools.Method(typeof(TalkContent), "ClickIgnore"), prefix: Hook(nameof(ClickIgnore)));
        h.Patch(AccessTools.Method(typeof(DataTalks), "IgnoreTalk"), prefix: Hook(nameof(IgnoreQuestion)));
        h.Patch(AccessTools.Method(typeof(DataTalks), "CanBeAnswered", new[] { typeof(DataTalk) }), postfix: Hook(nameof(AllowQuestionTalk)));
        h.Patch(AccessTools.Method(typeof(DataTalks), "CanBeAnswered", new[] { typeof(DataUser) }), postfix: Hook(nameof(AllowQuestionAuthor)));
        h.Patch(AccessTools.Method(typeof(DataTalks), "IsHaveUnAnswerDialog"), postfix: Hook(nameof(SyncUnansweredDialog)));
        h.Patch(AccessTools.Method(typeof(TalkEventEngine), "CheckDialogResult"), prefix: Hook(nameof(NativeResult)));
    }

    static EntityStats State(string teamId)
    {
        string key = StateId + teamId;
        var state = DataBase<PlayerStatsDatabase, EntityStats>.Get(key);
        if (state == null) { state = new EntityStats(key); DataBase<PlayerStatsDatabase, EntityStats>.Add(state); }
        state._tournamentHistory ??= new();
        return state;
    }

    internal static void Tick()
    {
        var main = GlobalValues.DataTeam;
        if (GlobalValues.IsDefaultDB || main == null || string.IsNullOrEmpty(SlotController.CurrentSlot)) return;
        var day = new DateTime(GlobalValues.CurrentDate.Ticks).Date;
        ApplyReturnBonus(main, day);
        CloseStaleQuestions(day);
        if (day != new DateTime(2026, 11, 19)) return;
        var keys = State(main.Id)._tournamentHistory;
        if (keys.Contains("rolled")) return;
        var academy = main.GetAcademyTeam();
        var players = new[]{main, academy}.Where(t => t != null)
            .SelectMany(t => t.GetAllPlayers()?.ToArray() ?? Array.Empty<DataPlayer>())
            .Where(p => p != null && !p.Retired && (p.TeamId == main.Id || p.TeamId == academy?.Id))
            .DistinctBy(p => p.Id).Where(p => DataTalks.ReturnTalkByUser(p)?.IsEnd != false).ToArray();
        keys.Add("rolled");
        if (players.Length == 0 || UnityEngine.Random.value >= .60f) return;
        var player = players[UnityEngine.Random.Range(0, players.Length)];
        var talk = DataTalks.ReturnTalkByUser(player);
        if (talk == null) { talk = new DataTalk(player, TypeAuthor.PLAYER); DataTalks.Talks.Add(talk); }
        talk.Messages ??= new();
        var next = new Il2CppSystem.Collections.Generic.List<string>();
        next.Add(YesId); next.Add(NoId);
        var pool = ModLocale.Russian ? Requests : RequestsEn;
        talk.Messages.Add(new TalkMessage {
            Message = new ChatMessage(QuestionId, pool[UnityEngine.Random.Range(0, pool.Length)],
                next, TypeMessage.QUESTION, DialogSubject.technical_training_of_the_team),
            Date = GlobalValues.CurrentDate, UserId = player.Id, IsRead = false
        });
        talk.IsEnd = false;
        TalkEventEngine.Instance?.InvokeEvents();
    }

    static bool IsHandledForPlayer(string playerId)
    {
        string teamId = GlobalValues.DataTeam?.Id;
        if (string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(teamId)) return false;
        var entries = DataBase<PlayerStatsDatabase, EntityStats>.Get(StateId + teamId)?._tournamentHistory;
        if (entries == null) return false;
        return entries.Contains("answered|" + playerId) || entries.Contains("ignored|" + playerId);
    }

    static void MarkPlayerState(string prefix, string playerId)
    {
        string teamId = GlobalValues.DataTeam?.Id;
        if (string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(teamId)) return;
        var keys = State(teamId)._tournamentHistory;
        string marker = prefix + playerId;
        if (!keys.Contains(marker)) keys.Add(marker);
    }

    static bool TryGetOpenQuestion(DataTalk talk, out TalkMessage questionMsg)
    {
        questionMsg = null;
        if (talk?.Messages == null || talk.Messages.Count == 0) return false;
        if (IsHandledForPlayer(talk.UserId)) return false;
        TalkMessage pending = null;
        foreach (var msg in talk.Messages)
        {
            string id = msg?.Message?.Id;
            if (id == QuestionId) pending = msg;
            else if (id is YesId or NoId or "better-gta6-result" or "better-gta6-ignored") pending = null;
        }
        if (pending == null) return false;
        if (talk.IsEnd && talk.Messages[talk.Messages.Count - 1]?.Message?.Id != QuestionId) return false;
        questionMsg = pending;
        return true;
    }

    static bool IsQuestion(DataTalk talk) => TryGetOpenQuestion(talk, out _);

    static bool NativeResult(DataTalk __0) => !HasAnyGtaMarker(__0);

    static bool HasAnyGtaMarker(DataTalk talk)
    {
        if (talk?.Messages == null) return false;
        foreach (var msg in talk.Messages)
            if (msg?.Message?.Id == QuestionId) return true;
        return false;
    }

    static void AllowQuestionTalk(DataTalk __0, ref bool __result)
    {
        if (TryGetOpenQuestion(__0, out _)) __result = true;
    }

    static void AllowQuestionAuthor(DataUser __0, ref bool __result)
    {
        if (__result || __0 == null || DataTalks.Talks == null) return;
        foreach (var talk in DataTalks.Talks)
            if (talk != null && talk.UserId == __0.Id && TryGetOpenQuestion(talk, out _)) { __result = true; return; }
    }

    static void RestoreButtons(TalkContent __instance)
    {
        var talk = __instance?._dialog;
        if (talk == null || !TryGetOpenQuestion(talk, out var question)) return;
        talk.IsEnd = false;
        __instance._lastMessage = question;
        var panel = __instance._answerButtons;
        if (panel != null)
        {
            bool needsInit = !panel.gameObject.activeSelf || panel._answers == null || panel._answers.Count == 0
                || panel._answers[0]?._chatMessage?.Id is not (YesId or NoId);
            if (needsInit)
            {
                var choices = TalkContent.AnswersOffered(question, talk.User);
                if (choices != null && choices.Count > 0)
                {
                    panel.gameObject.SetActive(true);
                    panel.Init(__instance, choices);
                }
            }
        }
        __instance.RenewIgnoreButton(true);
    }

    static bool ClickIgnore(TalkContent __instance)
    {
        var talk = __instance?._dialog;
        if (!TryGetOpenQuestion(talk, out _)) return true;
        MarkPlayerState("ignored|", talk.UserId);
        DismissTalk(talk, addIgnoredNote: true);
        __instance._answerButtons?.HideAnswers();
        __instance.RenewIgnoreButton(false);
        __instance.Renew();
        __instance._window?.RenewLeftMessages();
        TalkEventEngine.Instance?.InvokeEvents();
        return false;
    }

    static bool IgnoreQuestion(DataTalk __0, ref bool __result)
    {
        if (!TryGetOpenQuestion(__0, out _)) return true;
        MarkPlayerState("ignored|", __0.UserId);
        DismissTalk(__0, addIgnoredNote: true);
        __result = true;
        TalkEventEngine.Instance?.InvokeEvents();
        return false;
    }

    static void SyncUnansweredDialog(ref bool __result)
    {
        if (DataTalks.Talks == null) return;
        bool hasOpenGta = false;
        bool hasOtherOpenQuestion = false;
        foreach (var talk in DataTalks.Talks)
        {
            if (talk == null) continue;
            if (TryGetOpenQuestion(talk, out _))
            {
                talk.IsEnd = false;
                hasOpenGta = true;
                continue;
            }
            if (!talk.IsEnd && HasAnyGtaMarker(talk))
                DismissTalk(talk);
            if (talk.IsEnd) continue;
            var msgs = talk.Messages;
            if (msgs == null || msgs.Count == 0) continue;
            var last = msgs[msgs.Count - 1]?.Message;
            if (last?.Type == TypeMessage.QUESTION && last.Id != QuestionId)
                hasOtherOpenQuestion = true;
        }
        if (hasOpenGta) { __result = true; return; }
        if (__result && !hasOtherOpenQuestion) __result = false;
    }

    static void DismissTalk(DataTalk talk, bool addIgnoredNote = false)
    {
        if (talk == null) return;
        if (talk.Messages != null)
            foreach (var message in talk.Messages)
                if (message != null) message.IsRead = true;
        if (addIgnoredNote && talk.Messages != null && !talk.IsEnd && talk.User is DataUser u)
        {
            talk.Messages.Add(new TalkMessage {
                Message = new ChatMessage("better-gta6-ignored", ModLocale.Pick("Без проблем, босс. Не буду отвлекать — готовлюсь к матчам.", "No problem, boss. Won't distract you — focusing on our matches."),
                    new(), TypeMessage.RESULT, DialogSubject.technical_training_of_the_team),
                Date = GlobalValues.CurrentDate, UserId = u.Id, IsRead = true
            });
        }
        talk.IsEnd = true;
    }

    static void CloseOpenQuestions()
    {
        if (DataTalks.Talks == null) return;
        bool changed = false;
        foreach (var talk in DataTalks.Talks)
        {
            if (talk == null || talk.IsEnd || !IsQuestion(talk)) continue;
            DismissTalk(talk);
            changed = true;
        }
        if (changed) TalkEventEngine.Instance?.InvokeEvents();
    }

    static void CloseStaleQuestions(DateTime day)
    {
        if (day <= new DateTime(2026, 11, 19)) return;
        CloseOpenQuestions();
    }

    static bool Answers(TalkMessage __0, ref Il2CppSystem.Collections.Generic.List<ChatMessage> __result)
    {
        if (__0?.Message?.Id != QuestionId) return true;
        __result = new();
        __result.Add(new ChatMessage(YesId, ModLocale.Pick("Хорошо, бери два дня отпуска. Отдохни и возвращайся к тренировкам.", "Alright, take two days off. Get some rest and come back to practice."), new(),
            TypeMessage.ANSWER_POSITIVE, DialogSubject.technical_training_of_the_team));
        __result.Add(new ChatMessage(NoId, ModLocale.Pick("Сейчас отпуск дать не могу. Поиграешь в свободное от тренировок время.", "Can't give leave right now. Play in your free time outside practice."), new(),
            TypeMessage.ANSWER_NEGATIVE, DialogSubject.technical_training_of_the_team));
        return false;
    }

    static bool Answer(TalkContent __instance, ChatMessage __0)
    {
        if (__0?.Id is not (YesId or NoId)) return true;
        var talk = __instance._dialog;
        if (talk == null || talk.IsEnd || !IsQuestion(talk)) return false;
        var player = talk.User?.TryCast<DataPlayer>();
        if (player == null) return false;
        bool accepted = __0.Id == YesId;
        var keys = State(GlobalValues.DataTeam.Id)._tournamentHistory;
        string marker = "answered|" + player.Id;
        if (!keys.Contains(marker))
        {
            keys.Add(marker);
            if (accepted)
            {
                // Keep PhysicalStatus Active so starting lineups and Major invites are never dropped.
                var start = new DateTime(GlobalValues.CurrentDate.Ticks).Date.AddDays(2);
                keys.Add($"boost|{player.Id}|{start.Ticks}|{start.AddDays(7).Ticks}");
            }
        }
        foreach (var message in talk.Messages) message.IsRead = true;
        talk.Messages.Add(new TalkMessage { Message = __0, Date = GlobalValues.CurrentDate, UserId = "", IsRead = true });
        talk.Messages.Add(new TalkMessage {
            Message = new ChatMessage("better-gta6-result", accepted ?
                ModLocale.Pick("Спасибо, босс! Залечу в пару каток после праков, к матчам буду в полном порядке.", "Thanks, boss! I'll hop in a couple games after scrims and be in top shape for matches.") :
                ModLocale.Pick("Понял, босс. Команда и турнир сейчас важнее — поиграю позже.", "Understood, boss. The team and tournament come first — I'll play later."),
                new(), TypeMessage.RESULT, DialogSubject.technical_training_of_the_team),
            Date = GlobalValues.CurrentDate, UserId = player.Id, IsRead = true
        });
        talk.IsEnd = true;
        __instance._answerButtons?.HideAnswers();
        __instance.RenewIgnoreButton(false);
        __instance.Renew();
        __instance._window?.RenewLeftMessages();
        TalkEventEngine.Instance?.InvokeEvents();
        return false;
    }

    static void ApplyReturnBonus(DataTeam main, DateTime day)
    {
        var entries = DataBase<PlayerStatsDatabase, EntityStats>.Get(StateId + main.Id)?._tournamentHistory;
        if (entries == null) return;
        // Form is the game's temporary match-performance state, not a player attribute.
        foreach (string entry in entries.ToArray())
        {
            if (!entry.StartsWith("boost|", StringComparison.Ordinal)) continue;
            var parts = entry.Split('|');
            if (parts.Length != 4 || !long.TryParse(parts[2], out long start) ||
                !long.TryParse(parts[3], out long end) || day.Ticks < start) continue;
            string applied = "boost-applied|" + parts[1] + "|" + start;
            if (entries.Contains(applied)) continue;
            var player = DataBase<DataPlayers, DataPlayer>.Get(parts[1]);
            if (player == null) continue;
            if (day.Ticks < end && (player.TeamId == main.Id || player.TeamId == main.GetAcademyTeam()?.Id))
                player.Form = Math.Min(100, player.Form + 10);
            entries.Add(applied);
        }
    }
}

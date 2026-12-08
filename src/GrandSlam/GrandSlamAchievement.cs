namespace IamgriGrandSlam;

public sealed record GrandSlamAchievement(string Id, string SourceKey, string WinnerTeamId, string WinnerName, int Race, int TeamGrandSlamCount, long Date, string CompletionTournamentId, string CompletionTournament, string[] WinningEvents, PrizeRecipient[] Recipients, long PrizeMoney, int TemplateVariant, bool UserTeam);

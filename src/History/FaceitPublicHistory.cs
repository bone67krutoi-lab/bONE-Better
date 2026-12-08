using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;
using UnityEngine;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private sealed record PublicMatch(DateTimeOffset Finished, string Competition, bool Won, int? Own, int? Opponent);
    private sealed record PublicProfile(int Elo, PublicMatch[] Matches);
    private sealed record PublicRequest(DateTime RetryAt, Task<PublicProfile> Task);
    private static readonly Dictionary<string, PublicRequest> publicHistory = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HttpClient faceitApi = new()
    {
        BaseAddress = new Uri("https://open.faceit.com/data/v4/"),
        Timeout = TimeSpan.FromSeconds(8)
    };
    private static Task<PublicProfile> pendingPublicProfile;

    private static PublicRequest GetPublicHistory(Player row)
    {
        if (!Aliases.TryGetValue(row.Nick, out string account)) return null;
        string key = Environment.GetEnvironmentVariable("FACEIT_API_KEY")?.Trim();
        if (string.IsNullOrEmpty(key)) return null;
        if (publicHistory.TryGetValue(account, out var cached) &&
            (!cached.Task.IsCompleted || cached.RetryAt > DateTime.UtcNow)) return cached;
        return publicHistory[account] = new PublicRequest(DateTime.UtcNow.AddMinutes(15), FetchPublicHistory(account, key));
    }

    private static async Task<PublicProfile> FetchPublicHistory(string account, string key)
    {
        try
        {
            using var player = await FaceitJson("players?game=cs2&nickname=" + Uri.EscapeDataString(account), key).ConfigureAwait(false);
            var root = player.RootElement;
            string id = root.GetProperty("player_id").GetString();
            if (!Guid.TryParse(id, out _) || !string.Equals(account, root.GetProperty("nickname").GetString(),
                StringComparison.OrdinalIgnoreCase)) return null;
            int elo = root.GetProperty("games").GetProperty("cs2").GetProperty("faceit_elo").GetInt32();
            var from = DateTimeOffset.UtcNow.AddYears(-5).ToUnixTimeSeconds();
            using var history = await FaceitJson($"players/{id}/history?game=cs2&from={from}&limit=50", key).ConfigureAwait(false);
            var matches = new List<PublicMatch>(50);
            foreach (var item in history.RootElement.GetProperty("items").EnumerateArray())
            {
                if (!item.TryGetProperty("finished_at", out var finished) || !finished.TryGetInt64(out long timestamp) ||
                    timestamp <= 0 || !item.TryGetProperty("results", out var result) || result.ValueKind != JsonValueKind.Object ||
                    !result.TryGetProperty("winner", out var winner) || string.IsNullOrEmpty(winner.GetString()) ||
                    !item.TryGetProperty("teams", out var teams) || teams.ValueKind != JsonValueKind.Object) continue;
                foreach (var team in teams.EnumerateObject())
                {
                    if (!team.Value.TryGetProperty("players", out var players) || players.ValueKind != JsonValueKind.Array ||
                        !players.EnumerateArray().Any(p => p.GetProperty("player_id").GetString() == id)) continue;
                    int? own = null, opponent = null;
                    if (result.TryGetProperty("score", out var score) && score.ValueKind == JsonValueKind.Object)
                        foreach (var entry in score.EnumerateObject())
                            if (entry.Value.TryGetInt32(out int value))
                            {
                                if (entry.Name == team.Name) own = value;
                                else opponent = value;
                            }
                    matches.Add(new PublicMatch(DateTimeOffset.FromUnixTimeSeconds(timestamp),
                        item.GetProperty("competition_name").GetString(), team.Name == winner.GetString(), own, opponent));
                    break;
                }
            }
            return new PublicProfile(elo, matches.OrderByDescending(m => m.Finished).Take(30).ToArray());
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
        catch (JsonException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (KeyNotFoundException) { return null; }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    private static async Task<JsonDocument> FaceitJson(string path, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await faceitApi.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
    }

    private static float DrawPublicHistory(GameObject content, Player row, bool ru, float width, float y)
    {
        var request = GetPublicHistory(row);
        if (request == null) return y;
        var task = request.Task;
        var profile = task.Status == TaskStatus.RanToCompletion ? task.Result : null;
        string title = ru ? "Матчи на FACEIT" : "FACEIT matches";
        if (profile?.Elo > 0) title += " · " + profile.Elo.ToString("N0", LadderNumber) + " Elo";
        Draw(content, "PublicHistory", title, 0, y, width, 32, 17, true);
        y += 36;
        if (profile == null || profile.Matches.Length == 0)
        {
            if (!task.IsCompleted) pendingPublicProfile = task;
            string status = !task.IsCompleted ? (ru ? "Загрузка истории" : "Loading match history")
                : profile == null ? (ru ? "История FACEIT сейчас недоступна" : "FACEIT history unavailable")
                : (ru ? "В профиле нет завершённых матчей CS2" : "No completed CS2 matches");
            Draw(content, "PublicStatus", status, 0, y, width, 24, 13, false, ProfileMuted);
            return y + 32;
        }
        foreach (var match in profile.Matches)
        {
            LadderFill(content, "FaceitMatchDivider", 0, y, width, 1, ProfileEdge);
            Draw(content, "FaceitResult", match.Won ? "W" : "L", 4, y, 28, 36, 13, true, match.Won ? Green : Red);
            string score = match.Own.HasValue && match.Opponent.HasValue ? $"{match.Own} : {match.Opponent}" : "—";
            Draw(content, "FaceitScore", score, 40, y, 64, 36, 14, true);
            Draw(content, "FaceitCompetition", match.Competition ?? "CS2", 112, y, Mathf.Max(36, width - 212), 36, 13, false);
            Draw(content, "FaceitDate", match.Finished.ToLocalTime().ToString("dd.MM.yyyy"),
                width - 92, y, 92, 36, 12, false, ProfileMuted, TMPro.TextAlignmentOptions.MidlineRight);
            y += 36;
        }
        return y;
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace IamgriBetter.History;

internal static class VrsFeed
{
    internal sealed record Standing(int Rank, string Team, int Points);
    internal sealed record Snapshot(DateTime Date, string Source, Standing[] Teams);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 12_000_000 };
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly Regex HltvDate = new(@"Valve global ranking on ([A-Z][a-z]+ \d{1,2})(?:st|nd|rd|th)?\s*,\s+(\d{4})", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    private static readonly Regex HltvRow = new(@"#\s*(\d{1,4})\s+([^#]{1,110}?)\s*\(\s*([\d, ]+)\s+Valve points\s*\)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    private static readonly Regex HtmlTags = new(@"<script\b[^>]*>.*?</script>|<style\b[^>]*>.*?</style>|<[^>]+>", RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(1));
    private static readonly Regex MarkdownImages = new(@"!\[[^\]]*\]\([^)]*\)", RegexOptions.None, TimeSpan.FromSeconds(1));
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.None, TimeSpan.FromSeconds(1));
    internal static string HltvUrl(DateTime day) => "https://www.hltv.org/valve-ranking/teams/" +
        day.ToString("yyyy/MMMM/d", English).ToLowerInvariant();

    internal static async Task<Snapshot> Download(DateTime today, string citoKey, string sharedFeed = null, Action<string> onStatus = null)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(55));
        for (int offset = 0; offset <= 6 && !limit.IsCancellationRequested; offset++)
        {
            DateTime candidate = today.Date.AddDays(-offset);
            if (offset > 0)
                onStatus?.Invoke(ModLocale.Pick($"База VRS за {today:dd.MM.yyyy} пока недоступна — собираю за {candidate:dd.MM.yyyy}…", $"VRS database for {today:dd.MM.yyyy} is unavailable — fetching {candidate:dd.MM.yyyy}…"));
            var snapshot = await TryDownloadDay(candidate, today.Date, citoKey, sharedFeed, limit.Token).ConfigureAwait(false);
            if (snapshot != null) return snapshot;
        }
        throw new InvalidOperationException(ModLocale.Pick($"VRS за {today:dd.MM.yyyy} и предыдущие дни пока недоступен.", $"VRS for {today:dd.MM.yyyy} and recent days is currently unavailable."));
    }

    private static async Task<Snapshot> TryDownloadDay(DateTime candidate, DateTime today, string citoKey, string sharedFeed, CancellationToken overall)
    {
        string day = candidate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        DateTime minDate = candidate.AddDays(-6);
        if (Uri.TryCreate(sharedFeed, UriKind.Absolute, out var feedUri) && feedUri.Scheme == Uri.UriSchemeHttps)
        {
            using var step = LinkedTimeout(overall, 8);
            var shared = await LoadJson(feedUri, candidate, mirror: false, step.Token).ConfigureAwait(false);
            if (shared != null) return shared;
        }
        try
        {
            using var step = LinkedTimeout(overall, 8);
            using var response = await Http.GetAsync(HltvUrl(candidate), step.Token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var table = ParseHltvRange(await response.Content.ReadAsStringAsync(step.Token).ConfigureAwait(false), minDate, today);
                if (table != null) return table;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or RegexMatchTimeoutException) { }
        try
        {
            using var step = LinkedTimeout(overall, 12);
            using var response = await Http.GetAsync("https://r.jina.ai/" + HltvUrl(candidate), step.Token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var table = ParseHltvRange(await response.Content.ReadAsStringAsync(step.Token).ConfigureAwait(false), minDate, today);
                if (table != null) return table;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or RegexMatchTimeoutException) { }
        using (var step = LinkedTimeout(overall, 8))
        {
            var archive = await LoadJson(new Uri($"https://api.csapi.de/rankings/?date={day}"), candidate, mirror: true, step.Token).ConfigureAwait(false);
            if (archive != null) return archive;
        }
        if (!string.IsNullOrWhiteSpace(citoKey))
        {
            try
            {
                using var step = LinkedTimeout(overall, 8);
                var table = await DownloadCito(candidate, citoKey.Trim(), step.Token).ConfigureAwait(false);
                if (table != null) return table;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or FormatException) { }
        }
        return null;
    }

    private static CancellationTokenSource LinkedTimeout(CancellationToken overall, int seconds)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(overall);
        cts.CancelAfter(TimeSpan.FromSeconds(seconds));
        return cts;
    }

    private static async Task<Snapshot> LoadJson(Uri uri, DateTime date, bool mirror, CancellationToken token)
    {
        try
        {
            using var response = await Http.GetAsync(uri, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
            return ParseDailyJson(json.RootElement, date, mirror);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    internal static Snapshot ParseDailyJson(JsonElement json, DateTime date, bool mirror)
    {
        string day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("date", out var actual)
            || actual.ValueKind != JsonValueKind.String || actual.GetString() != day
            || !json.TryGetProperty(mirror ? "rankings" : "teams", out var teamList)
            || teamList.ValueKind != JsonValueKind.Array || teamList.GetArrayLength() is < 20 or > 2000)
            return null;
        var ranked = new List<Standing>();
        foreach (var team in teamList.EnumerateArray())
        {
            if (team.ValueKind != JsonValueKind.Object || !team.TryGetProperty("rank", out var rank)
                || rank.ValueKind != JsonValueKind.Number || !rank.TryGetInt32(out int rankValue) || rankValue < 1
                || !team.TryGetProperty("points", out var points) || points.ValueKind != JsonValueKind.Number
                || !points.TryGetInt32(out int pointValue) || pointValue is < 1 or > 3000
                || !team.TryGetProperty(mirror ? "name" : "team", out var name) || name.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(name.GetString()) || name.GetString().Length > 120) return null;
            ranked.Add(new Standing(rankValue, name.GetString(), pointValue));
        }
        if (ranked.Min(team => team.Rank) != 1) return null;
        var table = ranked.OrderBy(team => team.Rank).Select((team, i) => team with { Rank = i + 1 }).ToArray();
        return Build(date, mirror ? "CSAPI (HLTV)" : "bONE Better", table.ToList());
    }

    private static async Task<Snapshot> DownloadCito(DateTime date, string key, CancellationToken token)
    {
        const int pageSize = 100;
        string day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var teams = new List<Standing>();
        int total = 0;
        for (int offset = 0; offset == 0 || offset < total; offset += pageSize)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://api.citoapi.com/api/v1/cs2/rankings/vrs?date={day}&limit={pageSize}&offset={offset}");
            request.Headers.Add("x-api-key", key);
            using var response = await Http.SendAsync(request, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            using var page = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
            if (!TryReadCitoPage(page.RootElement, day, teams, out int pageTotal) ||
                pageTotal is < 20 or > 2000 || (total > 0 && total != pageTotal) ||
                teams.Count != Math.Min(offset + pageSize, pageTotal)) return null;
            total = pageTotal;
        }
        var result = Build(date, "Cito API", teams);
        return result?.Teams.Length == total ? result : null;
    }

    internal static bool TryReadCitoPage(JsonElement page, string day, List<Standing> teams, out int total)
    {
        total = 0;
        if (!page.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True ||
            !page.TryGetProperty("meta", out var meta) || !meta.TryGetProperty("rankingDate", out var actual) ||
            actual.GetString() != day || !meta.TryGetProperty("total", out var count) || !count.TryGetInt32(out total) ||
            !page.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return false;
        foreach (var row in data.EnumerateArray())
        {
            if (!row.TryGetProperty("rank", out var rank) || !rank.TryGetInt32(out int rankValue) ||
                !row.TryGetProperty("points", out var points) || !points.TryGetInt32(out int pointValue) ||
                !row.TryGetProperty("teamName", out var name) || string.IsNullOrWhiteSpace(name.GetString()))
                return false;
            teams.Add(new Standing(rankValue, name.GetString(), pointValue));
        }
        return true;
    }

    internal static Snapshot ParseHltv(string htmlOrText, DateTime date) =>
        ParseHltvRange(htmlOrText, date.Date, date.Date);

    internal static Snapshot ParseHltvRange(string htmlOrText, DateTime minDate, DateTime maxDate)
    {
        if (string.IsNullOrWhiteSpace(htmlOrText) || htmlOrText.Length > 12_000_000) return null;
        string stripped = MarkdownImages.Replace(WebUtility.HtmlDecode(HtmlTags.Replace(htmlOrText, " ")), " ");
        string text = Spaces.Replace(stripped, " ");
        var heading = HltvDate.Match(text);
        if (!heading.Success || !DateTime.TryParseExact(heading.Groups[1].Value + " " + heading.Groups[2].Value,
                "MMMM d yyyy", English, DateTimeStyles.None, out var actual)) return null;
        if (actual.Date < minDate.Date || actual.Date > maxDate.Date) return null;
        var teams = new List<Standing>();
        foreach (Match row in HltvRow.Matches(text, heading.Index + heading.Length))
            if (int.TryParse(row.Groups[1].Value, out int rank) &&
                int.TryParse(row.Groups[3].Value.Replace(",", "").Replace(" ", ""), out int points))
                teams.Add(new Standing(rank, row.Groups[2].Value.Trim(), points));
        return Build(actual.Date, "HLTV", teams);
    }

    private static Snapshot Build(DateTime date, string source, List<Standing> teams)
    {
        var table = teams.Where(t => t.Rank > 0 && t.Points is > 0 and <= 3000)
            .GroupBy(t => t.Rank).Select(g => g.First()).OrderBy(t => t.Rank).ToArray();
        return table.Length >= 20 && table[0].Rank == 1 ? new Snapshot(date, source, table) : null;
    }
}


using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IamgriGrandSlam;
using UnityEngine;
using Issue = IamgriBetter.History.PlayerAutographs.Issue;

namespace IamgriBetter.History;

internal sealed class StickerPortrait
{
    private readonly string key;
    private readonly IDictionary sprites;
    private readonly HashSet<string> queued;
    private readonly float deadline;
    private static MethodInfo faceOfMethod;
    private static readonly string[] PreferredClubs = {
        "NAVI", "Spirit", "Vitality", "MOUZ", "G2", "FaZe", "FURIA", "Falcons", "VP",
        "Aurora", "BetBoom", "PARI", "Liquid", "Astralis", "Fnatic", "The MongolZ", "100 Thieves", "HEROIC", "NiP", "ENCE"
    };

    internal Sprite Sprite { get; private set; }
    internal bool IsPending { get; private set; }
    internal object NativeChoice { get; private set; }

    private StickerPortrait(string key, IDictionary sprites, HashSet<string> queued)
    {
        this.key = key;
        this.sprites = sprites;
        this.queued = queued;
        deadline = Time.unscaledTime + 15f;
        Poll();
    }

    internal void Poll()
    {
        Sprite = sprites[key] as Sprite;
        IsPending = Sprite == null && Time.unscaledTime < deadline && queued.Contains(key);
    }

    private static bool TryResolveHead(EmSkinUi ui, DataPlayer player, IDictionary photos,
        out object head, out string headId, out float headX, out HashSet<string> kits, out string[] picked)
    {
        head = null; headId = null; headX = 1f; kits = null; picked = Array.Empty<string>();
        var who = ui.Call("PhotoSwap", "Find", player);
        if (who != null)
        {
            headId = EmSkinUi.Field<string>(who, "Head");
            if (string.IsNullOrEmpty(headId)) return false;
            head = photos[headId];
            if (head == null)
            {
                string suffix = "__" + player.Nick;
                string alternate = photos.Keys.Cast<string>().FirstOrDefault(id =>
                    id.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
                if (alternate == null) return false;
                headId = alternate;
                head = photos[alternate];
            }
            kits = EmSkinUi.Field<HashSet<string>>(who, "Kits");
            picked = EmSkinUi.Field<string[]>(who, "Picked") ?? Array.Empty<string>();
            headX = EmSkinUi.Field<float>(who, "HeadX");
            return head != null;
        }
        if (!TesterPlayers.IsTester(player) && player.IsCustomPhoto) return false;
        var psType = ui.Type("PhotoSwap");
        if (faceOfMethod == null || faceOfMethod.DeclaringType != psType)
            faceOfMethod = HarmonyLib.AccessTools.Method(psType, "FaceOf", new[] { typeof(DataPlayer) });
        if (faceOfMethod?.Invoke(null, new object[] { player }) is not string faceId || string.IsNullOrEmpty(faceId))
            return false;
        headId = faceId;
        head = photos[faceId];
        return head != null;
    }

    internal static StickerPortrait Request(EmSkinUi ui, DataPlayer player, Issue issue, string clubName,
        string jersey = null, Type nativeChoiceType = null, bool immediate = false)
    {
        if (player == null) return null;
        try
        {
            if (ui.Call("PhotoSwap", "Ready") is not true ||
                ui.Static("PhotoSwap", "_photos") is not IDictionary photos ||
                ui.Static("PhotoSwap", "_clubs") is not IDictionary clubs ||
                !TryResolveHead(ui, player, photos, out var head, out var headId, out var headX, out var kits, out var picked))
                return null;

            object donor = null;
            object exact = null;
            var team = string.IsNullOrEmpty(issue.Club) ? null : DataBase<DataTeams, DataTeam>.Get(issue.Club);
            if (team == null && string.IsNullOrEmpty(clubName) && !string.IsNullOrEmpty(jersey) && TesterPlayers.IsTester(player))
            {
                donor = photos[jersey];
            }
            else
            {
                string nick = team == null ? null : ui.Call("HomeData", "Nick", team) as string;
                var editionClub = HistoryRules.TeamKey(clubName ?? "");
                string club = editionClub.Length == 0 ? null : clubs.Keys.Cast<string>().FirstOrDefault(name => HistoryRules.TeamKey(name) == editionClub);
                club ??= nick == null ? null : ui.Call("PhotoSwap", "KitClub", team, nick) as string;
                club ??= clubName;
                var donors = ClubDonors(clubs, photos, club);
                if (donors.Length == 0) return null;

                // Use an existing shot when the library has this player in the edition's jersey.
                exact = photos[club + "__" + issue.Nick] ?? photos[club + "__" + player.Nick];
                if (exact == null && kits?.Contains(club) == true && donors.Contains(headId, StringComparer.OrdinalIgnoreCase))
                    exact = head;
                if (jersey != null) exact = null;
                if (exact != null)
                {
                    head = exact;
                    headX = 1f;
                }
                donor = jersey == null ? exact ?? ui.Call("PhotoSwap", "DonorFor", head, picked, club, donors)
                    : donors.Contains(jersey, StringComparer.OrdinalIgnoreCase) ? photos[jersey] : null;
            }
            if (donor == null ||
                ui.Static("PhotoSwap", "_sprites") is not IDictionary sprites ||
                ui.Static("PhotoSwap", "_queued") is not HashSet<string> queued)
                return null;

            string key = EmSkinUi.Field<string>(head, "Id") + ">" + EmSkinUi.Field<string>(donor, "Id");
            if (exact != null) key = "sticker:" + key;
            if (sprites[key] is not Sprite sprite || sprite == null)
            {
                if (immediate || (issue.Date != default && jersey == null && nativeChoiceType == null))
                    ui.Call("PhotoSwap", "SpriteOf", head, donor, headX, key);
                else
                    Enqueue(ui, queued, key, head, donor, headX);
            }
            var result = new StickerPortrait(key, sprites, queued);
            if (nativeChoiceType != null)
                result.NativeChoice = Activator.CreateInstance(nativeChoiceType, head, donor, headX);
            return result;
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Stickers] Jersey portrait: " + ex.Message);
            return null;
        }
    }

    private static string[] ClubDonors(IDictionary clubs, IDictionary photos, string club)
    {
        if (string.IsNullOrWhiteSpace(club)) return Array.Empty<string>();
        var usual = clubs[club] as string[] ?? Array.Empty<string>();
        if (usual.Any(id => photos[id] is { } photo && EmSkinUi.Field<bool>(photo, "Body")))
            return usual;
        // A club can have individual cutouts even when EMSkin has fewer than
        // two usable entries in its donor table and omits the club entirely.
        string key = HistoryRules.TeamKey(club);
        return photos.Keys.Cast<string>().Where(id =>
        {
            int divider = id.IndexOf("__", StringComparison.Ordinal);
            return divider > 0 && HistoryRules.TeamKey(id[..divider]) == key &&
                photos[id] is { } photo && EmSkinUi.Field<bool>(photo, "Body");
        }).ToArray();
    }

    internal static string[] Jerseys(EmSkinUi ui, DataPlayer player, DataTeam team)
    {
        if (player == null || ui.Call("PhotoSwap", "Ready") is not true ||
            ui.Static("PhotoSwap", "_clubs") is not IDictionary clubs ||
            ui.Static("PhotoSwap", "_photos") is not IDictionary photos)
            return Array.Empty<string>();
        bool isTester = TesterPlayers.IsTester(player);
        if (team == null && !isTester) return Array.Empty<string>();
        if (!TryResolveHead(ui, player, photos, out _, out _, out _, out _, out _))
            return Array.Empty<string>();

        if (team != null)
        {
            var nick = ui.Call("HomeData", "Nick", team) as string;
            var kit = ui.Call("PhotoSwap", "KitClub", team, nick) as string;
            var donors = ClubDonors(clubs, photos, kit);
            return donors.Where(id => photos[id] is { } photo && EmSkinUi.Field<bool>(photo, "Body"))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddClub(string clubKey)
        {
            if (clubs[clubKey] is not string[] clubDonors) return;
            foreach (string id in clubDonors)
                if (photos[id] is { } photo && EmSkinUi.Field<bool>(photo, "Body") && seen.Add(id))
                    result.Add(id);
        }
        foreach (string preferred in PreferredClubs) AddClub(preferred);
        foreach (string other in clubs.Keys.Cast<string>().OrderBy(k => k, StringComparer.OrdinalIgnoreCase)) AddClub(other);
        return result.ToArray();
    }

    private static void Enqueue(EmSkinUi ui, HashSet<string> queued, string key, object head, object donor, float headX)
    {
        if (queued.Contains(key)) return;
        var jobType = ui.Type("PhotoSwap").GetNestedType("Job", BindingFlags.NonPublic);
        var jobs = ui.Static("PhotoSwap", "_prep");
        if (jobType == null || jobs == null) return;
        var job = Activator.CreateInstance(jobType, nonPublic: true);
        EmSkinUi.Set(job, "P", head);
        EmSkinUi.Set(job, "D", donor);
        EmSkinUi.Set(job, "HeadX", headX);
        EmSkinUi.Set(job, "Key", key);
        ui.CallOn(jobs, "Enqueue", job);
        queued.Add(key);
    }
}





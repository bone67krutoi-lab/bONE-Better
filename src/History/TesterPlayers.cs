using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class TesterPlayers
{
    internal sealed record Entry(string Nick, string Name, string Surname, int Age, string Country, string Role, bool HighIgl = false, string OriginalNick = null)
    {
        internal string Id => "bone-tester-" + (OriginalNick ?? Nick).ToLowerInvariant();
    }
    internal static readonly Entry[] Roster = {
        new("one1s","Daniil","Sokolov",17,"Russia","AWPer"),
        new("darkness","Mathieu","Ball",14,"Russia","AWPer"),
        new("ErikmiT","Erik","Aleksandrovich",17,"Ukraine","Entry"),
        new("molonty","Vlad","Savelev",16,"Russia","AWPer"),
        new("t3trv3drv","Stepan","Shirokov",17,"Russia","IGL AWPer"),
        new("Sh1vy","Danil","Burmaldenko",15,"Ukraine","AWPer"),
        new("Sakotis","Vaidas","Radzevičius",19,"Lithuania","Lurker"),
        new("Bethow1n","Egor","Kopitov",14,"Russia","Lurker"),
        new("adikq","Kirill","Dekart",16,"Ukraine","Entry"),
        new("sh11z","Mark","Krestov",15,"Russia","Entry"),
        new("Koll","Ilya","Frantsuzov",18,"Russia","IGL"),
        new("slayer","Danil","Yabloko",16,"Ukraine","Rifler"),
        new("Slipyyy","Stepan","Senichev",13,"Russia","AWPer"),
        new("Veter","Oleg","Begun",13,"Kazakhstan","IGL"),
        new("hame","Michael","Grusha",17,"Belarus","Lurker"),
        new("lololopoi","Maksim","Timofeev",18,"Russia","AWPer"),
        new("bONE","Vadim","Kalashnikov",16,"Russia","Entry"),
        new("assez","Vladimir","Koval",13,"Russia","Rifler"),
        new("glebovski89","Gleb","Becker",15,"Russia","Entry"),
        new("dak1az","Daniil","Kazakov",18,"Russia","Rifler"),
        new("svetzup","Makar","Solovyev",17,"Belarus","IGL"),
        new("bl0b1","Matvey","Osipov",16,"Russia","AWPer"),
        new("pango","Daniil","Bubenko",19,"Russia","IGL"),
        new("Kiosk","Boris","Bakin",15,"Russia","Rifler"),
        new("rawe","Vladislav","Kartamov",19,"Moldova","Entry"),
        new("DifouZi","Stas","Kondratev",17,"Russia","AWPer"),
        new("seffyxxx","Andrey","Shalyminov",18,"Russia","IGL"),
        new("taini-","Sem","Ovchinnikov",16,"Russia","Support",OriginalNick: "3picN1nja"),
        new("R1chard3","Egor","Postnikov",19,"Russia","Lurker"),
        new("4Tuna","Mark","Gusarov",17,"Russia","IGL"),
        new("Kinki","Vlad","Morozov",16,"Russia","AWPer"),
        new("Arlertjo","Roman","Budchenko",19,"Russia","Rifler"),
        new("seventyl","Alexander","Smirnov",17,"Russia","IGL"),
        new("Pon","Ponovich","Ponpon",13,"Uzbekistan","AWPer"),
        new("CKseNON","Semen","Voronkov",14,"Russia","IGL Support"),
        new("plek1n","Ivan","Plekinchuk",17,"Ukraine","Rifler"),
        new("kartax","Goga","Gogvarin",14,"Kazakhstan","AWPer"),
        new("sanw0o","Bogdan","Parfenyuk",18,"Ukraine","AWPer"),
        new("cyreal","Aleksandr","Shumskiy",18,"Russia","IGL"),
        new("sunshine","Kirill","Barygin",16,"Russia","Rifler"),
        new("gavnopidr","Dementiy","Ginetalyevich",19,"Russia","Support"),
        new("Kred1t","Sanya","Fateev",14,"Russia","Entry"),
        new("sod1al","Dmitriy","Sokolov",17,"Russia","Rifler"),
        new("iNto","Rasul","Gubaydullin",16,"Russia","Rifler"),
        new("granchh","Vladislav","Granch",19,"Belarus","AWPer"),
        new("Nawicc","Stanislav","Poloskov",17,"Russia","Rifler Support"),
        new("koch","True","Bratan",18,"Nigeria","Entry"),
        new("fyptrap","Aleksey","Kozhalo",20,"Belarus","Rifler"),
        new("SANYA_DOLBAEB","Sanya","Fake",16,"Sri Lanka","Rifler"),
        new("horison43","Mykola","Piderson",17,"Ukraine","IGL"),
        new("ciell11","Kai","Richter",18,"Canada","Entry"),
        new("J3min1","Nikolay","Deminov",19,"Belarus","Lurker"),
        new("mira","Mikhail","Rimskiy",17,"United Kingdom","IGL Lurker",true)
    };

    static float nextCheck;
    static bool restoringNick;

    internal static bool IsTester(DataPlayer player) =>
        player?.Id?.StartsWith("bone-tester-", StringComparison.Ordinal) == true;

    internal static void Attach(EmSkinUi ui, Harmony patches)
    {
        var regens = ui.Type("Regens");
        if (regens == null) return;
        var unique = AccessTools.Method(regens, "UniqueNick", new[] { typeof(DataPlayer) });
        if (unique != null)
            patches.Patch(unique, prefix: new HarmonyMethod(typeof(TesterPlayers), nameof(SkipTesterUniqueNick)));
        var repairNicks = AccessTools.Method(regens, "RepairNicks", new[] { typeof(bool) });
        if (repairNicks != null)
            patches.Patch(repairNicks, postfix: new HarmonyMethod(typeof(TesterPlayers), nameof(RestoreTesterNicks)));
        var setNick = AccessTools.PropertySetter(typeof(DataUser), "Nick");
        if (setNick != null)
            patches.Patch(setNick, prefix: new HarmonyMethod(typeof(TesterPlayers), nameof(GuardTesterNickWrite)));
    }

    static bool SkipTesterUniqueNick(DataPlayer __0) => !IsTester(__0);

    static bool GuardTesterNickWrite(DataUser __instance)
    {
        if (restoringNick || __instance == null) return true;
        var player = __instance.TryCast<DataPlayer>();
        return !IsTester(player);
    }

    static void RestoreTesterNicks()
    {
        foreach (var row in Roster)
        {
            string id = row.Id;
            var existing = DataBase<DataPlayers, DataPlayer>.Get(id);
            if (existing != null && !string.Equals(existing.Nick, row.Nick, StringComparison.Ordinal))
            {
                restoringNick = true;
                try { existing.Nick = row.Nick; }
                finally { restoringNick = false; }
            }
        }
    }

    internal static void Tick(EmSkinUi ui)
    {
        if (UnityEngine.Time.unscaledTime < nextCheck || CalendarController.IsDayBeingComputed ||
            ui.Static("Day", "Running") is true) return;
        nextCheck = UnityEngine.Time.unscaledTime + 2;
        bool menu = ui.Call("DatabaseKeeper", "MenuIdle") is true;
        bool home = MainWindows.Instance?._currentWindowName == "home";
        if (!menu && !home) return;
        var players = DataBase<DataPlayers, DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
        if (players == null || players.Count == 0) return;
        if(ui.Static("PhotoSwap","_region") is System.Collections.IDictionary regions && !regions.Contains("Tajikistan") && regions.Contains("Kazakhstan")) regions["Tajikistan"]=regions["Kazakhstan"];
        int added = 0;
        foreach (var row in Roster)
        {
            string id = row.Id;
            var existing = DataBase<DataPlayers, DataPlayer>.Get(id)
                ?? (row.Nick == "ErikmiT" ? DataBase<DataPlayers, DataPlayer>.Get("bone-tester-w666") : null);
            if (existing != null)
            {
                bool fixedStats = EnsureRandomizedAttributes(ui, existing, row);
                Repair(existing, row, fixedStats || string.IsNullOrEmpty(existing.TeamId));
                MarkEntry(ui, existing, row);
                continue;
            }
            var player = new DataPlayer(true) {
                Id = id, Nick = row.Nick, Name = row.Name, Surname = row.Surname, Country = row.Country,
                BirthDate = new Il2CppSystem.DateTime(2026 - row.Age, 1, 1),
                TeamId = "", Retired = false, WillRetire = false, Form = 50, IsMale = true
            };
            player.PhysicalStatus = new PhysicalStatus(player);
            player.MentalStatus ??= new MentalStatus(MentalStatusType.Calm);
            player.Attributes = new Attributes();
            player.FillAttributes();
            // Roll once on creation; never reset a saved player's development.
            player.SetAuthoredPotentialForCurrentAge(NextRange(Random.Shared, .60f, .95f));
            EnsureRandomizedAttributes(ui, player, row);
            if (row.HighIgl)
            {
                player.Attributes.SetValue(AttributeType.Leader, NextRange(Random.Shared, 15f, 19f), true, true);
                player.Attributes.SetValue(AttributeType.Tactic, NextRange(Random.Shared, 14f, 18f), true, true);
            }
            Repair(player, row, restoreRole: true);
            DataBase<DataPlayers, DataPlayer>.Add(player);
            if (DataBase<PlayerStatsDatabase, EntityStats>.Get(id) == null)
                DataBase<PlayerStatsDatabase, EntityStats>.Add(new EntityStats(id));
            MarkEntry(ui, player, row);
            added++;
        }

        if (added > 0) BetterPlugin.Instance.Log.LogInfo($"[Better/Testers] Added {added} free-agent players; stable identities retained on reload.");
    }

    static bool EnsureRandomizedAttributes(EmSkinUi ui, DataPlayer player, Entry row)
    {
        if (player == null) return false;
        if (player.Attributes == null)
        {
            player.Attributes = new Attributes();
            player.FillAttributes();
        }
        var attrs = player.Attributes;
        if (attrs == null) return false;
        float min = float.MaxValue, max = float.MinValue;
        bool invalid = false;
        for (int i = 0; i < 20; i++)
        {
            float v = 0f;
            try { v = attrs.GetValue((AttributeType)i); } catch { }
            if (!float.IsFinite(v) || v < 0f || v > 20f) invalid = true;
            if (v < min) min = v;
            if (v > max) max = v;
        }
        // Legacy imports sometimes contain normalized 0..1 values rather than
        // the game's 0..20 scale. Repair that broken profile once, retaining
        // normal saved attributes and their subsequent training progress.
        if (!invalid && max > 1.5f && (max - min) > 0.5f) return false;

        var rng = Random.Shared;
        float baseTier = 9f + (float)rng.NextDouble() * 6f;
        bool isAwper = row.Role.Contains("AWPer", StringComparison.OrdinalIgnoreCase);
        bool isIgl = row.Role.Contains("IGL", StringComparison.OrdinalIgnoreCase);
        bool isEntry = row.Role.Contains("Entry", StringComparison.OrdinalIgnoreCase);
        bool isLurker = row.Role.Contains("Lurker", StringComparison.OrdinalIgnoreCase);
        for (int i = 0; i < 20; i++)
        {
            float val = i switch
            {
                0 => baseTier + NextRange(rng, isEntry || isAwper ? 2f : 0f, 4f), // Skill
                1 => isAwper ? baseTier + NextRange(rng, 2.5f, 5f) : NextRange(rng, 4f, 11f), // Awp
                2 => isAwper ? NextRange(rng, 8f, 14f) : baseTier + NextRange(rng, 1f, 4f), // Rifle
                3 => baseTier + NextRange(rng, -1f, 3.5f), // Pistol
                4 => baseTier + NextRange(rng, -1f, 3f), // Grenades
                5 => baseTier + NextRange(rng, isLurker || isEntry ? 1f : -1.5f, 3.5f), // Creativity
                6 => baseTier + NextRange(rng, isLurker || isAwper ? 1f : -1.5f, 3.5f), // Clutch
                7 => baseTier + NextRange(rng, isIgl ? 2.5f : -2f, isIgl ? 5f : 2.5f), // Tactic
                8 => isIgl ? baseTier + NextRange(rng, 2.5f, 5f) : NextRange(rng, 6f, 13f), // Leader
                9 => baseTier + NextRange(rng, isIgl ? 1.5f : -1f, 3.5f), // Teamwork
                13 => NextRange(rng, 8f, 18f), // StressResistance
                15 => baseTier + NextRange(rng, isAwper || isEntry ? 1f : -1f, 3.5f), // Reaction
                16 => baseTier + NextRange(rng, isAwper || isLurker ? 0.5f : -1f, 3f), // Eyesight
                _ => NextRange(rng, 8f, 18f)
            };
            float clamped = (float)Math.Round(Math.Clamp(val, 1f, 20f));
            try { attrs.SetValue((AttributeType)i, clamped, true, true); } catch { }
        }
        try { ui.Call("RoleStars", "Forget", player.Pointer); } catch { }
        return true;
    }

    static float NextRange(Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    static void Repair(DataPlayer player, Entry row, bool restoreRole)
    {
        if (player.TeamId == "-") player.TeamId = "";
        if (!string.Equals(player.Nick, row.Nick, StringComparison.Ordinal))
        {
            restoringNick = true;
            try { player.Nick = row.Nick; }
            finally { restoringNick = false; }
        }
        if (player.Name != row.Name || player.Surname != row.Surname || player.Country != row.Country)
        {
            player.Name = row.Name;
            player.Surname = row.Surname;
            player.Country = row.Country;
            player.BirthDate = new Il2CppSystem.DateTime(2026 - row.Age, 1, 1);
            restoreRole = true;
        }
        if (restoreRole)
        {
            var mainRole = row.Role.Contains("AWPer", StringComparison.OrdinalIgnoreCase)
                ? PlayerMainRole.AWPer : PlayerMainRole.Rifler;
            var secRole = row.Role.Contains("Lurker", StringComparison.OrdinalIgnoreCase)
                ? PlayerSecondaryRole.Lurker : row.Role.Contains("Support", StringComparison.OrdinalIgnoreCase)
                    ? PlayerSecondaryRole.Support : PlayerSecondaryRole.None;
            bool isIgl = row.Role.Contains("IGL", StringComparison.OrdinalIgnoreCase);
            if (player.MainRole != mainRole) player.SetMainRole(mainRole);
            if (player.SecondaryRole != secRole) player.SetSecondaryRole(secRole);
            if (player.IsIGL != isIgl) player.SetIGL(isIgl);
        }
        if (string.IsNullOrEmpty(player.Biography)) player.Biography = "Тестер iamgri мода";
        if (player.Contract == null) player.Contract = new MemberContract(player) { IsContract = false };
        if (player.PhotoKey?.Contains("Jaguaro_official_photo", StringComparison.OrdinalIgnoreCase) == true || player.IsCustomPhoto) return;
        player.PhotoKey = "Jaguaro_official_photo_" + player.Id;
        ImageLoader.RecordedSprites?.Remove(ImageLoader.RecordedKey(ImageLoaderType.PLAYER, player.Id));
        player.IsCustomPhoto = false;
    }
    static void MarkEntry(EmSkinUi ui, DataPlayer player, Entry row)
    {
        if (row.Role != "Entry" || GlobalValues.IsDefaultDB || string.IsNullOrEmpty(SlotController.CurrentSlot)) return;
        var stats = DataBase<PlayerStatsDatabase, EntityStats>.Get(player.Id);
        if (stats == null) return;
        var keys = stats._tournamentHistory ??= new();
        if (keys.Contains("bone-tester-entry")) return;
        ui.Call("RolePrefs", "UserEntry", player, true);
        keys.Add("bone-tester-entry");
    }}










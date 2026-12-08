using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace IamgriBetter.History;

internal static class KollCaster
{
    private const string PreferredKey = "bONE.Koll.Preferred";
    private const int KollId = 10000;
    private static InGameCaster asset;
    private static int recordingCount;
    private static AudioSource voiceSource;
    private static float voiceStarts, voiceEnds, nextMix;
    private static readonly Dictionary<int, (AudioSource Source, float Original, float Applied)> Ducked = new();
    private static bool failed;
    private static IntPtr lastSpeaker;
    private static float lastSpokenAt;
    private static readonly Dictionary<IntPtr, float> RecentClips = new();
    private static readonly Dictionary<string,string> NativeLines = new()
    {
        ["info"] = "match_intro",
        ["eco_round"] = "eco_start",
        ["force_round"] = "force_buy",
        ["pistol_round"] = "pistol_start",
        ["knife_kill"] = "knife_kill",
        ["t_triple_kill"] = "triple_kill",
        ["ct_triple_kill"] = "triple_kill",
        ["t_triple_kill_pistol"] = "triple_kill",
        ["ct_triple_kill_pistol"] = "triple_kill",
        ["t_pistol_ace"] = "ace",
        ["ct_pistol_ace"] = "ace",
        ["glock_pistol_ace"] = "ace",
        ["usp_pistol_headshot_ace"] = "ace",
        ["awp_ace"] = "ace",
        ["ak_ace"] = "ace",
        ["m4a1_ace"] = "ace",
        ["pistol_quad_headshots"] = "four_kill",
        ["second_half"] = "halftime",
        ["overtime"] = "overtime",
        ["matchpoint"] = "match_point",
        ["beginning_first_map_b03"] = "map_start",
        ["beginning_first_map_b05"] = "map_start",
        ["end_first_map_b03"] = "map_end",
        ["end_first_map_b05"] = "map_end"
    };

    internal static void Attach(Harmony harmony)
    {
        HarmonyMethod Hook(string name) => new(typeof(KollCaster), name);
        harmony.Patch(AccessTools.Method(typeof(InGameCasterPlayer), nameof(InGameCasterPlayer.SelectCaster)), prefix: Hook(nameof(Select)));
        harmony.Patch(AccessTools.Method(typeof(InGameCasterPlayer), nameof(InGameCasterPlayer.PlaySound)), prefix: Hook(nameof(AllowMatchClip)));
        harmony.Patch(AccessTools.Method(typeof(SimUi), nameof(SimUi.OnCasterPlayLine)), prefix: Hook(nameof(RefreshBroadcast)));
        harmony.Patch(AccessTools.Method(typeof(SetupCasterUi), nameof(SetupCasterUi.Show)), postfix: Hook(nameof(Show)));
        harmony.Patch(AccessTools.Method(typeof(SetupCasterUi), nameof(SetupCasterUi.OnCasterSetupFinished)), postfix: Hook(nameof(AddRow)));
        harmony.Patch(AccessTools.Method(typeof(SetupCasterUi), nameof(SetupCasterUi.SetupCaster)), postfix: Hook(nameof(UpdateSelected)));
        harmony.Patch(AccessTools.Method(typeof(SetupCasterUi), nameof(SetupCasterUi.PlayRandomLine), Type.EmptyTypes), prefix: Hook(nameof(PreviewSelected)));
        harmony.Patch(AccessTools.Method(typeof(CasterSelectItemUi), nameof(CasterSelectItemUi.OnSelect)), prefix: Hook(nameof(SelectRow)));
        harmony.Patch(AccessTools.Method(typeof(CasterSelectItemUi), nameof(CasterSelectItemUi.OnCheck)), prefix: Hook(nameof(CheckRow)));
        harmony.Patch(AccessTools.Method(typeof(CasterSelectItemUi), nameof(CasterSelectItemUi.OnPlay)), prefix: Hook(nameof(PreviewRow)));
        KollMatchLines.Attach(harmony);
    }

    private static bool EnsureAsset()
    {
        if (failed) return false;
        if (asset != null) return true;
        try
        {
            asset = BuildAsset();
            return true;
        }
        catch (Exception ex)
        {
            failed = true;
            BetterPlugin.Instance.Log.LogWarning("[Better/Koll] " + ex);
            return false;
        }
    }

    private static void Show(SetupCasterUi __instance, bool __0)
    {
        if (__0) AddRow(__instance);
    }

    private static void AddRow(SetupCasterUi __instance)
    {
        if (__instance.casterPlayer == null || __instance.casterSelectItem_prefab == null || __instance.allCastersHolder == null ||
            __instance.allCastersHolder.Find("KollCasterRow") != null || !EnsureAsset()) return;

        var row = UnityEngine.Object.Instantiate(__instance.casterSelectItem_prefab, __instance.allCastersHolder);
        row.name = "KollCasterRow";
        row.setupCasterUi = __instance;
        row.currentNo = KollId;
        row.Setup(asset.iconSprite, asset.displayName, asset.lang);
        row.isChecked = PlayerPrefs.GetInt(PreferredKey, 0) != 0;
        row.checkedGo?.SetActive(row.isChecked);
        row.loadingGo?.SetActive(false);
        row.gameObject.SetActive(true);
        UpdateSelected(__instance);
    }

    private static bool Select(InGameCasterPlayer __instance, int __0, Il2CppSystem.Action __1)
    {
        if (__0 != KollId && (__0 != -1 || PlayerPrefs.GetInt(PreferredKey, 0) == 0)) return true;
        if (!EnsureAsset()) return true;

        __instance.currentCaster = asset;
        __instance.casterNo = KollId;
        __instance.requestedCasterNo = KollId;
        if (__instance.casterSource == null) __instance.InitAudioSource();
        __1?.Invoke();
        return false;
    }

    private static void RefreshBroadcast(SimUi __instance)
    {
        if (!IsSelected(__instance.casterPlayer)) return;
        if (__instance.casterImg != null) __instance.casterImg.sprite = asset.iconSprite;
        if (__instance.casterNameTxt != null) __instance.casterNameTxt.text = asset.displayName;
    }

    private static bool AllowMatchClip(InGameCasterPlayer __instance, AudioClip __0, float __1, string __3)
    {
        if (string.IsNullOrEmpty(__3) || __0 == null || !IsSelected(__instance)
            || !__0.name.StartsWith("Koll/", StringComparison.Ordinal)) return true;

        if (lastSpeaker != __instance.Pointer)
        {
            lastSpeaker = __instance.Pointer;
            lastSpokenAt = float.NegativeInfinity;
            RecentClips.Clear();
        }

        float now = Time.unscaledTime;
        if (now < lastSpokenAt || RecentClips.TryGetValue(__0.Pointer, out float used) && now - used < 45f)
            return false;

        voiceSource = __instance.casterSource;
        voiceStarts = now + Math.Max(0, __1);
        voiceEnds = voiceStarts + __0.length + .2f;
        RecentClips[__0.Pointer] = now;
        lastSpokenAt = now + Math.Max(0, __1) + Math.Max(3.5f, __0.length + 0.6f);
        return true;
    }

    private static bool SelectRow(CasterSelectItemUi __instance)
    {
        if (__instance.currentNo != KollId) return true;
        var ui = __instance.setupCasterUi;
        ui.casterPlayer.SelectCaster(KollId);
        UpdateSelected(ui);
        if (ui.simUi != null) RefreshBroadcast(ui.simUi);
        BetterPlugin.Instance.Log.LogInfo("[Better/Koll] Selected for the match.");
        return false;
    }

    private static void UpdateSelected(SetupCasterUi __instance)
    {
        if (!IsSelected(__instance.casterPlayer)) return;
        __instance.currentCasterNo = KollId;
        __instance.casterImg.sprite = asset.iconSprite;
        __instance.casterNameTxt.text = asset.displayName;
        __instance.countryLoader.Init(asset.lang, ImageLoaderType.FLAG);
    }

    private static bool CheckRow(CasterSelectItemUi __instance)
    {
        if (__instance.currentNo != KollId) return true;
        __instance.isChecked = !__instance.isChecked;
        __instance.checkedGo?.SetActive(__instance.isChecked);
        PlayerPrefs.SetInt(PreferredKey, __instance.isChecked ? 1 : 0);
        PlayerPrefs.Save();
        return false;
    }

    private static bool PreviewRow(CasterSelectItemUi __instance)
    {
        if (__instance.currentNo != KollId) return true;
        Preview(__instance.setupCasterUi.casterPlayer);
        return false;
    }

    private static bool PreviewSelected(SetupCasterUi __instance)
    {
        if (!IsSelected(__instance.casterPlayer)) return true;
        Preview(__instance.casterPlayer);
        return false;
    }

    private static void Preview(InGameCasterPlayer player)
    {
        if (!EnsureAsset()) return;
        if (player.casterSource == null) player.InitAudioSource();
        var choices = asset.clipsData[UnityEngine.Random.Range(0, recordingCount)].clips;
        var clip = choices[UnityEngine.Random.Range(0, choices.Length)];
        voiceSource = player.casterSource;
        voiceStarts = Time.unscaledTime;
        voiceEnds = voiceStarts + clip.length + .2f;
        player.PlaySound(clip, 0, true, null, -1);
        BetterPlugin.Instance.Log.LogInfo("[Better/Koll] Preview requested: " + clip.name);
    }
    internal static bool IsSelected(InGameCasterPlayer player) =>
        player != null && asset != null && player.currentCaster == asset && !player.recordedLinesOnly;

    private static InGameCaster BuildAsset()
    {
        var assembly = typeof(KollCaster).Assembly;
        using var buffer = new MemoryStream();
        using (var picture = assembly.GetManifestResourceStream("Koll.avatar.jpg"))
            picture.CopyTo(buffer);
        var texture = new Texture2D(2,2);
        if (!ImageConversion.LoadImage(texture,buffer.ToArray(),true))
            throw new InvalidDataException("Koll avatar could not be decoded.");
        var icon = Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));
        using var archive = new ZipArchive(assembly.GetManifestResourceStream("Koll.voice.zip"),ZipArchiveMode.Read);
        var clips = new Dictionary<string,List<AudioClip>>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            if (entry.Length > 4_000_000 || entry.FullName != entry.Name || !entry.Name.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))
                continue;
            string stem = Path.GetFileNameWithoutExtension(entry.Name);
            int separator = stem.LastIndexOf('_');
            if (separator <= 0 || !int.TryParse(stem[(separator + 1)..], out int variant) || variant < 1) continue;
            string name = stem[..separator];
            if (!clips.TryGetValue(name, out var variants)) clips[name] = variants = new();
            variants.Add(ReadClip(stem,entry));
        }
        if (clips.Count == 0) throw new InvalidDataException("Koll voice pack is empty.");
        var records = new List<InGameCasterData>();
        foreach (var clip in clips) records.Add(Line("koll_"+clip.Key,clip.Value));
        foreach (var line in NativeLines)
            if (clips.TryGetValue(line.Value,out var clip)) records.Add(Line(line.Key,clip));
        var result = ScriptableObject.CreateInstance<InGameCaster>();
        result.name = "Koll_InGameCaster";
        result.displayName = "Koll";
        result.lang = "Russia";
        result.iconSprite = icon;
        result.clipsData = new Il2CppReferenceArray<InGameCasterData>(records.ToArray());
        recordingCount = clips.Count;
        BetterPlugin.Instance.Log.LogInfo($"[Better/Koll] Loaded {clips.Values.Sum(group => group.Count)} recordings in {clips.Count} situations.");
        return result;
    }

    private static InGameCasterData Line(string id, List<AudioClip> clips) => new()
    {
        lineId = id,
        clips = new Il2CppReferenceArray<AudioClip>(clips.ToArray())
    };

    private static AudioClip ReadClip(string name, ZipArchiveEntry entry)
    {
        using var contents = new MemoryStream();
        using (var input = entry.Open()) input.CopyTo(contents);
        contents.Position = 0;
        using var wave = new BinaryReader(contents);
        if (wave.ReadUInt32() != 0x46464952 || wave.ReadUInt32() + 8L > contents.Length || wave.ReadUInt32() != 0x45564157)
            throw new InvalidDataException("Invalid WAV: "+entry.Name);
        int channels = 0, rate = 0;
        byte[] pcm = null;
        while (contents.Position + 8 <= contents.Length)
        {
            uint chunk = wave.ReadUInt32();
            int size = wave.ReadInt32();
            long end = contents.Position + size;
            if (size < 0 || end > contents.Length) throw new InvalidDataException("Invalid WAV chunk: "+entry.Name);
            if (chunk == 0x20746d66 && size >= 16)
            {
                ushort format = wave.ReadUInt16();
                channels = wave.ReadUInt16();
                rate = wave.ReadInt32();
                contents.Position += 6;
                if (format != 1 || wave.ReadUInt16() != 16)
                    throw new InvalidDataException("Expected 16-bit PCM: "+entry.Name);
            }
            if (chunk == 0x61746164) pcm = wave.ReadBytes(size);
            contents.Position = end + (size & 1);
        }
        if (channels is < 1 or > 2 || rate <= 0 || pcm == null || pcm.Length == 0 || pcm.Length % (2 * channels) != 0)
            throw new InvalidDataException("Invalid WAV payload: "+entry.Name);
        var samples = new float[pcm.Length / 2];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (short)(pcm[2*i] | pcm[2*i+1]<<8) / 32768f;
        NormalizeSpeech(samples, channels, rate);
        var clip = AudioClip.Create("Koll/"+name,samples.Length/channels,channels,rate,false);
        if (!clip.SetData(samples,0)) throw new InvalidOperationException("Could not load "+entry.Name);
        return clip;
    }
    private static void NormalizeSpeech(float[] samples, int channels, int rate)
    {
        double energy = 0;
        int active = 0;
        foreach (float sample in samples)
            if (Math.Abs(sample) > .01f) { energy += sample * sample; active++; }
        if (active == 0) return;
        float gain = (float)Math.Clamp(.20 / Math.Sqrt(energy / active), 1, 8);
        int frames = samples.Length / channels;
        int lookAhead = Math.Max(1, rate / 200);
        var peaks = new float[frames];
        for (int frame = 0; frame < frames; frame++)
            for (int channel = 0; channel < channels; channel++)
                peaks[frame] = Math.Max(peaks[frame], Math.Abs(samples[frame * channels + channel]) * gain);
        var queue = new int[frames];
        int head = 0, tail = 0, scanned = 0;
        float limiting = 1;
        float release = 1 - (float)Math.Exp(-1.0 / (rate * .08));
        for (int frame = 0; frame < frames; frame++)
        {
            int end = Math.Min(frames - 1, frame + lookAhead);
            while (scanned <= end)
            {
                while (tail > head && peaks[queue[tail - 1]] <= peaks[scanned]) tail--;
                queue[tail++] = scanned++;
            }
            while (tail > head && queue[head] < frame) head++;
            float target = Math.Min(1, .95f / Math.Max(.0001f, peaks[queue[head]]));
            limiting = target < limiting ? target : limiting + (target - limiting) * release;
            for (int channel = 0; channel < channels; channel++)
                samples[frame * channels + channel] *= gain * limiting;
        }
    }

    internal static void MixTick()
    {
        float now = Time.unscaledTime;
        bool speaking = voiceSource != null && now >= voiceStarts && now <= voiceEnds && voiceSource.isPlaying;
        if (!speaking)
        {
            foreach (var entry in Ducked.Values)
                if (entry.Source != null && Math.Abs(entry.Source.volume - entry.Applied) < .001f)
                    entry.Source.volume = entry.Original;
            Ducked.Clear();
            return;
        }
        if (now < nextMix) return;
        nextMix = now + .25f;
        foreach (var source in UnityEngine.Object.FindObjectsOfType<AudioSource>())
        {
            if (source == null || source == voiceSource || !source.isPlaying) continue;
            int id = source.GetInstanceID();
            if (Ducked.ContainsKey(id)) continue;
            float original = source.volume;
            float applied = original * .45f;
            Ducked[id] = (source, original, applied);
            source.volume = applied;
        }
    }}



using System;
using System.Collections;
using System.Runtime.InteropServices;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class FlagRecovery
{
    private const int Width = 192;
    private const int Height = 128;
    private static Sprite tajikSprite;
    private static Texture2D tajikTexture;
    private static byte[] tajikRgba;
    private static GCHandle tajikPin;
    private static EmSkinUi ui;

    internal static bool IsTajikistan(string country)
    {
        if (string.IsNullOrWhiteSpace(country)) return false;
        string trimmed = country.Trim();
        return string.Equals(trimmed, "Tajikistan", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "TJK", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "TJ", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Таджикистан", StringComparison.OrdinalIgnoreCase);
    }

    internal static void Attach(EmSkinUi bridge, Harmony patches)
    {
        ui = bridge;
        EnsureSprite();
        ClearStaleCache();

        var init = AccessTools.Method(typeof(ImageLoader), nameof(ImageLoader.Init),
            new[] { typeof(string), typeof(ImageLoaderType), typeof(bool) });
        if (init != null)
            patches.Patch(init, postfix: new HarmonyMethod(typeof(FlagRecovery), nameof(AfterImageLoaderInit)));

        var flagsInit = AccessTools.Method(typeof(Flags), nameof(Flags.Init), new[] { typeof(string) });
        if (flagsInit != null)
            patches.Patch(flagsInit, postfix: new HarmonyMethod(typeof(FlagRecovery), nameof(AfterFlagsInit)));
    }

    internal static Sprite TajikistanSprite()
    {
        EnsureSprite();
        return tajikSprite;
    }

    private static void AfterImageLoaderInit(ImageLoader __instance, string __0, ImageLoaderType __1)
    {
        if (__instance == null || __1 != ImageLoaderType.FLAG || !IsTajikistan(__0)) return;
        Sprite sp = TajikistanSprite();
        if (sp == null) return;
        try
        {
            if (__instance._logo != null)
            {
                __instance._logo.sprite = sp;
                __instance._logo.enabled = true;
            }
            __instance.SetSprite(sp);
        }
        catch { }
        try
        {
            var recorded = ImageLoader.RecordedSprites;
            string key = ImageLoader.RecordedKey(ImageLoaderType.FLAG, __0);
            if (recorded != null && !string.IsNullOrEmpty(key)) recorded[key] = sp;
        }
        catch { }
    }

    private static void AfterFlagsInit(Flags __instance, string __0)
    {
        if (__instance == null || !IsTajikistan(__0)) return;
        Sprite sp = TajikistanSprite();
        if (sp == null) return;
        try
        {
            var image = __instance.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = sp;
                image.enabled = true;
            }
        }
        catch { }
    }

    private static void ClearStaleCache()
    {
        try
        {
            if (ui?.Static("LogoKit", "_cache") is IDictionary cache)
            {
                int flagType = (int)ImageLoaderType.FLAG;
                foreach (string name in new[] { "Tajikistan", "TJK", "TJ", "Таджикистан" })
                    cache.Remove(flagType + ":" + name);
            }
            var recorded = ImageLoader.RecordedSprites;
            if (recorded != null)
            {
                foreach (string name in new[] { "Tajikistan", "TJK", "TJ", "Таджикистан" })
                {
                    string key = ImageLoader.RecordedKey(ImageLoaderType.FLAG, name);
                    if (!string.IsNullOrEmpty(key) && recorded.ContainsKey(key)) recorded.Remove(key);
                }
            }
        }
        catch { }
    }

    private static void EnsureSprite()
    {
        if (tajikSprite != null && tajikTexture != null) return;
        tajikRgba = BuildPixels();
        if (!tajikPin.IsAllocated) tajikPin = GCHandle.Alloc(tajikRgba, GCHandleType.Pinned);
        tajikTexture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = "flag-tajikistan",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        tajikTexture.LoadRawTextureData(tajikPin.AddrOfPinnedObject(), tajikRgba.Length);
        tajikTexture.Apply(false, false);
        tajikSprite = Sprite.Create(tajikTexture, new Rect(0, 0, Width, Height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
        tajikSprite.name = "flag-tajikistan";
        tajikSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
    }

    private static byte[] BuildPixels()
    {
        // Unity Texture2D RGBA32 stores rows bottom-to-top: green bottom 2/7, white middle 3/7, red top 2/7.
        byte[] pixels = new byte[Width * Height * 4];
        int bottomEnd = (Height * 2 + 3) / 7;     // ~37 px
        int topStart = Height - bottomEnd;         // ~91 px
        for (int y = 0; y < Height; y++)
        {
            byte r, g, b;
            if (y < bottomEnd) { r = 0; g = 102; b = 0; }
            else if (y < topStart) { r = 255; g = 255; b = 255; }
            else { r = 204; g = 0; b = 0; }
            int row = y * Width * 4;
            for (int x = 0; x < Width; x++)
            {
                int i = row + x * 4;
                pixels[i] = r; pixels[i + 1] = g; pixels[i + 2] = b; pixels[i + 3] = 255;
            }
        }

        // Gold crown + 7-star arc centered in the white stripe.
        float cx = Width * 0.5f;
        float cy = Height * 0.5f;
        FillRect(pixels, (int)cx - 12, (int)cy - 10, (int)cx + 12, (int)cy - 6, 248, 195, 0);
        FillRect(pixels, (int)cx - 10, (int)cy - 5, (int)cx + 10, (int)cy + 1, 248, 195, 0);
        FillRect(pixels, (int)cx - 2, (int)cy + 2, (int)cx + 2, (int)cy + 7, 248, 195, 0);
        FillRect(pixels, (int)cx - 9, (int)cy + 1, (int)cx - 5, (int)cy + 4, 248, 195, 0);
        FillRect(pixels, (int)cx + 5, (int)cy + 1, (int)cx + 9, (int)cy + 4, 248, 195, 0);

        for (int s = -3; s <= 3; s++)
        {
            double angle = s * 0.34;
            int sx = (int)Math.Round(cx + Math.Sin(angle) * 20.0);
            int sy = (int)Math.Round(cy + 1.0 + Math.Cos(angle) * 16.0);
            FillDisc(pixels, sx, sy, 2, 248, 195, 0);
        }
        return pixels;
    }

    private static void FillRect(byte[] pixels, int x0, int y0, int x1, int y1, byte r, byte g, byte b)
    {
        for (int y = Math.Max(0, y0); y <= Math.Min(Height - 1, y1); y++)
        for (int x = Math.Max(0, x0); x <= Math.Min(Width - 1, x1); x++)
        {
            int i = (y * Width + x) * 4;
            pixels[i] = r; pixels[i + 1] = g; pixels[i + 2] = b; pixels[i + 3] = 255;
        }
    }

    private static void FillDisc(byte[] pixels, int cx, int cy, int radius, byte r, byte g, byte b)
    {
        int rr = radius * radius;
        for (int dy = -radius; dy <= radius; dy++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            if (dx * dx + dy * dy > rr) continue;
            int x = cx + dx, y = cy + dy;
            if (x < 0 || x >= Width || y < 0 || y >= Height) continue;
            int i = (y * Width + x) * 4;
            pixels[i] = r; pixels[i + 1] = g; pixels[i + 2] = b; pixels[i + 3] = 255;
        }
    }
}

using System;
using System.Runtime.InteropServices;
using BepInEx.Configuration;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class WinterSnowOverlay
{
    private const int FlakeCount = 58;
    private const int TextureSize = 48;
    internal static ConfigEntry<bool> Enabled;

    private struct Flake
    {
        public Image Img;
        public RectTransform Rect;
        public float X;
        public float Y;
        public float Size;
        public float SpeedY;
        public float DriftX;
        public float SwayAmp;
        public float SwayFreq;
        public float Phase;
        public float Alpha;
    }

    private static EmSkinUi ui;
    private static GameObject root;
    private static Canvas layerCanvas;
    private static CanvasGroup group;
    private static RectTransform hostRect;
    private static Flake[] flakes;
    private static Sprite flakeSprite;
    private static Texture2D flakeTexture;
    private static byte[] flakeRgba;
    private static GCHandle flakePin;
    private static float fade;
    private static IntPtr boundCanvasPtr;
    private static float seededW, seededH;

    internal static void Initialize(ConfigFile config)
    {
        Enabled = config.Bind("Appearance", "WinterSnow", true,
            "Show smooth falling snow in the main menu and career menus (hidden during match simulation).");
    }

    internal static void BindCore(EmSkinUi bridge)
    {
        ui = bridge;
        boundCanvasPtr = IntPtr.Zero;
    }

    internal static void Tick()
    {
        if (Enabled == null || !Enabled.Value || !TryGetMenuCanvas(out var targetCanvas))
        {
            Hide();
            return;
        }
        EnsureOverlay(targetCanvas);
        if (root == null || hostRect == null) return;

        Rect bounds = targetCanvas.GetComponent<RectTransform>() is RectTransform tr && tr.rect.width > 100f
            ? tr.rect : hostRect.rect;
        float w = Math.Max(640f, bounds.width);
        float h = Math.Max(480f, bounds.height);

        if (!root.activeSelf)
        {
            root.SetActive(true);
            fade = 0f;
            SeedPositions(w, h);
        }
        else if (Math.Abs(w - seededW) > 32f || Math.Abs(h - seededH) > 32f)
        {
            SeedPositions(w, h);
        }

        float dt = Math.Min(0.05f, Math.Max(0f, Time.unscaledDeltaTime));
        fade = Math.Min(1f, fade + dt * 2.2f);
        if (group != null) group.alpha = fade;

        float now = Time.unscaledTime;

        for (int i = 0; i < flakes.Length; i++)
        {
            ref Flake f = ref flakes[i];
            if (f.Rect == null) continue;
            f.Y -= f.SpeedY * dt;
            f.X += (f.DriftX + Mathf.Sin(now * f.SwayFreq + f.Phase) * f.SwayAmp) * dt;

            if (f.Y < -f.Size * 1.5f)
            {
                f.Y = h + f.Size * 1.5f;
                f.X = NextRange(0f, w);
            }
            if (f.X < -24f) f.X += w + 48f;
            else if (f.X > w + 24f) f.X -= w + 48f;

            f.Rect.anchoredPosition = new Vector2(f.X, f.Y);
        }
    }

    private static bool TryGetMenuCanvas(out Canvas canvas)
    {
        canvas = null;
        if (ui == null || BatchDayPace.Running || CalendarController.IsDayBeingComputed) return false;
        try
        {
            if (ui.Static("LoadingCover", "Up") is true) return false;
        }
        catch { }

        string scene = "";
        try { scene = SceneManager.GetActiveScene().name ?? ""; } catch { }
        if (scene.IndexOf("Match", StringComparison.OrdinalIgnoreCase) >= 0) return false;

        try
        {
            if (ui.Static("MainMenuPage", "_ui") is GameObject menu && menu != null && menu.activeInHierarchy)
            {
                canvas = menu.GetComponentInParent<Canvas>()?.rootCanvas;
                return canvas != null;
            }
        }
        catch { }

        try
        {
            var mw = MainWindows.Instance;
            if (mw != null && mw.gameObject.activeInHierarchy)
            {
                if (IsMatchScreenOpen()) return false;
                canvas = mw.GetComponentInParent<Canvas>()?.rootCanvas;
                return canvas != null;
            }
        }
        catch { }

        return false;
    }

    private static bool IsMatchScreenOpen()
    {
        try
        {
            if (ui.Static("BroadcastHud", "_root") is GameObject hud && hud != null && hud.activeInHierarchy) return true;
            if (ui.Static("MatchPausePage", "_root") is GameObject pause && pause != null && pause.activeInHierarchy) return true;
            if (ui.Static("PostMatch", "_root") is GameObject post && post != null && post.activeInHierarchy) return true;
        }
        catch { }
        return false;
    }

    private static void Hide()
    {
        fade = 0f;
        if (root != null && root.activeSelf) root.SetActive(false);
    }

    private static void EnsureOverlay(Canvas targetCanvas)
    {
        EnsureSprite();
        var targetRect = targetCanvas.GetComponent<RectTransform>();
        if (targetRect == null) return;

        if (root == null)
        {
            root = new GameObject("BetterWinterSnow", new Il2CppSystem.Type[]
            {
                Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>(),
                Il2CppInterop.Runtime.Il2CppType.Of<Canvas>(),
                Il2CppInterop.Runtime.Il2CppType.Of<CanvasGroup>()
            });
            root.AddComponent<LayoutElement>().ignoreLayout = true;
            layerCanvas = root.GetComponent<Canvas>();
            group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            hostRect = root.GetComponent<RectTransform>();

            flakes = new Flake[FlakeCount];
            var rng = System.Random.Shared;
            for (int i = 0; i < FlakeCount; i++)
            {
                var child = new GameObject("Flake" + i, new Il2CppSystem.Type[]
                {
                    Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>(),
                    Il2CppInterop.Runtime.Il2CppType.Of<Image>()
                });
                var rt = child.GetComponent<RectTransform>();
                rt.SetParent(hostRect, false);
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);

                float depth = 0.25f + (float)rng.NextDouble() * 0.75f;
                float size = Mathf.Lerp(4f, 11.5f, depth);
                rt.sizeDelta = new Vector2(size, size);

                var img = child.GetComponent<Image>();
                img.sprite = flakeSprite;
                img.raycastTarget = false;
                img.maskable = false;
                float alpha = Mathf.Lerp(0.18f, 0.62f, depth);
                img.color = new Color(0.94f, 0.97f, 1f, alpha);

                flakes[i] = new Flake
                {
                    Img = img,
                    Rect = rt,
                    Size = size,
                    SpeedY = Mathf.Lerp(26f, 76f, depth) * (0.85f + (float)rng.NextDouble() * 0.3f),
                    DriftX = Mathf.Lerp(-8f, 14f, (float)rng.NextDouble()),
                    SwayAmp = Mathf.Lerp(6f, 22f, 1f - depth * 0.4f),
                    SwayFreq = Mathf.Lerp(0.55f, 1.35f, (float)rng.NextDouble()),
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    Alpha = alpha
                };
            }
            root.SetActive(false);
        }

        if (boundCanvasPtr != targetCanvas.Pointer)
        {
            boundCanvasPtr = targetCanvas.Pointer;
            hostRect.SetParent(targetRect, false);
            hostRect.anchorMin = Vector2.zero;
            hostRect.anchorMax = Vector2.one;
            hostRect.offsetMin = Vector2.zero;
            hostRect.offsetMax = Vector2.zero;
            hostRect.SetAsLastSibling();
            if (layerCanvas != null)
            {
                layerCanvas.overrideSorting = true;
                layerCanvas.sortingLayerID = targetCanvas.sortingLayerID;
                layerCanvas.sortingOrder = Math.Min(short.MaxValue - 10, targetCanvas.sortingOrder + 5);
            }
            SeedPositions(Math.Max(640f, targetRect.rect.width), Math.Max(480f, targetRect.rect.height));
        }
    }

    private static void SeedPositions(float w, float h)
    {
        if (flakes == null) return;
        seededW = w;
        seededH = h;
        for (int i = 0; i < flakes.Length; i++)
        {
            flakes[i].X = NextRange(0f, w);
            flakes[i].Y = NextRange(0f, h);
            if (flakes[i].Rect != null)
                flakes[i].Rect.anchoredPosition = new Vector2(flakes[i].X, flakes[i].Y);
        }
    }

    private static float NextRange(float min, float max) =>
        min + (float)System.Random.Shared.NextDouble() * (max - min);

    private static void EnsureSprite()
    {
        if (flakeSprite != null && flakeTexture != null) return;
        flakeRgba = new byte[TextureSize * TextureSize * 4];
        float center = (TextureSize - 1) * 0.5f;
        float maxR = center - 1f;
        for (int y = 0; y < TextureSize; y++)
        for (int x = 0; x < TextureSize; x++)
        {
            float dx = x - center;
            float dy = y - center;
            float dist = Mathf.Sqrt(dx * dx + dy * dy) / maxR;
            float alpha = 0f;
            if (dist < 1f)
            {
                float radial = 1f - dist;
                float core = Mathf.Pow(radial, 2.0f);
                // Subtle 6-arm crystalline shimmer near the center while staying soft overall.
                float angle = Mathf.Atan2(dy, dx);
                float arms = 0.88f + 0.12f * Mathf.Cos(angle * 6f);
                alpha = Mathf.Clamp01(core * arms);
            }
            int i = (y * TextureSize + x) * 4;
            flakeRgba[i] = 255;
            flakeRgba[i + 1] = 255;
            flakeRgba[i + 2] = 255;
            flakeRgba[i + 3] = (byte)Mathf.RoundToInt(alpha * 255f);
        }

        if (!flakePin.IsAllocated) flakePin = GCHandle.Alloc(flakeRgba, GCHandleType.Pinned);
        flakeTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = "better-winter-flake",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        flakeTexture.LoadRawTextureData(flakePin.AddrOfPinnedObject(), flakeRgba.Length);
        flakeTexture.Apply(false, false);
        flakeSprite = Sprite.Create(flakeTexture, new Rect(0, 0, TextureSize, TextureSize),
            new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
        flakeSprite.name = "better-winter-flake";
        flakeSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
    }
}

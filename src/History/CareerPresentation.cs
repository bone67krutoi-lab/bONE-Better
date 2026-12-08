using System;
using System.Reflection;
using HarmonyLib;
using IamgriGrandSlam;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static class CareerPresentation
{
    private const float Duration = 0.25f;
    private static FieldInfo selection, tabBar;
    private static IntPtr lastWindow;
    private static Image shade;
    private static RectTransform canvasRect;
    private static RectTransform region;
    private static float elapsed;
    private static int frame;
    private static bool animating;
    private static readonly Color tint = new(0.065f, 0.070f, 0.105f, 0.58f);

    internal static void Attach(EmSkinUi bridge, Harmony h)
    {
        var select = AccessTools.Method(bridge.Type("Look"), "SelectTab");
        var tabs = select.GetParameters()[0].ParameterType;
        selection = AccessTools.Field(tabs, "Sel");
        tabBar = AccessTools.Field(tabs, "Go");
        h.Patch(select, prefix: new HarmonyMethod(typeof(CareerPresentation), nameof(Tab)));
        h.Patch(AccessTools.Method(typeof(MainWindows), "SwitchWindows", new[] { typeof(string) }),
            postfix: new HarmonyMethod(typeof(CareerPresentation), nameof(Switched)));
        h.Patch(AccessTools.Method(bridge.Type("Screens"), "Tick"),
            postfix: new HarmonyMethod(typeof(CareerPresentation), nameof(Screen)));
    }

    private static void Tab(object __0, int __1)
    {
        if (__0 == null || selection.GetValue(__0) is not int old || old < 0 || old == __1) return;
        var bar = tabBar.GetValue(__0) as GameObject;
        if (bar != null && bar.activeInHierarchy) Begin(bar.transform.parent);
    }

    private static void Switched(MainWindows __instance)
    {
        var window = __instance._currentWindow;
        if (window != null) Screen(window.Pointer);
    }
    private static void Screen(IntPtr ____cur)
    {
        if (lastWindow == ____cur) return;
        lastWindow = ____cur;
        var window = MainWindows.Instance?._currentWindow;
        if (window != null && ____cur != IntPtr.Zero) Begin(window.transform);
    }

    private static void Begin(Transform parent)
    {
        if (parent == null || BatchDayPace.Transitioning) return;
        var canvas = parent.GetComponentInParent<Canvas>()?.rootCanvas;
        if (canvas == null) return;
        canvasRect = canvas.GetComponent<RectTransform>();
        region = parent.GetComponent<RectTransform>();
        if (shade == null)
        {
            var go = new GameObject("BetterPageTransition", new Il2CppSystem.Type[] {
                Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>(),
                Il2CppInterop.Runtime.Il2CppType.Of<Canvas>(),
                Il2CppInterop.Runtime.Il2CppType.Of<Image>()
            });
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            shade = go.GetComponent<Image>();
            shade.raycastTarget = false;
            shade.maskable = false;
        }
        var rect = shade.rectTransform;
        rect.SetParent(canvasRect, false);
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        Place();
        rect.SetAsLastSibling();
        var layer = shade.GetComponent<Canvas>();
        layer.overrideSorting = true;
        layer.sortingLayerID = canvas.sortingLayerID;
        layer.sortingOrder = Math.Min(short.MaxValue, canvas.sortingOrder + 100);
        shade.color = tint;
        shade.gameObject.SetActive(true);
        elapsed = 0f;
        frame = Time.frameCount;
        animating = true;
    }

    private static void Place()
    {
        var bounds = canvasRect.rect;
        Vector2 low = bounds.min, high = bounds.max;
        if (region != null && region.gameObject.activeInHierarchy && region.rect.width > 1 && region.rect.height > 1)
        {
            var a = canvasRect.InverseTransformPoint(region.TransformPoint(region.rect.min));
            var b = canvasRect.InverseTransformPoint(region.TransformPoint(region.rect.max));
            low = Vector2.Max(low, new Vector2(a.x, a.y));
            high = Vector2.Min(high, new Vector2(b.x, b.y));
            if (high.x <= low.x || high.y <= low.y) { low = bounds.min; high = bounds.max; }
        }
        shade.rectTransform.anchoredPosition = low - bounds.min;
        shade.rectTransform.sizeDelta = high - low;
    }

    internal static void Animate()
    {
        if (!animating) return;
        if (shade == null || canvasRect == null || !canvasRect.gameObject.activeInHierarchy ||
            BatchDayPace.Transitioning)
        {
            if (shade != null) shade.gameObject.SetActive(false);
            animating = false;
            return;
        }
        int current = Time.frameCount;
        if (current == frame) return;
        frame = current;
        // Avoid spending the entire transition on the frame that constructs the new page.
        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= Duration)
        {
            shade.gameObject.SetActive(false);
            animating = false;
            return;
        }
        Place();
        float t = elapsed / Duration;
        var color = tint;
        color.a *= 1f - t*t*(3f - 2f*t);
        shade.color = color;
    }
}

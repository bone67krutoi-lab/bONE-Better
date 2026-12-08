using System;
using System.IO;
using IamgriGrandSlam;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriBetter.History;

internal static partial class FaceitScouting
{
    private static Sprite faceitBrand;
    private static GameObject faceitHeaderLogo;
    private static TMP_Text faceitHeaderTitle;
    private static Vector4 faceitHeaderMargin;

    private static void ResetFaceitHeader()
    {
        if (faceitHeaderLogo != null) faceitHeaderLogo.SetActive(false);
        if (faceitHeaderTitle != null) faceitHeaderTitle.margin = faceitHeaderMargin;
        faceitHeaderTitle = null;
    }

    private static void RefreshFaceitHeader()
    {
        bool active = panel != null && panel.activeInHierarchy && (string)ui.Static("Screens", "Current") == WindowKey;
        if (!active)
        {
            ResetFaceitHeader();
            return;
        }
        var top = ui.Static("Header", "_top") as Transform;
        var title = top?.Find("Texts/Text (TMP)")?.GetComponent<TMP_Text>();
        if (title == null) return;
        if (faceitHeaderTitle != title)
        {
            if (faceitHeaderTitle != null) faceitHeaderTitle.margin = faceitHeaderMargin;
            faceitHeaderTitle = title;
            faceitHeaderMargin = title.margin;
        }
        var brand = BrandIcon();
        if (brand == null) return;
        if (faceitHeaderLogo == null || faceitHeaderLogo.transform.parent != title.transform)
        {
            if (faceitHeaderLogo != null) { faceitHeaderLogo.SetActive(false); UnityEngine.Object.Destroy(faceitHeaderLogo); }
            faceitHeaderLogo = ui.New("FaceitBrand", title.transform);
            var image = faceitHeaderLogo.AddComponent<Image>();
            image.sprite = brand;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        title.margin = new Vector4(faceitHeaderMargin.x + 42, faceitHeaderMargin.y, faceitHeaderMargin.z, faceitHeaderMargin.w);
        title.text = "FACEIT";
        title.ForceMeshUpdate();
        // Position beside the actual glyphs, not the top of the tall title rect
        // (which also contains space occupied by EMSkin's club eyebrow).
        var rect = faceitHeaderLogo.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = title.rectTransform.pivot;
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(30, 30);
        rect.anchoredPosition = new Vector2(title.textBounds.min.x - 24, title.textBounds.center.y);
        faceitHeaderLogo.SetActive(true);
    }

    internal static Sprite BrandIcon()
    {
        if (faceitBrand == null)
        {
            using var source = typeof(FaceitScouting).Assembly.GetManifestResourceStream("faceit.brand.png");
            if (source == null) return null;
            using var bytes = new MemoryStream();
            source.CopyTo(bytes);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, bytes.ToArray(), true)) { UnityEngine.Object.Destroy(texture); return null; }
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            faceitBrand = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
        }
        return faceitBrand;
    }
}

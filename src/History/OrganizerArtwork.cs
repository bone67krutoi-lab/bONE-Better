using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace IamgriBetter.History;

internal static class OrganizerArtwork
{
    private static readonly Dictionary<string, Sprite> sprites = new(StringComparer.OrdinalIgnoreCase);
    internal static Sprite For(string organizer)
    {
        string key = organizer switch
        {
            "BLAST.tv Major" => "BLAST",
            "Perfect World Major" => "Perfect World",
            _ => organizer
        };
        if (string.IsNullOrEmpty(key)) return null;
        if (sprites.TryGetValue(key, out var cached) && cached != null && cached.texture != null) return cached;
        using var source = typeof(OrganizerArtwork).Assembly.GetManifestResourceStream("organizers." + key + ".png");
        if (source == null) return null;
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(texture, buffer.ToArray(), true))
        {
            UnityEngine.Object.Destroy(texture);
            return null;
        }
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
        return sprites[key] = sprite;
    }
}

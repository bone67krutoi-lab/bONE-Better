using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using BepInEx;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private const string CatalogPackName = "better-inventory.zip";
    private static ZipArchive catalogPack;
    private static Product[] catalogProducts;
    private static Product[] CatalogProducts => catalogProducts ??= ReadInventoryCatalog();
    private static Product[] containerProducts;
    private static Product[] ContainerProducts => containerProducts ??= Products.Where(item => !item.Wear.HasValue)
        .Concat(ReadInventoryResource<Product[]>("extra-case-products.json")).ToArray();

    private static T ReadInventoryResource<T>(string name)
    {
        using var stream = typeof(InventoryShop).Assembly.GetManifestResourceStream("inventory.shop." + name);
        return JsonSerializer.Deserialize<T>(stream);
    }

    private static Product[] ReadInventoryCatalog()
    {
        try
        {
            string directory = Path.GetDirectoryName(typeof(InventoryShop).Assembly.Location);
            string path = Path.Combine(directory ?? Paths.PluginPath, CatalogPackName);
            if (!File.Exists(path)) path = Path.Combine(Paths.PluginPath, "IamgriBetter", CatalogPackName);
            using var zip = new ZipArchive(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete));
            using var manifest = zip.GetEntry("catalog.json").Open();
            var skins = JsonSerializer.Deserialize<Product[]>(manifest);
            if (skins == null || skins.Length == 0) throw new InvalidDataException("Inventory catalog is empty");
            var previous = Products.Where(p => p.Wear.HasValue).ToDictionary(p => p.Id, StringComparer.Ordinal);
            for (int i = 0; i < skins.Length; i++)
            {
                if (previous.Remove(skins[i].Id, out var item))
                    skins[i] = skins[i] with { Price = item.Price, Wear = item.Wear };
                else if (skins[i].Price <= 1)
                    skins[i] = skins[i] with { Price = UnquotedSkinPrice(skins[i]) };
            }
            // Keep items from older saves even if a future catalog drops a definition.
            var products = ContainerProducts.Concat(skins).Concat(previous.Values).ToArray();
            catalogPack = new ZipArchive(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete));
            return products;
        }
        catch (Exception ex)
        {
            BetterPlugin.Instance.Log.LogWarning("[Better/Inventory] Inventory catalog unavailable: " + ex.Message);
            return ContainerProducts.Concat(Products.Where(item => item.Wear.HasValue)).ToArray();
        }
    }

    private static int UnquotedSkinPrice(Product skin)
    {
        int variation = (int)(ItemHash(skin.Id) % 31);
        if (skin.Category is 4 or 5)
        {
            int baseline = skin.Category == 5 ? 105
                : skin.Name.Contains("Butterfly", StringComparison.OrdinalIgnoreCase) ? 370
                : skin.Name.Contains("Karambit", StringComparison.OrdinalIgnoreCase) ? 310
                : skin.Name.Contains("Bayonet", StringComparison.OrdinalIgnoreCase) ? 220
                : 110;
            return baseline + variation * 3;
        }
        return skin.Rarity switch
        {
            0xe4ae39ff => 70 + variation,
            0xeb4b4bff => 6 + variation / 3,
            0xd32ce6ff => 2 + variation / 8,
            _ => 1
        };
    }

    private static Stream OpenItemArtwork(string id)
    {
        var resources = typeof(InventoryShop).Assembly;
        var embedded = resources.GetManifestResourceStream("inventory.shop." + id + ".png");
        if (embedded != null) return embedded;
        // The case store can request archive artwork before the marketplace reads the catalog.
        _ = CatalogProducts;
        string file = id.EndsWith("-large", StringComparison.Ordinal) ? id[..^6] : id;
        return catalogPack?.GetEntry(file + ".png")?.Open();
    }
}

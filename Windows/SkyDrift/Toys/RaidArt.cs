// Twin of Sources/CozyApp/Toys/RaidArt.swift
using System.Text.Json;
using CozyKit;

namespace SkyDrift;

/// Sizes and anchors of the yeti, the raccoon, the tree and the ornament pictures, from
/// `raid_sprites.json` (made by docs/prototypes/raid-src/make_app_assets.py). The anchor is a
/// fraction of the picture, x from the left and y from the bottom: the middle of the feet for the
/// characters, the base for the tree, the top of the hanging loop for an ornament.
internal static class RaidArt
{
    internal struct Picture
    {
        public Double2 size;
        public Double2 anchor;
        /// The raccoon's raised fists in his hauling poses (same fractions), where the tree's trunk goes.
        public Double2? grip;

        public Picture(Double2 size, Double2 anchor, Double2? grip = null)
        {
            this.size = size;
            this.anchor = anchor;
            this.grip = grip;
        }
    }

    public static readonly Dictionary<string, Picture> pictures = Load();

    static Dictionary<string, Picture> Load()
    {
        var output = new Dictionary<string, Picture>();
        try
        {
            using var stream = TextureLibrary.OpenResource("Toys/raid_sprites.json");
            if (stream is null) return output;
            var entries = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, double[]>>>(stream);
            if (entries is null) return output;
            foreach (var (name, entry) in entries)
            {
                if (!entry.TryGetValue("size", out var size) || size is not { Length: 2 } ||
                    !entry.TryGetValue("anchor", out var anchor) || anchor is not { Length: 2 }) continue;
                var picture = new Picture(new Double2(size[0], size[1]), new Double2(anchor[0], anchor[1]));
                if (entry.TryGetValue("grip", out var grip) && grip is { Length: 2 }) picture.grip = new Double2(grip[0], grip[1]);
                output[name] = picture;
            }
        }
        catch (Exception e)
        {
            Log.Write($"raid_sprites.json unreadable ({e.Message})");
        }
        return output;
    }

    public static Picture picture(string name) =>
        pictures.TryGetValue(name, out var found) ? found : new Picture(new Double2(100, 100), new Double2(0.5, 0));

    /// Ornaments are drawn at this many points per picture pixel (on a 170-point tree).
    public const double ornamentScale = 0.3;
}

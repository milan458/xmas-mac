using CozyKit;

namespace SkyDrift;

/// Sprites for one frame, grouped into runs that share a texture so each run is one draw call.
/// Order is kept: later sprites draw on top. Twin of SpriteBatch.swift.
internal sealed class SpriteBatch
{
    public struct Run
    {
        public Texture? texture;
        public int start;
        public int count;
    }

    SpriteInstance[] items = new SpriteInstance[256];
    public int count { get; private set; }
    public readonly List<Run> runs = new();

    public bool isEmpty => count == 0;
    public ReadOnlySpan<SpriteInstance> instances => items.AsSpan(0, count);

    public void reset()
    {
        count = 0;
        runs.Clear();
    }

    /// `texture` null means the sprite's mode reads no texture.
    public void add(SpriteInstance sprite, Texture? texture = null)
    {
        if (runs.Count > 0 && ReferenceEquals(runs[^1].texture, texture))
        {
            var last = runs[^1];
            last.count += 1;
            runs[^1] = last;
        }
        else
        {
            runs.Add(new Run { texture = texture, start = count, count = 1 });
        }
        if (count == items.Length) Array.Resize(ref items, items.Length * 2);
        items[count++] = sprite;
    }
}

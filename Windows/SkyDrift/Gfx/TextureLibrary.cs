using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace SkyDrift;

/// A GPU texture with its shader view. Premultiplied BGRA unless made as a mask (one channel).
internal sealed class Texture : IDisposable
{
    public readonly ID3D11Texture2D texture;
    public readonly ID3D11ShaderResourceView view;
    public readonly int width, height;

    public Texture(ID3D11Texture2D texture, ID3D11ShaderResourceView view, int width, int height)
    {
        this.texture = texture;
        this.view = view;
        this.width = width;
        this.height = height;
    }

    public void Dispose()
    {
        view.Dispose();
        texture.Dispose();
    }
}

/// The pictures bundled with the app, and art drawn in code, as premultiplied BGRA textures with
/// mipmaps, cached by name. Twin of TextureLibrary.swift. Pictures come from the embedded resources
/// ("Toys/tree.png", the same files as the Mac app's Resources/Toys).
internal sealed class TextureLibrary : IDisposable
{
    readonly Gpu gpu;
    readonly Dictionary<string, Texture> cache = new();
    readonly HashSet<string> missing = new();
    readonly List<Texture> owned = new();

    public TextureLibrary(Gpu gpu) => this.gpu = gpu;

    /// An embedded resource's bytes ("Toys/raid_sprites.json"), or null.
    public static Stream? OpenResource(string name)
    {
        var assembly = Assembly.GetExecutingAssembly();
        return assembly.GetManifestResourceStream(name) ?? assembly.GetManifestResourceStream(name.Replace('/', '\\'));
    }

    /// Whether a bundled toy picture exists.
    public static bool Exists(string name) =>
        Assembly.GetExecutingAssembly().GetManifestResourceInfo($"Toys/{name}.png") is not null;

    /// A bundled PNG from Toys/, or null if it is not there.
    public Texture? texture(string named)
    {
        if (cache.TryGetValue(named, out var cached)) return cached;
        if (missing.Contains(named)) return null;
        try
        {
            using var stream = OpenResource($"Toys/{named}.png");
            if (stream is null) throw new FileNotFoundException(named);
            var (w, h, pixels) = DecodePremultiplied(stream);
            var made = Create(w, h, pixels, mipmaps: true);
            cache[named] = made;
            return made;
        }
        catch (Exception e)
        {
            Log.Write($"Missing toy picture {named}.png ({e.Message})");
            missing.Add(named);
            return null;
        }
    }

    /// Decodes a picture to premultiplied BGRA, rows top to bottom.
    public static (int width, int height, byte[] pixels) DecodePremultiplied(Stream stream)
    {
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapSource frame = decoder.Frames[0];
        if (frame.Format != PixelFormats.Pbgra32) frame = new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);
        int w = frame.PixelWidth, h = frame.PixelHeight;
        var pixels = new byte[w * h * 4];
        frame.CopyPixels(pixels, w * 4, 0);
        return (w, h, pixels);
    }

    /// Art drawn in code with WPF, cached by `name`. As with Core Graphics on the Mac, the drawing's
    /// origin is the bottom left with y up (the context is flipped); text drawn this way comes out
    /// upside down, so push a flip back around any text.
    public Texture? texture(string drawn, int width, int height, Action<DrawingContext, System.Windows.Rect> draw)
    {
        if (cache.TryGetValue(drawn, out var cached)) return cached;
        var pixels = Render(width, height, draw);
        if (pixels is null) return null;
        var made = Create(width, height, pixels, mipmaps: true);
        cache[drawn] = made;
        return made;
    }

    /// Renders WPF drawing to premultiplied BGRA (bottom-left origin, y up).
    public static byte[]? Render(int width, int height, Action<DrawingContext, System.Windows.Rect> draw)
    {
        if (width <= 0 || height <= 0) return null;
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new MatrixTransform(1, 0, 0, -1, 0, height));
            draw(context, new System.Windows.Rect(0, 0, width, height));
            context.Pop();
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }

    /// A texture from premultiplied BGRA pixels, rows top to bottom. Not cached: the caller owns it
    /// unless `keep` is true, in which case the library disposes it.
    public Texture Create(int width, int height, ReadOnlySpan<byte> pixels, bool mipmaps, bool keep = true)
    {
        var description = new Texture2DDescription
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = mipmaps ? 0u : 1u,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = mipmaps ? BindFlags.ShaderResource | BindFlags.RenderTarget : BindFlags.ShaderResource,
            MiscFlags = mipmaps ? ResourceOptionFlags.GenerateMips : ResourceOptionFlags.None,
        };
        var texture = gpu.device.CreateTexture2D(description);
        var view = gpu.device.CreateShaderResourceView(texture);
        gpu.context.UpdateSubresource(pixels, texture, 0, (uint)width * 4, 0);
        if (mipmaps) gpu.context.GenerateMips(view);
        var made = new Texture(texture, view, width, height);
        if (keep) owned.Add(made);
        return made;
    }

    /// Replaces the top mip of a texture made by `Create` (video frames). Regenerates mipmaps if it has them.
    public void Update(Texture texture, ReadOnlySpan<byte> pixels)
    {
        gpu.context.UpdateSubresource(pixels, texture.texture, 0, (uint)texture.width * 4, 0);
        if (texture.texture.Description.MipLevels != 1) gpu.context.GenerateMips(texture.view);
    }

    /// A single-channel texture, used for the frost scrape mask. The caller owns it.
    public Texture makeMask(int width, int height)
    {
        var description = new Texture2DDescription
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.R8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.ShaderResource,
        };
        var texture = gpu.device.CreateTexture2D(description);
        return new Texture(texture, gpu.device.CreateShaderResourceView(texture), width, height);
    }

    /// Uploads a mask's values (one byte per pixel, rows top to bottom).
    public void UpdateMask(Texture mask, ReadOnlySpan<byte> values) =>
        gpu.context.UpdateSubresource(values, mask.texture, 0, (uint)mask.width, 0);

    Texture? whiteTexture;
    /// Four white pixels, bound when a sprite mode reads no texture.
    public Texture white
    {
        get
        {
            if (whiteTexture is null)
            {
                var pixels = new byte[4 * 4 * 4];
                Array.Fill(pixels, (byte)255);
                whiteTexture = Create(4, 4, pixels, mipmaps: false);
            }
            return whiteTexture;
        }
    }

    public void Dispose()
    {
        foreach (var t in owned) t.Dispose();
        owned.Clear();
        cache.Clear();
    }
}

using System.IO.Compression;
using CozyKit;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace SkyDrift;

/// `SkyDrift.exe --render-test <folder>` draws offscreen and saves PNG frames, so CI (with no monitor)
/// and anyone else can see every shader's output without a desktop: falling snow and rain, then a scene
/// with settled snow on windows and the ground, clumps falling and toys. Each frame is composited over a
/// dark sky so the white snow shows. Returns 1 if nothing was drawn.
internal static class RenderTest
{
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        using var gpu = new Gpu(software: false, composition: false);
        Console.WriteLine($"Render test on {(gpu.software ? "WARP (software)" : "the GPU")}");
        // The Mac's reference screen (SnowPreset.referenceArea) at 1x.
        const int width = 1512, height = 982;
        var texture = gpu.device.CreateTexture2D(new Texture2DDescription(Gpu.pixelFormat, width, height, 1, 1,
                                                                          BindFlags.RenderTarget));
        var target = gpu.device.CreateRenderTargetView(texture);
        var staging = gpu.device.CreateTexture2D(new Texture2DDescription(Gpu.pixelFormat, width, height, 1, 1,
                                                                          BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        var ok = true;
        var shots = new (string name, double intensity, Precipitation precipitation, double seconds, bool scene)[]
        {
            ("snow-steady", 0.45, Precipitation.snow, 4, false),
            ("snow-heavy", 0.6, Precipitation.snow, 10, false),
            ("snow-blizzard", 0.95, Precipitation.snow, 10, false),
            ("rain", 0.6, Precipitation.rain, 4, false),
            // Settled snow on two windows and the ground, clumps falling, and toys: every shader pass.
            ("scene", 0.6, Precipitation.snow, 6, true),
        };
        foreach (var (name, intensity, precipitation, seconds, scene) in shots)
        {
            var screen = new Rect(0, 0, width, height);
            using var renderer = new SnowRenderer(gpu, new Double2(width, height), seed: 42)
            {
                screenFrame = screen,
                tuning = new SnowTuning { intensity = intensity, storm = WindModel.storm(intensity), precipitation = precipitation },
            };
            if (scene)
            {
                var settled = new SettledSnow();
                settled.TestScene(screen, new List<TrackedWindow>
                {
                    new(1, 1, 0, new Rect(160, 380, 620, 420)),
                    new(2, 1, 0, new Rect(560, 240, 700, 380)),
                }, seconds: 60);
                renderer.settled = settled;
                renderer.toyLayers.Add(new TestToys());
            }
            // Run the clock forward: the first frames fade the snow in.
            var t0 = Clock.now;
            for (double t = 0; t < seconds; t += 1.0 / 60)
            {
                gpu.context.OMSetRenderTargets(target);
                gpu.context.RSSetViewport(new Viewport(0, 0, width, height));
                renderer.Draw(t0 + t);
            }
            gpu.context.OMSetRenderTargets(target);
            gpu.context.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
            gpu.context.RSSetViewport(new Viewport(0, 0, width, height));
            renderer.Draw(t0 + seconds);
            var drawn = renderer.flakesDrawn;
            gpu.context.CopyResource(staging, texture);
            var pixels = Read(gpu, staging, width, height, out var lit);
            var path = Path.Combine(folder, name + ".png");
            var sky = OverSky(pixels, width, height);
            Png.Write(path, width, height, sky);
            // A 1:1 crop small enough to print in a CI log, so the frames can be checked without artifacts.
            int cropW = 420, cropH = 280, cropX = 540, cropY = 300;
            if (scene) (cropX, cropY) = (520, 120);
            var crop = new byte[cropW * cropH * 4];
            for (int y = 0; y < cropH; y++)
                Array.Copy(sky, ((cropY + y) * width + cropX) * 4, crop, y * cropW * 4, cropW * 4);
            Png.Write(Path.Combine(folder, name + "-crop.png"), cropW, cropH, crop);
            if (scene)
            {
                // The whole scene, small, for the log.
                var small = Downscale(sky, width, height, 3);
                Png.Write(Path.Combine(folder, name + "-small.png"), width / 3, height / 3, small);
            }
            Console.WriteLine($"{name}: {drawn} flakes drawn, {lit} lit pixels -> {path}");
            if (drawn == 0 || lit == 0) ok = false;
        }
        staging.Dispose();
        target.Dispose();
        texture.Dispose();
        return ok ? 0 : 1;
    }

    static byte[] Downscale(byte[] rgba, int width, int height, int factor)
    {
        int w = width / factor, h = height / factor;
        var small = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                for (int c = 0; c < 4; c++)
                {
                    var sum = 0;
                    for (int dy = 0; dy < factor; dy++)
                        for (int dx = 0; dx < factor; dx++)
                            sum += rgba[((y * factor + dy) * width + x * factor + dx) * 4 + c];
                    small[(y * w + x) * 4 + c] = (byte)(sum / (factor * factor));
                }
        return small;
    }

    /// A few sprites of every kind: a picture (the tree), snowballs, a glow, a shadow and a line.
    sealed class TestToys : ISpriteLayer
    {
        public void step(double now) { }

        public void appendSprites(SpriteBatch into, Rect screen, double now, TextureLibrary textures)
        {
            into.add(new SpriteInstance(new Float2(1100, 30), new Float2(140, 14), SpriteInstance.Mode.shadow,
                                        color: new Float4(0, 0, 0, 0.45f)));
            if (textures.texture("tree") is Texture tree)
                into.add(new SpriteInstance(new Float2(1100, 30 + 130), new Float2(260 * tree.width / (float)tree.height, 260),
                                            SpriteInstance.Mode.texture), tree);
            into.add(new SpriteInstance(new Float2(300, 60), new Float2(80, 80), SpriteInstance.Mode.glow,
                                        color: new Float4(1, 0.88f, 0.5f, 0.9f)));
            into.add(new SpriteInstance(new Float2(300, 60), new Float2(44, 44), SpriteInstance.Mode.snowBall, p2: 0.4f, p3: 0.2f));
            into.add(new SpriteInstance(new Float2(300, 108), new Float2(32, 32), SpriteInstance.Mode.snowBall, p2: 1.1f, p3: 0.7f));
            into.add(SpriteInstance.line(new Float2(160, 800), new Float2(780, 800), 2, new Float4(0.9f, 0.3f, 0.2f, 1)));
        }
    }

    static unsafe byte[] Read(Gpu gpu, ID3D11Texture2D staging, int width, int height, out int lit)
    {
        var map = gpu.context.Map(staging, 0, MapMode.Read);
        var bytes = new byte[width * height * 4];
        lit = 0;
        for (int y = 0; y < height; y++)
        {
            var row = new ReadOnlySpan<byte>((byte*)map.DataPointer + y * map.RowPitch, width * 4);
            row.CopyTo(bytes.AsSpan(y * width * 4));
            for (int x = 0; x < width; x++) if (row[x * 4 + 3] > 8) lit++;
        }
        gpu.context.Unmap(staging, 0);
        return bytes;
    }

    /// Premultiplied BGRA over a vertical night-sky gradient, as RGBA.
    static byte[] OverSky(byte[] bgra, int width, int height)
    {
        var rgba = new byte[bgra.Length];
        for (int y = 0; y < height; y++)
        {
            var t = y / (double)height;
            double skyR = 18 + 22 * t, skyG = 28 + 30 * t, skyB = 52 + 40 * t;
            for (int x = 0; x < width; x++)
            {
                var i = (y * width + x) * 4;
                var a = bgra[i + 3] / 255.0;
                rgba[i] = (byte)Math.Min(255, bgra[i + 2] + skyR * (1 - a));
                rgba[i + 1] = (byte)Math.Min(255, bgra[i + 1] + skyG * (1 - a));
                rgba[i + 2] = (byte)Math.Min(255, bgra[i] + skyB * (1 - a));
                rgba[i + 3] = 255;
            }
        }
        return rgba;
    }
}

/// A minimal PNG writer (8-bit RGBA), so the render test needs no imaging library.
internal static class Png
{
    public static void Write(string path, int width, int height, byte[] rgba)
    {
        using var file = File.Create(path);
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        WriteBig(header, 0, width);
        WriteBig(header, 4, height);
        header[8] = 8; header[9] = 6; // 8 bits, RGBA
        Chunk(file, "IHDR", header);
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (int y = 0; y < height; y++)
            {
                z.WriteByte(0);
                z.Write(rgba, y * width * 4, width * 4);
            }
        }
        Chunk(file, "IDAT", raw.ToArray());
        Chunk(file, "IEND", []);
    }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var length = new byte[4];
        WriteBig(length, 0, data.Length);
        s.Write(length);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        var crc = Crc(typeBytes, data);
        var crcBytes = new byte[4];
        WriteBig(crcBytes, 0, (int)crc);
        s.Write(crcBytes);
    }

    static void WriteBig(byte[] b, int at, int v)
    {
        b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v;
    }

    static readonly uint[] table = Enumerable.Range(0, 256).Select(n =>
    {
        var c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    static uint Crc(byte[] a, byte[] b)
    {
        uint c = 0xFFFFFFFF;
        foreach (var x in a) c = table[(c ^ x) & 0xFF] ^ (c >> 8);
        foreach (var x in b) c = table[(c ^ x) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFF;
    }
}

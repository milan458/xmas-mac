using System.IO.Compression;
using CozyKit;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using Double2 = CozyKit.Double2;

namespace SkyDrift;

/// `SkyDrift.exe --render-test <folder>` draws the snow offscreen and saves PNG frames, so CI (with no
/// monitor or GPU, using WARP) and anyone else can see the shader's output without a desktop. Each
/// frame is composited over a dark sky so the white flakes show. Returns 1 if nothing was drawn.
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
        var shots = new (string name, SnowTuning tuning, double seconds)[]
        {
            ("snow-steady", new SnowTuning(0.45), 4),
            ("snow-heavy", new SnowTuning(0.6), 10),
            ("snow-blizzard", new SnowTuning(0.95), 10),
            ("rain", new SnowTuning(0.6, rain: true), 4),
        };
        foreach (var (name, tuning, seconds) in shots)
        {
            using var snow = new SnowLayer(gpu, new Double2(width, height), seed: 42);
            for (double t = 0; t < seconds; t += 1.0 / 60) snow.Step(1.0 / 60, tuning);
            gpu.context.OMSetRenderTargets(target);
            gpu.context.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
            gpu.context.RSSetViewport(new Viewport(0, 0, width, height));
            var drawn = snow.Draw(tuning, Float4.zero);
            gpu.context.CopyResource(staging, texture);
            var pixels = Read(gpu, staging, width, height, out var lit);
            var path = Path.Combine(folder, name + ".png");
            var sky = OverSky(pixels, width, height);
            Png.Write(path, width, height, sky);
            // A 1:1 crop small enough to print in a CI log, so the frames can be checked without artifacts.
            const int cropW = 420, cropH = 280, cropX = 540, cropY = 300;
            var crop = new byte[cropW * cropH * 4];
            for (int y = 0; y < cropH; y++)
                Array.Copy(sky, ((cropY + y) * width + cropX) * 4, crop, y * cropW * 4, cropW * 4);
            Png.Write(Path.Combine(folder, name + "-crop.png"), cropW, cropH, crop);
            Console.WriteLine($"{name}: {drawn} flakes drawn, {lit} lit pixels -> {path}");
            if (drawn == 0 || lit == 0) ok = false;
        }
        staging.Dispose();
        target.Dispose();
        texture.Dispose();
        return ok ? 0 : 1;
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

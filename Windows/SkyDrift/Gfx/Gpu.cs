using System.Runtime.InteropServices;
using CozyKit;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace SkyDrift;

/// The one Direct3D 11 device every screen shares, with every compiled shader pass and its fixed state.
/// The Mac's twin is SnowPipeline.swift. Also owns the texture library, as the Mac's pipeline does.
internal sealed class Gpu : IDisposable
{
    public readonly ID3D11Device device;
    public readonly ID3D11DeviceContext context;
    public readonly IDXGIFactory2 factory;
    public readonly IDCompositionDevice? composition;
    public readonly bool software;

    // Falling snow and rain.
    public readonly ID3D11VertexShader snowVertex;
    public readonly ID3D11PixelShader snowPixel;
    public readonly ID3D11PixelShader rainPixel;
    // Settled snow and falling clumps.
    public readonly ID3D11VertexShader pileVertex;
    public readonly ID3D11PixelShader pilePixel;
    public readonly ID3D11VertexShader chunkVertex;
    public readonly ID3D11PixelShader chunkPixel;
    // Toys, glows, shadows, snowballs and full-screen effects.
    public readonly ID3D11VertexShader spriteVertex;
    public readonly ID3D11PixelShader spritePixel;

    public readonly ID3D11BlendState premultipliedOver;
    public readonly ID3D11RasterizerState noCull;
    public readonly ID3D11SamplerState linearSampler;
    /// b0 and b1 of the snow pass (64 and 32 bytes).
    public readonly ID3D11Buffer uniforms;
    public readonly ID3D11Buffer layerConstants;
    /// b2 and b3 of the pile pass, b0 and b1 of the sprite pass (16 bytes each).
    public readonly ID3D11Buffer pileUniforms;
    public readonly ID3D11Buffer pileDraw;
    public readonly ID3D11Buffer spriteUniforms;
    public readonly ID3D11Buffer spriteRun;

    public readonly TextureLibrary textures;

    public const Format pixelFormat = Format.B8G8R8A8_UNorm;

    /// `software` asks for WARP, Direct3D's CPU renderer: the render test uses it on machines without a GPU.
    /// `composition` is false for the render test, which draws into a texture instead of onto the desktop.
    public Gpu(bool software = false, bool composition = true)
    {
        var levels = new[] { FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0 };
        var flags = DeviceCreationFlags.BgraSupport;
        ID3D11Device? created = null;
        ID3D11DeviceContext? createdContext = null;
        if (!software)
        {
            var result = D3D11.D3D11CreateDevice(null, DriverType.Hardware, flags, levels, out created, out createdContext);
            if (result.Failure) { created = null; createdContext = null; }
        }
        if (created is null)
        {
            D3D11.D3D11CreateDevice(null, DriverType.Warp, flags, levels, out created, out createdContext).CheckError();
            software = true;
        }
        device = created!;
        context = createdContext!;
        this.software = software;

        using (var dxgiDevice = device.QueryInterface<IDXGIDevice>())
        {
            using var adapter = dxgiDevice.GetAdapter();
            factory = adapter.GetParent<IDXGIFactory2>();
            if (composition)
                this.composition = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgiDevice);
        }

        // Shader model 5 needs feature level 11; level 10 hardware gets the 4.0 profiles.
        var model = device.FeatureLevel >= FeatureLevel.Level_11_0 ? "5_0" : "4_0";
        var snow = SnowShaderSource.hlsl;
        snowVertex = device.CreateVertexShader(Compile(snow, SnowShaderSource.vertexFunction, "vs_" + model).Span);
        snowPixel = device.CreatePixelShader(Compile(snow, SnowShaderSource.fragmentFunction, "ps_" + model).Span);
        rainPixel = device.CreatePixelShader(Compile(snow, SnowShaderSource.rainFragmentFunction, "ps_" + model).Span);
        pileVertex = device.CreateVertexShader(Compile(snow, SnowShaderSource.pileVertexFunction, "vs_" + model).Span);
        pilePixel = device.CreatePixelShader(Compile(snow, SnowShaderSource.pileFragmentFunction, "ps_" + model).Span);
        chunkVertex = device.CreateVertexShader(Compile(snow, SnowShaderSource.chunkVertexFunction, "vs_" + model).Span);
        chunkPixel = device.CreatePixelShader(Compile(snow, SnowShaderSource.chunkFragmentFunction, "ps_" + model).Span);
        var sprite = SpriteShaderSource.hlsl;
        spriteVertex = device.CreateVertexShader(Compile(sprite, SpriteShaderSource.vertexFunction, "vs_" + model).Span);
        spritePixel = device.CreatePixelShader(Compile(sprite, SpriteShaderSource.fragmentFunction, "ps_" + model).Span);

        // Premultiplied alpha "over" onto a transparent layer, as on the Mac.
        var blend = new BlendDescription();
        blend.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = true,
            SourceBlend = Blend.One,
            DestinationBlend = Blend.InverseSourceAlpha,
            BlendOperation = BlendOperation.Add,
            SourceBlendAlpha = Blend.One,
            DestinationBlendAlpha = Blend.InverseSourceAlpha,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All,
        };
        premultipliedOver = device.CreateBlendState(blend);
        noCull = device.CreateRasterizerState(new RasterizerDescription(CullMode.None, FillMode.Solid));
        linearSampler = device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp,
                                                                        TextureAddressMode.Clamp, TextureAddressMode.Clamp));

        uniforms = ConstantBuffer(64);
        layerConstants = ConstantBuffer(32);
        pileUniforms = ConstantBuffer(16);
        pileDraw = ConstantBuffer(16);
        spriteUniforms = ConstantBuffer(16);
        spriteRun = ConstantBuffer(16);

        textures = new TextureLibrary(this);
    }

    ID3D11Buffer ConstantBuffer(uint size) => device.CreateBuffer(new BufferDescription(size, BindFlags.ConstantBuffer));

    static ReadOnlyMemory<byte> Compile(string source, string entry, string profile)
    {
        var result = Compiler.Compile(source, entry, entry, profile, out var blob, out var errors);
        if (result.Failure || blob is null)
        {
            var message = errors?.AsString() ?? result.ToString();
            errors?.Dispose();
            throw new InvalidOperationException($"The shader {entry} did not compile: {message}");
        }
        errors?.Dispose();
        var bytes = blob.AsBytes();
        blob.Dispose();
        return bytes;
    }

    /// A structured buffer of the screen's flakes, read by `snow_vertex` from register t0.
    public (ID3D11Buffer buffer, ID3D11ShaderResourceView view) MakeFlakeBuffer(IReadOnlyList<FlakeInstance> flakes)
    {
        var array = flakes.ToArray();
        var stride = (uint)Marshal.SizeOf<FlakeInstance>();
        var description = new BufferDescription((uint)array.Length * stride, BindFlags.ShaderResource,
                                                ResourceUsage.Immutable, CpuAccessFlags.None,
                                                ResourceOptionFlags.BufferStructured, stride);
        var buffer = device.CreateBuffer(array, description);
        var view = device.CreateShaderResourceView(buffer,
            new ShaderResourceViewDescription(buffer, Format.Unknown, 0, (uint)array.Length));
        return (buffer, view);
    }

    public void Dispose()
    {
        textures.Dispose();
        foreach (var d in new IDisposable[] { spriteRun, spriteUniforms, pileDraw, pileUniforms, layerConstants, uniforms,
                                              linearSampler, noCull, premultipliedOver, spritePixel, spriteVertex,
                                              chunkPixel, chunkVertex, pilePixel, pileVertex, rainPixel, snowPixel, snowVertex })
            d.Dispose();
        composition?.Dispose();
        factory.Dispose();
        context.Dispose();
        device.Dispose();
    }
}

/// A growable structured buffer that the CPU rewrites each frame (sprites, pile strips, clumps).
/// D3D11 renames a buffer mapped with WriteDiscard, so no ring of buffers is needed as on Metal.
internal sealed class DynamicBuffer<T> : IDisposable where T : unmanaged
{
    readonly Gpu gpu;
    ID3D11Buffer? buffer;
    public ID3D11ShaderResourceView? view { get; private set; }
    int capacity;

    public DynamicBuffer(Gpu gpu) => this.gpu = gpu;

    /// Uploads `items` (count from the start) and returns the view, or null for none.
    public unsafe ID3D11ShaderResourceView? Upload(ReadOnlySpan<T> items)
    {
        if (items.Length == 0) return null;
        if (buffer is null || capacity < items.Length)
        {
            view?.Dispose();
            buffer?.Dispose();
            capacity = Math.Max(items.Length * 3 / 2, 256);
            var stride = (uint)sizeof(T);
            buffer = gpu.device.CreateBuffer(new BufferDescription((uint)capacity * stride, BindFlags.ShaderResource,
                ResourceUsage.Dynamic, CpuAccessFlags.Write, ResourceOptionFlags.BufferStructured, stride));
            view = gpu.device.CreateShaderResourceView(buffer,
                new ShaderResourceViewDescription(buffer, Format.Unknown, 0, (uint)capacity));
        }
        var mapped = gpu.context.Map(buffer, 0, MapMode.WriteDiscard);
        fixed (T* source = items)
            Buffer.MemoryCopy(source, (void*)mapped.DataPointer, (long)capacity * sizeof(T), (long)items.Length * sizeof(T));
        gpu.context.Unmap(buffer, 0);
        return view;
    }

    public void Dispose()
    {
        view?.Dispose();
        buffer?.Dispose();
    }
}

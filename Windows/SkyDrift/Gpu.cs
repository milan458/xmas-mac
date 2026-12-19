using CozyKit;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace SkyDrift;

/// The one Direct3D 11 device every screen shares, with the compiled snow shader and its fixed state.
/// The Mac's twin is SnowPipeline.swift.
internal sealed class Gpu : IDisposable
{
    public readonly ID3D11Device device;
    public readonly ID3D11DeviceContext context;
    public readonly IDXGIFactory2 factory;
    public readonly IDCompositionDevice? composition;
    public readonly bool software;

    public readonly ID3D11VertexShader snowVertex;
    public readonly ID3D11PixelShader snowPixel;
    public readonly ID3D11PixelShader rainPixel;
    public readonly ID3D11BlendState premultipliedOver;
    public readonly ID3D11RasterizerState noCull;
    public readonly ID3D11Buffer uniforms;
    public readonly ID3D11Buffer layerConstants;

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

        var vs = Compile(SnowShaderSource.vertexFunction, "vs_5_0");
        var ps = Compile(SnowShaderSource.fragmentFunction, "ps_5_0");
        var rain = Compile(SnowShaderSource.rainFragmentFunction, "ps_5_0");
        snowVertex = device.CreateVertexShader(vs.Span);
        snowPixel = device.CreatePixelShader(ps.Span);
        rainPixel = device.CreatePixelShader(rain.Span);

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

        uniforms = device.CreateBuffer(new BufferDescription(64, BindFlags.ConstantBuffer));
        layerConstants = device.CreateBuffer(new BufferDescription(32, BindFlags.ConstantBuffer));
    }

    static ReadOnlyMemory<byte> Compile(string entry, string profile)
    {
        var result = Compiler.Compile(SnowShaderSource.hlsl, entry, "SnowShaderSource", profile,
                                      out var blob, out var errors);
        if (result.Failure || blob is null)
        {
            var message = errors?.AsString() ?? result.ToString();
            errors?.Dispose();
            throw new InvalidOperationException($"The snow shader ({entry}) did not compile: {message}");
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
        var stride = (uint)System.Runtime.InteropServices.Marshal.SizeOf<FlakeInstance>();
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
        layerConstants.Dispose();
        uniforms.Dispose();
        noCull.Dispose();
        premultipliedOver.Dispose();
        rainPixel.Dispose();
        snowPixel.Dispose();
        snowVertex.Dispose();
        composition?.Dispose();
        factory.Dispose();
        context.Dispose();
        device.Dispose();
    }
}

using System.Runtime.InteropServices;

namespace CozyKit.Tests;

/// The HLSL snow shader (SnowShaderSource.hlsl) reads these structs straight from GPU buffers, so their
/// sizes and field order must match its declarations. Windows only: the Mac's Metal checks are in SnowTests.
public class HlslLayoutTests
{
    [Fact]
    public void testBufferLayoutsMatchTheShader()
    {
        XCTAssertEqual(Marshal.SizeOf<FlakeInstance>(), 32);
        XCTAssertEqual(Marshal.SizeOf<SnowUniforms>(), 64);
        XCTAssertEqual(Marshal.SizeOf<SnowLayerConstants>(), 32);
        XCTAssertEqual(Marshal.OffsetOf<SnowUniforms>(nameof(SnowUniforms.fallOffset)), (nint)16);
        XCTAssertEqual(Marshal.OffsetOf<SnowUniforms>(nameof(SnowUniforms.swayTime)), (nint)48);
        XCTAssertEqual(Marshal.OffsetOf<SnowLayerConstants>(nameof(SnowLayerConstants.cursor)), (nint)16);
        XCTAssertEqual(Marshal.SizeOf<PileVertex>(), 16);
        XCTAssertEqual(Marshal.SizeOf<PileUniforms>(), 16);
        XCTAssertEqual(Marshal.SizeOf<PileDrawConstants>(), 16);
        XCTAssertEqual(Marshal.SizeOf<SpriteInstance>(), 64);
        XCTAssertEqual(Marshal.SizeOf<SpriteUniforms>(), 16);
        XCTAssertEqual(Marshal.SizeOf<SpriteRunConstants>(), 16);
        XCTAssertEqual(Marshal.OffsetOf<SpriteInstance>(nameof(SpriteInstance.@params)), (nint)48);
    }

    [Fact]
    public void testTheShaderHasEveryEntryPoint()
    {
        foreach (var name in new[] { SnowShaderSource.vertexFunction, SnowShaderSource.fragmentFunction, SnowShaderSource.rainFragmentFunction,
                                     SnowShaderSource.pileVertexFunction, SnowShaderSource.pileFragmentFunction,
                                     SnowShaderSource.chunkVertexFunction, SnowShaderSource.chunkFragmentFunction })
            XCTAssertTrue(SnowShaderSource.hlsl.Contains(name + "("), name);
        foreach (var name in new[] { SpriteShaderSource.vertexFunction, SpriteShaderSource.fragmentFunction })
            XCTAssertTrue(SpriteShaderSource.hlsl.Contains(name + "("), name);
    }
}

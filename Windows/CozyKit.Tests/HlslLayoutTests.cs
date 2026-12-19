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
    }

    [Fact]
    public void testTheShaderHasEveryEntryPoint()
    {
        foreach (var name in new[] { SnowShaderSource.vertexFunction, SnowShaderSource.fragmentFunction, SnowShaderSource.rainFragmentFunction })
            XCTAssertTrue(SnowShaderSource.hlsl.Contains(name + "("), name);
    }
}

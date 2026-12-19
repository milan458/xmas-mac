// Twin of Tests/CozyKitTests/SnowTests.swift
using System.Runtime.InteropServices;

namespace CozyKit.Tests;

public class SnowTests
{
    [Fact]
    public void testLayoutsMatchShader()
    {
        XCTAssertEqual(Marshal.SizeOf<FlakeInstance>(), 32);
        XCTAssertEqual(Marshal.SizeOf<SnowUniforms>(), 64);
        XCTAssertEqual((int)Marshal.OffsetOf<SnowUniforms>(nameof(SnowUniforms.fallOffset)), 16);
        XCTAssertEqual((int)Marshal.OffsetOf<SnowUniforms>(nameof(SnowUniforms.windOffset)), 32);
        XCTAssertEqual((int)Marshal.OffsetOf<SnowUniforms>(nameof(SnowUniforms.swayTime)), 48);
        XCTAssertEqual((int)Marshal.OffsetOf<SnowUniforms>(nameof(SnowUniforms.swayScale)), 56);
    }

    [Fact]
    public void testFieldIsDeterministicAndScalesWithArea()
    {
        var small = SnowField.make(new Double2(1512, 982), seed: 42);
        var again = SnowField.make(new Double2(1512, 982), seed: 42);
        var large = SnowField.make(new Double2(3024, 1964), seed: 42);
        XCTAssertEqual(small.instances, again.instances);
        XCTAssertEqual(small.layerRanges.Count, SnowPreset.layers.Count);
        // The field holds enough flakes for Whiteout (maxIntensity); Blizzard draws countAtReference.
        var expected = SnowPreset.layers.Aggregate(0.0, (acc, l) => acc + l.countAtReference * SnowPreset.maxIntensity);
        XCTAssertEqual((double)small.instances.Count, expected, SnowPreset.layers.Count);
        XCTAssertEqual(large.instances.Count, small.instances.Count * 4, 4);
    }

    [Fact]
    public void testFlakeValuesStayInRange()
    {
        var field = SnowField.make(new Double2(1512, 982), seed: 7);
        for (int layer = 0; layer < field.layerRanges.Count; layer++)
        {
            var range = field.layerRanges[layer];
            var spec = SnowPreset.layers[layer];
            for (int i = range.lowerBound; i < range.upperBound; i++)
            {
                var flake = field.instances[i];
                XCTAssert(R.halfOpen(0f, 1f).contains(flake.a.x) && R.halfOpen(0f, 1f).contains(flake.a.y));
                XCTAssert(spec.size.contains(flake.a.z));
                // Speed factor times wrapCycles must be a whole number, or wrapping would make flakes jump.
                var k = flake.a.w * (float)SnowMath.wrapCycles;
                XCTAssertEqual(k, k.rounded(), 1e-4f);
                XCTAssert(SnowMath.speedFactorSteps.contains((int)k.rounded()));
                XCTAssert(spec.alpha.contains(flake.b.w));
            }
        }
    }

    [Fact]
    public void testDrawCountFollowsIntensity()
    {
        var field = SnowField.make(new Double2(1512, 982), seed: 1);
        int count(HalfOpenRange<int> r) => r.upperBound - r.lowerBound;
        XCTAssertEqual(field.drawCount(0, 0), 0);
        XCTAssertEqual(field.drawCount(0, SnowPreset.maxIntensity), count(field.layerRanges[0]));
        XCTAssertEqual(field.drawCount(0, 9), count(field.layerRanges[0]));
        // Blizzard (1) draws as many flakes as before the slider went past it.
        XCTAssertEqual(field.drawCount(0, 1), SnowPreset.layers[0].countAtReference, 1);
        XCTAssertEqual(field.drawCount(2, 0.5), SnowPreset.layers[2].countAtReference / 2, 1);
    }

    /// Wrapping the accumulated offsets must not move any flake on screen.
    [Fact]
    public void testWrappingIsSeamless()
    {
        var field = SnowField.make(new Double2(800, 600), seed: 3);
        var viewSize = new Float2(800, 600);
        var margin = SnowPreset.margin;
        var wrap = new Double2(800 + 2 * (double)margin.x, 600 + 2 * (double)margin.y);
        var fall = 123.25;
        var drift = -57.5;
        float swayTime = 3.5f;
        SnowUniforms uniforms(double fall, double drift, float swayTime)
            => new(viewSize, margin, Float4.repeating((float)fall), Float4.repeating((float)drift), swayTime, 1, 1);
        var @base = uniforms(fall, drift, swayTime);
        var wrapped = uniforms(fall + wrap.y * SnowMath.wrapCycles,
                               drift - wrap.x * SnowMath.wrapCycles,
                               swayTime + (float)SnowMath.swayPeriod);
        foreach (var flake in field.instances.Take(200))
        {
            var p = SnowMath.position(flake, 1, @base);
            var q = SnowMath.position(flake, 1, wrapped);
            var w = (float)wrap.x;
            // x may land on the other side of the wrap seam (off screen, inside the margin).
            var dx = Math.Abs(p.x - q.x);
            XCTAssert(Math.Min(dx, Math.Abs(dx - w)) < 0.05, $"x moved by {dx}");
            XCTAssertEqual(p.y, q.y, 0.05f);
        }
    }

    [Fact]
    public void testMotionStaysBounded()
    {
        var motion = new SnowMotion();
        var wrap = new Double2(1608, 1006);
        for (int n = 0; n < 200_000; n++)
        {
            motion.advance(1.0 / 60, 1, -30, SnowPreset.layers, wrap);
        }
        for (int i = 0; i < SnowPreset.layers.Count; i++)
        {
            XCTAssertLessThan(Math.Abs(motion.fall[i]), wrap.y * SnowMath.wrapCycles);
            XCTAssertLessThan(Math.Abs(motion.drift[i]), wrap.x * SnowMath.wrapCycles);
        }
        XCTAssertLessThan(motion.swayTime, SnowMath.swayPeriod);
    }

    [Fact]
    public void testWindStaysGentle()
    {
        var wind = new WindModel();
        for (var t = 0.0; t < 600; t += 0.5)
        {
            XCTAssertLessThan(Math.Abs(wind.velocity(t)), 40.0);
        }
    }

    [Fact(Skip = "Metal: see step 2")]
    public void testShaderCompiles() { }
}

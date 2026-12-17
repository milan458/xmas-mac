import XCTest
@testable import CozyKit
#if canImport(Metal)
import Metal
#endif

final class SnowTests: XCTestCase {
    func testLayoutsMatchShader() {
        XCTAssertEqual(MemoryLayout<FlakeInstance>.stride, 32)
        XCTAssertEqual(MemoryLayout<SnowUniforms>.stride, 64)
        XCTAssertEqual(MemoryLayout<SnowUniforms>.offset(of: \.fallOffset), 16)
        XCTAssertEqual(MemoryLayout<SnowUniforms>.offset(of: \.windOffset), 32)
        XCTAssertEqual(MemoryLayout<SnowUniforms>.offset(of: \.swayTime), 48)
        XCTAssertEqual(MemoryLayout<SnowUniforms>.offset(of: \.swayScale), 56)
    }

    func testFieldIsDeterministicAndScalesWithArea() {
        let small = SnowField.make(viewSize: SIMD2(1512, 982), seed: 42)
        let again = SnowField.make(viewSize: SIMD2(1512, 982), seed: 42)
        let large = SnowField.make(viewSize: SIMD2(3024, 1964), seed: 42)
        XCTAssertEqual(small.instances, again.instances)
        XCTAssertEqual(small.layerRanges.count, SnowPreset.layers.count)
        // The field holds enough flakes for Whiteout (maxIntensity); Blizzard draws countAtReference.
        let expected = SnowPreset.layers.reduce(0.0) { $0 + Double($1.countAtReference) * SnowPreset.maxIntensity }
        XCTAssertEqual(Double(small.instances.count), expected, accuracy: Double(SnowPreset.layers.count))
        XCTAssertEqual(large.instances.count, small.instances.count * 4, accuracy: 4)
    }

    func testFlakeValuesStayInRange() {
        let field = SnowField.make(viewSize: SIMD2(1512, 982), seed: 7)
        for (layer, range) in field.layerRanges.enumerated() {
            let spec = SnowPreset.layers[layer]
            for flake in field.instances[range] {
                XCTAssert((0..<1).contains(flake.a.x) && (0..<1).contains(flake.a.y))
                XCTAssert(spec.size.contains(flake.a.z))
                // Speed factor times wrapCycles must be a whole number, or wrapping would make flakes jump.
                let k = flake.a.w * Float(SnowMath.wrapCycles)
                XCTAssertEqual(k, k.rounded(), accuracy: 1e-4)
                XCTAssert(SnowMath.speedFactorSteps.contains(Int(k.rounded())))
                XCTAssert(spec.alpha.contains(flake.b.w))
            }
        }
    }

    func testDrawCountFollowsIntensity() {
        let field = SnowField.make(viewSize: SIMD2(1512, 982), seed: 1)
        XCTAssertEqual(field.drawCount(layer: 0, intensity: 0), 0)
        XCTAssertEqual(field.drawCount(layer: 0, intensity: SnowPreset.maxIntensity), field.layerRanges[0].count)
        XCTAssertEqual(field.drawCount(layer: 0, intensity: 9), field.layerRanges[0].count)
        // Blizzard (1) draws as many flakes as before the slider went past it.
        XCTAssertEqual(field.drawCount(layer: 0, intensity: 1), SnowPreset.layers[0].countAtReference, accuracy: 1)
        XCTAssertEqual(field.drawCount(layer: 2, intensity: 0.5), SnowPreset.layers[2].countAtReference / 2, accuracy: 1)
    }

    /// Wrapping the accumulated offsets must not move any flake on screen.
    func testWrappingIsSeamless() {
        let field = SnowField.make(viewSize: SIMD2(800, 600), seed: 3)
        let viewSize = SIMD2<Float>(800, 600)
        let margin = SnowPreset.margin
        let wrap = SIMD2<Double>(800 + 2 * Double(margin.x), 600 + 2 * Double(margin.y))
        let fall = 123.25
        let drift = -57.5
        let swayTime: Float = 3.5
        func uniforms(fall: Double, drift: Double, swayTime: Float) -> SnowUniforms {
            SnowUniforms(viewSize: viewSize, margin: margin,
                         fallOffset: SIMD4(repeating: Float(fall)), windOffset: SIMD4(repeating: Float(drift)),
                         swayTime: swayTime, opacity: 1, swayScale: 1)
        }
        let base = uniforms(fall: fall, drift: drift, swayTime: swayTime)
        let wrapped = uniforms(fall: fall + wrap.y * SnowMath.wrapCycles,
                               drift: drift - wrap.x * SnowMath.wrapCycles,
                               swayTime: swayTime + Float(SnowMath.swayPeriod))
        for flake in field.instances.prefix(200) {
            let p = SnowMath.position(of: flake, layer: 1, uniforms: base)
            let q = SnowMath.position(of: flake, layer: 1, uniforms: wrapped)
            let w = Float(wrap.x)
            // x may land on the other side of the wrap seam (off screen, inside the margin).
            let dx = abs(p.x - q.x)
            XCTAssert(min(dx, abs(dx - w)) < 0.05, "x moved by \(dx)")
            XCTAssertEqual(p.y, q.y, accuracy: 0.05)
        }
    }

    func testMotionStaysBounded() {
        var motion = SnowMotion()
        let wrap = SIMD2<Double>(1608, 1006)
        for _ in 0..<200_000 {
            motion.advance(dt: 1.0 / 60, speedMultiplier: 1, windVelocity: -30,
                           layers: SnowPreset.layers, wrapSize: wrap)
        }
        for i in 0..<SnowPreset.layers.count {
            XCTAssertLessThan(abs(motion.fall[i]), wrap.y * SnowMath.wrapCycles)
            XCTAssertLessThan(abs(motion.drift[i]), wrap.x * SnowMath.wrapCycles)
        }
        XCTAssertLessThan(motion.swayTime, SnowMath.swayPeriod)
    }

    func testWindStaysGentle() {
        let wind = WindModel()
        for t in stride(from: 0.0, to: 600, by: 0.5) {
            XCTAssertLessThan(abs(wind.velocity(at: t)), 40)
        }
    }

    #if canImport(Metal)
    func testShaderCompiles() throws {
        guard let device = MTLCreateSystemDefaultDevice() else {
            throw XCTSkip("No Metal device on this machine")
        }
        let library = try device.makeLibrary(source: SnowShaderSource.metal, options: nil)
        XCTAssertNotNil(library.makeFunction(name: SnowShaderSource.vertexFunction))
        XCTAssertNotNil(library.makeFunction(name: SnowShaderSource.fragmentFunction))
        XCTAssertNotNil(library.makeFunction(name: SnowShaderSource.pileVertexFunction))
        XCTAssertNotNil(library.makeFunction(name: SnowShaderSource.pileFragmentFunction))
        XCTAssertNotNil(library.makeFunction(name: SnowShaderSource.chunkVertexFunction))
        XCTAssertNotNil(library.makeFunction(name: SnowShaderSource.chunkFragmentFunction))
        XCTAssertNotNil(library.makeFunction(name: SnowShaderSource.rainFragmentFunction))
    }
    #endif
}

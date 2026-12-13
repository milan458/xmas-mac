import Foundation

/// One vertex of a settled-snow strip. Layout must match `struct PileVertex` in the shader.
public struct PileVertex: Equatable {
    /// x, y (screen-local points, y up), height above the edge at this vertex, pile height here.
    public var p: SIMD4<Float>

    public init(x: Float, y: Float, localY: Float, height: Float) {
        p = SIMD4(x, y, localY, height)
    }
}

/// Uniforms for the settled-snow pass. Layout must match `struct PileUniforms` (16 bytes).
public struct PileUniforms: Equatable {
    public var viewSize: SIMD2<Float>
    public var opacity: Float
    public var padding: Float = 0

    public init(viewSize: SIMD2<Float>, opacity: Float) {
        self.viewSize = viewSize
        self.opacity = opacity
    }
}

public enum PileGeometry {
    /// Depth of the soft shadow the snow casts onto the surface below its edge, in points.
    public static let shadowDepth: Float = 1.5
    /// Width of the anti-aliased band at the top of the snow, in points.
    public static let feather: Float = 1.0

    /// Appends one triangle strip covering `segment` of a pile: two vertices per cell boundary, from
    /// just below the edge (shadow) to just above the snow (feather). Returns the vertex count added.
    @discardableResult
    public static func appendStrip(heights: [Float], segment: Range<Int>, originX: Float, baselineY: Float,
                                   cellWidth: Float, into vertices: inout [PileVertex]) -> Int {
        guard !segment.isEmpty else { return 0 }
        let before = vertices.count
        for boundary in segment.lowerBound...segment.upperBound {
            let left = boundary - 1 >= segment.lowerBound ? heights[boundary - 1] : nil
            let right = boundary < segment.upperBound ? heights[boundary] : nil
            let h: Float
            switch (left, right) {
            case let (l?, r?): h = (l + r) / 2
            case let (l?, nil): h = l
            case let (nil, r?): h = r
            default: h = 0
            }
            let x = originX + Float(boundary) * cellWidth
            vertices.append(PileVertex(x: x, y: baselineY - shadowDepth, localY: -shadowDepth, height: h))
            vertices.append(PileVertex(x: x, y: baselineY + h + feather, localY: h + feather, height: h))
        }
        return vertices.count - before
    }
}

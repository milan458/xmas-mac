import CoreGraphics
import Metal

/// Small pieces of art drawn with Core Graphics until finished pictures replace them
/// (docs/assets.md lists what to make). Drawn white or neutral where the app tints them.
enum ProceduralArt {
    /// A glass bulb hanging from a dark socket, neutral white so it can be tinted. 64 x 96 px.
    static func bulb(_ library: TextureLibrary) -> MTLTexture? {
        library.texture(drawn: "_bulb", width: 64, height: 96) { context, _ in
            let space = CGColorSpace(name: CGColorSpace.sRGB)!
            // Glass: round at the bottom, narrowing to the neck.
            let glass = CGMutablePath()
            glass.move(to: CGPoint(x: 24, y: 70))
            glass.addCurve(to: CGPoint(x: 8, y: 30), control1: CGPoint(x: 20, y: 58), control2: CGPoint(x: 8, y: 46))
            glass.addArc(center: CGPoint(x: 32, y: 30), radius: 24, startAngle: .pi, endAngle: 0, clockwise: false)
            glass.addCurve(to: CGPoint(x: 40, y: 70), control1: CGPoint(x: 56, y: 46), control2: CGPoint(x: 44, y: 58))
            glass.closeSubpath()
            context.saveGState()
            context.addPath(glass)
            context.clip()
            let gradient = CGGradient(colorsSpace: space, colors: [
                CGColor(red: 1, green: 1, blue: 1, alpha: 1),
                CGColor(red: 0.86, green: 0.86, blue: 0.86, alpha: 1),
                CGColor(red: 0.62, green: 0.62, blue: 0.62, alpha: 1),
            ] as CFArray, locations: [0, 0.55, 1])!
            context.drawRadialGradient(gradient, startCenter: CGPoint(x: 28, y: 34), startRadius: 0,
                                       endCenter: CGPoint(x: 32, y: 32), endRadius: 34, options: [])
            context.restoreGState()
            // Highlight, upper left.
            context.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 0.9))
            context.fillEllipse(in: CGRect(x: 15, y: 34, width: 9, height: 16))
            // Socket.
            context.setFillColor(CGColor(red: 0.13, green: 0.14, blue: 0.13, alpha: 1))
            context.fill(CGRect(x: 21, y: 68, width: 22, height: 26))
            context.setFillColor(CGColor(red: 0.3, green: 0.31, blue: 0.3, alpha: 1))
            for y in stride(from: 72, to: 92, by: 6) { context.fill(CGRect(x: 21, y: y, width: 22, height: 1.5)) }
        }
    }
}

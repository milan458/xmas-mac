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
            for y in stride(from: CGFloat(72), to: 92, by: 6) { context.fill(CGRect(x: 21, y: y, width: 22, height: 1.5)) }
        }
    }

    /// A carrot nose pointing right. 128 x 40 px.
    static func carrot(_ library: TextureLibrary) -> MTLTexture? {
        library.texture(drawn: "_carrot", width: 128, height: 40) { context, _ in
            let space = CGColorSpace(name: CGColorSpace.sRGB)!
            let cone = CGMutablePath()
            cone.move(to: CGPoint(x: 4, y: 6))
            cone.addQuadCurve(to: CGPoint(x: 124, y: 21), control: CGPoint(x: 70, y: 8))
            cone.addQuadCurve(to: CGPoint(x: 4, y: 34), control: CGPoint(x: 70, y: 30))
            cone.closeSubpath()
            context.saveGState()
            context.addPath(cone)
            context.clip()
            let gradient = CGGradient(colorsSpace: space, colors: [
                CGColor(red: 1.0, green: 0.62, blue: 0.25, alpha: 1),
                CGColor(red: 0.93, green: 0.42, blue: 0.08, alpha: 1),
                CGColor(red: 0.62, green: 0.24, blue: 0.04, alpha: 1),
            ] as CFArray, locations: [0, 0.5, 1])!
            context.drawLinearGradient(gradient, start: CGPoint(x: 0, y: 34), end: CGPoint(x: 0, y: 6), options: [])
            context.setStrokeColor(CGColor(red: 0.55, green: 0.22, blue: 0.05, alpha: 0.6))
            context.setLineWidth(1.5)
            for x in stride(from: 22.0, to: 100.0, by: 17.0) {
                context.move(to: CGPoint(x: x, y: 8))
                context.addLine(to: CGPoint(x: x + 3, y: 16))
            }
            context.strokePath()
            context.restoreGState()
        }
    }

    /// A small snow plough facing right, blade at the front. A stylised stand-in until the owner
    /// picks realistic or stylised and a finished picture is made. 360 x 200 px, ground at y = 0.
    static func plough(_ library: TextureLibrary) -> MTLTexture? {
        library.texture(drawn: "_plough", width: 360, height: 200) { context, _ in
            let space = CGColorSpace(name: CGColorSpace.sRGB)!
            func fill(_ rect: CGRect, radius: CGFloat, _ colors: [CGColor], vertical: Bool = true) {
                let path = CGPath(roundedRect: rect, cornerWidth: radius, cornerHeight: radius, transform: nil)
                context.saveGState()
                context.addPath(path)
                context.clip()
                let gradient = CGGradient(colorsSpace: space, colors: colors as CFArray, locations: nil)!
                let start = vertical ? CGPoint(x: rect.minX, y: rect.maxY) : CGPoint(x: rect.minX, y: rect.minY)
                let end = vertical ? CGPoint(x: rect.minX, y: rect.minY) : CGPoint(x: rect.maxX, y: rect.minY)
                context.drawLinearGradient(gradient, start: start, end: end, options: [])
                context.restoreGState()
            }
            let red = [CGColor(red: 0.95, green: 0.33, blue: 0.2, alpha: 1), CGColor(red: 0.62, green: 0.12, blue: 0.08, alpha: 1)]
            let steel = [CGColor(red: 0.86, green: 0.88, blue: 0.9, alpha: 1), CGColor(red: 0.45, green: 0.48, blue: 0.52, alpha: 1)]
            let glass = [CGColor(red: 0.75, green: 0.86, blue: 0.95, alpha: 1), CGColor(red: 0.28, green: 0.38, blue: 0.5, alpha: 1)]
            // Body and cab.
            fill(CGRect(x: 30, y: 40, width: 230, height: 62), radius: 12, red)
            fill(CGRect(x: 70, y: 96, width: 110, height: 80), radius: 14, red)
            fill(CGRect(x: 84, y: 108, width: 82, height: 54), radius: 8, glass)
            context.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 0.35))
            context.fill(CGRect(x: 90, y: 140, width: 30, height: 16))
            // Beacon.
            fill(CGRect(x: 114, y: 174, width: 22, height: 14), radius: 6,
                 [CGColor(red: 1, green: 0.78, blue: 0.2, alpha: 1), CGColor(red: 0.85, green: 0.45, blue: 0.05, alpha: 1)])
            // Arm and blade.
            fill(CGRect(x: 250, y: 50, width: 50, height: 14), radius: 4, steel)
            let blade = CGMutablePath()
            blade.move(to: CGPoint(x: 292, y: 4))
            blade.addQuadCurve(to: CGPoint(x: 300, y: 112), control: CGPoint(x: 336, y: 54))
            blade.addLine(to: CGPoint(x: 316, y: 116))
            blade.addQuadCurve(to: CGPoint(x: 316, y: 0), control: CGPoint(x: 356, y: 56))
            blade.closeSubpath()
            context.saveGState()
            context.addPath(blade)
            context.clip()
            let bladeGradient = CGGradient(colorsSpace: space, colors: [
                CGColor(red: 1, green: 0.8, blue: 0.2, alpha: 1), CGColor(red: 0.8, green: 0.5, blue: 0.05, alpha: 1),
            ] as CFArray, locations: nil)!
            context.drawLinearGradient(bladeGradient, start: CGPoint(x: 290, y: 116), end: CGPoint(x: 340, y: 0), options: [])
            context.restoreGState()
            // Wheels.
            for x in [78.0, 214.0] {
                context.setFillColor(CGColor(red: 0.08, green: 0.08, blue: 0.09, alpha: 1))
                context.fillEllipse(in: CGRect(x: x - 34, y: 0, width: 68, height: 68))
                context.setFillColor(CGColor(red: 0.55, green: 0.57, blue: 0.6, alpha: 1))
                context.fillEllipse(in: CGRect(x: x - 15, y: 19, width: 30, height: 30))
                context.setFillColor(CGColor(red: 0.3, green: 0.31, blue: 0.33, alpha: 1))
                context.fillEllipse(in: CGRect(x: x - 6, y: 28, width: 12, height: 12))
            }
        }
    }
}

import AppKit
import QuartzCore
import ScreenSaver

/// The screen saver: falling snow over a night sky, with a drift slowly building along the bottom.
///
/// Built only from Core Animation layers (a gradient, three depth layers of emitted flakes, and a
/// drift shape that grows by animation). Core Animation runs it on the GPU by itself, so it does not
/// depend on the screen saver host calling `animateOneFrame`, or on Metal inside that host, which
/// are the fragile parts on macOS 14 and later. Built as a dynamic library and wrapped in
/// CozyApp.saver by scripts/bundle.sh.
@objc(CozySaverView)
final class CozySaverView: ScreenSaverView {
    private let sky = CAGradientLayer()
    private var emitters: [CAEmitterLayer] = []
    private let drift = CAShapeLayer()
    private var stopObserver: NSObjectProtocol?
    private var builtFor: CGSize = .zero

    override init?(frame: NSRect, isPreview: Bool) {
        super.init(frame: frame, isPreview: isPreview)
        setUp()
    }

    required init?(coder: NSCoder) {
        super.init(coder: coder)
        setUp()
    }

    deinit {
        if let stopObserver { DistributedNotificationCenter.default().removeObserver(stopObserver) }
    }

    private func setUp() {
        NSLog("CozyApp saver: starting (preview: \(isPreview), size: \(bounds.size))")
        animationTimeInterval = 1.0 / 2
        wantsLayer = true
        let root = CALayer()
        root.backgroundColor = NSColor.black.cgColor
        layer = root

        // A deep blue night, a little lighter towards the horizon.
        sky.colors = [NSColor(calibratedRed: 0.10, green: 0.15, blue: 0.27, alpha: 1).cgColor,
                      NSColor(calibratedRed: 0.02, green: 0.04, blue: 0.10, alpha: 1).cgColor]
        sky.startPoint = CGPoint(x: 0.5, y: 0)
        sky.endPoint = CGPoint(x: 0.5, y: 1)
        root.addSublayer(sky)

        drift.fillColor = NSColor(calibratedRed: 0.93, green: 0.95, blue: 0.99, alpha: 1).cgColor
        drift.shadowColor = NSColor(calibratedRed: 0.6, green: 0.7, blue: 0.9, alpha: 1).cgColor
        drift.shadowOpacity = 0.6
        drift.shadowRadius = 6
        drift.shadowOffset = .zero
        root.addSublayer(drift)

        // Far to near; the near flakes fall in front of the drift.
        for depth in 0..<3 {
            let emitter = CAEmitterLayer()
            emitters.append(emitter)
            if depth == 2 { root.addSublayer(emitter) } else { root.insertSublayer(emitter, below: drift) }
        }

        // Since macOS 14 the host can keep a saver alive after it is dismissed: stop then.
        stopObserver = DistributedNotificationCenter.default().addObserver(
            forName: Notification.Name("com.apple.screensaver.willstop"), object: nil, queue: .main
        ) { [weak self] _ in
            self?.emitters.forEach { $0.birthRate = 0 }
        }
        layoutLayers()
    }

    override func layout() {
        super.layout()
        layoutLayers()
    }

    override func startAnimation() {
        super.startAnimation()
        emitters.forEach { $0.birthRate = 1 }
        layoutLayers()
    }

    override func stopAnimation() {
        super.stopAnimation()
        emitters.forEach { $0.birthRate = 0 }
    }

    override func animateOneFrame() {
        // Everything is animated by Core Animation; just keep the layers matched to the size.
        layoutLayers()
    }

    override var hasConfigureSheet: Bool { false }
    override var configureSheet: NSWindow? { nil }

    private func layoutLayers() {
        let size = bounds.size
        guard size.width > 0, size.height > 0, size != builtFor else { return }
        builtFor = size
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        sky.frame = bounds
        let scale = isPreview ? 0.35 : 1
        // About the app's "Steady" amount: more flakes on bigger screens.
        let area = Double(size.width * size.height) / (1440 * 900)
        let flake = CozySaverView.flakeImage
        for (depth, emitter) in emitters.enumerated() {
            emitter.frame = bounds
            emitter.emitterShape = .line
            emitter.emitterPosition = CGPoint(x: size.width / 2, y: size.height + 30)
            emitter.emitterSize = CGSize(width: size.width * 1.3, height: 1)
            emitter.renderMode = .unordered
            emitter.emitterCells = [CozySaverView.cell(depth: depth, height: Double(size.height), image: flake,
                                                       rate: Float(area * scale))]
            // Start part-way through so the screen is already full of snow.
            emitter.beginTime = CACurrentMediaTime() - 30
        }
        // A drift with a soft, uneven top that grows over ten minutes.
        let maxHeight = size.height * 0.08
        drift.frame = CGRect(x: 0, y: 0, width: size.width, height: maxHeight)
        drift.path = CozySaverView.driftPath(width: size.width, height: maxHeight)
        drift.anchorPoint = CGPoint(x: 0.5, y: 0)
        drift.position = CGPoint(x: size.width / 2, y: 0)
        CATransaction.commit()
        let grow = CABasicAnimation(keyPath: "transform.scale.y")
        grow.fromValue = 0.15
        grow.toValue = 1
        grow.duration = 600
        grow.fillMode = .forwards
        grow.isRemovedOnCompletion = false
        drift.add(grow, forKey: "grow")
    }

    /// One depth layer: far flakes are small, slow and dim; near ones big, faster and bright.
    private static func cell(depth: Int, height: Double, image: CGImage?, rate: Float) -> CAEmitterCell {
        let cell = CAEmitterCell()
        cell.contents = image
        let speed: [CGFloat] = [28, 46, 72]
        let sizes: [CGFloat] = [0.10, 0.17, 0.28] // of the 32 px image
        let births: [Float] = [26, 16, 7]
        let alphas: [Float] = [0.45, 0.7, 0.9]
        cell.birthRate = births[depth] * rate
        cell.velocity = speed[depth]
        cell.velocityRange = speed[depth] * 0.3
        cell.emissionLongitude = -.pi / 2
        cell.emissionRange = 0.12
        cell.xAcceleration = 3 + CGFloat(depth) * 2
        cell.yAcceleration = -2
        cell.lifetime = Float(height / Double(speed[depth]) * 1.4 + 10)
        cell.scale = sizes[depth]
        cell.scaleRange = sizes[depth] * 0.4
        cell.alphaRange = 0.2
        cell.color = NSColor(white: 1, alpha: CGFloat(alphas[depth])).cgColor
        cell.spin = 0
        cell.spinRange = 0.6
        return cell
    }

    /// A soft round flake, white fading to clear.
    private static let flakeImage: CGImage? = {
        let size = 32
        guard let context = CGContext(data: nil, width: size, height: size, bitsPerComponent: 8, bytesPerRow: 0,
                                      space: CGColorSpaceCreateDeviceRGB(),
                                      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        let colours = [CGColor(gray: 1, alpha: 1), CGColor(gray: 1, alpha: 0.6), CGColor(gray: 1, alpha: 0)] as CFArray
        guard let gradient = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: colours,
                                        locations: [0, 0.45, 1]) else { return nil }
        let centre = CGPoint(x: size / 2, y: size / 2)
        context.drawRadialGradient(gradient, startCenter: centre, startRadius: 0, endCenter: centre,
                                   endRadius: CGFloat(size) / 2, options: [])
        return context.makeImage()
    }()

    /// The top of the drift: gentle rolling bumps, flat at the bottom.
    private static func driftPath(width: CGFloat, height: CGFloat) -> CGPath {
        let path = CGMutablePath()
        path.move(to: CGPoint(x: 0, y: 0))
        let steps = max(8, Int(width / 12))
        for i in 0...steps {
            let x = width * CGFloat(i) / CGFloat(steps)
            let t = Double(x / max(width, 1))
            let bumps = 0.72 + 0.14 * sin(t * 9.1 + 0.6) + 0.09 * sin(t * 23.7 + 2.1) + 0.05 * sin(t * 51.3)
            path.addLine(to: CGPoint(x: x, y: height * CGFloat(bumps)))
        }
        path.addLine(to: CGPoint(x: width, y: 0))
        path.closeSubpath()
        return path
    }
}

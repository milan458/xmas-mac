import AppKit
import CozyKit
import ImageIO
import QuartzCore
import ScreenSaver

/// The screen saver: a painted scene for the season, slowly panning and crossfading to the next every
/// few minutes, with the season falling over it (snow and a growing drift in winter, petals in spring,
/// fireflies in summer, leaves in autumn).
///
/// Built only from Core Animation layers, which run on the GPU by themselves, so it does not depend on
/// the screen saver host calling `animateOneFrame`, or on Metal inside that host, which are the fragile
/// parts on macOS 14 and later. Built as a dynamic library and wrapped in CozyApp.saver by
/// scripts/bundle.sh, which also copies the scenes (Assets/SaverScenes) and the particle pictures in.
@objc(CozySaverView)
final class CozySaverView: ScreenSaverView {
    /// How long each scene stays before the next fades in.
    private static let sceneSeconds: TimeInterval = 240
    private static let fadeSeconds: TimeInterval = 5

    private let sky = CAGradientLayer()
    private let sceneLayers = [CALayer(), CALayer()]
    private var front = 0
    private let shade = CAGradientLayer()
    private var emitters: [CAEmitterLayer] = []
    private let drift = CAShapeLayer()
    private var stopObserver: NSObjectProtocol?
    private var sceneTimer: Timer?
    private var builtFor: CGSize = .zero
    private var particleCache: [String: CGImage] = [:]

    private let season: Season
    private let sceneURLs: [URL]
    private var sceneIndex = 0

    override init?(frame: NSRect, isPreview: Bool) {
        let picked = CozySaverView.pickSeason()
        season = picked.season
        sceneURLs = picked.scenes
        super.init(frame: frame, isPreview: isPreview)
        setUp()
    }

    required init?(coder: NSCoder) {
        let picked = CozySaverView.pickSeason()
        season = picked.season
        sceneURLs = picked.scenes
        super.init(coder: coder)
        setUp()
    }

    deinit {
        sceneTimer?.invalidate()
        if let stopObserver { DistributedNotificationCenter.default().removeObserver(stopObserver) }
    }

    private static var bundle: Bundle { Bundle(for: CozySaverView.self) }

    /// The season by the calendar, and its scenes in a shuffled order.
    private static func pickSeason() -> (season: Season, scenes: [URL]) {
        let month = Calendar.current.component(.month, from: Date())
        let south = Season.guessSouthernHemisphere(timeZoneID: TimeZone.current.identifier)
        let season = Season.of(month: month, southernHemisphere: south)
        guard let folder = bundle.resourceURL?.appendingPathComponent("Scenes"),
              let all = try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)
        else { return (season, []) }
        let mine = all.filter { $0.lastPathComponent.hasPrefix(season.rawValue + "_") }.shuffled()
        return (season, mine)
    }

    private func setUp() {
        NSLog("CozyApp saver: starting (preview: \(isPreview), size: \(bounds.size), "
              + "season: \(season.rawValue), scenes: \(sceneURLs.count))")
        animationTimeInterval = 1.0 / 2
        wantsLayer = true
        let root = CALayer()
        root.backgroundColor = NSColor.black.cgColor
        root.masksToBounds = true
        layer = root

        // Shown only if no scene picture could be loaded: a deep blue night.
        sky.colors = [NSColor(calibratedRed: 0.10, green: 0.15, blue: 0.27, alpha: 1).cgColor,
                      NSColor(calibratedRed: 0.02, green: 0.04, blue: 0.10, alpha: 1).cgColor]
        sky.startPoint = CGPoint(x: 0.5, y: 0)
        sky.endPoint = CGPoint(x: 0.5, y: 1)
        root.addSublayer(sky)

        for scene in sceneLayers {
            scene.contentsGravity = .resizeAspectFill
            scene.opacity = 0
            root.addSublayer(scene)
        }

        // A little darker at the top so pale flakes stand out against a bright sky.
        shade.colors = [NSColor(white: 0, alpha: 0).cgColor, NSColor(white: 0, alpha: 0.28).cgColor]
        shade.locations = [0.45, 1]
        shade.startPoint = CGPoint(x: 0.5, y: 0)
        shade.endPoint = CGPoint(x: 0.5, y: 1)
        // Everything over the scenes gets a fixed depth above them: the scene fading in is raised to
        // zPosition 1 over the one fading out, and must never cover the snow.
        shade.zPosition = 10
        root.addSublayer(shade)

        drift.fillColor = NSColor(calibratedRed: 0.93, green: 0.95, blue: 0.99, alpha: 1).cgColor
        drift.shadowColor = NSColor(calibratedRed: 0.6, green: 0.7, blue: 0.9, alpha: 1).cgColor
        drift.shadowOpacity = 0.6
        drift.shadowRadius = 6
        drift.shadowOffset = .zero
        drift.isHidden = season != .winter
        drift.zPosition = 12
        root.addSublayer(drift)

        // Far to near; the near layer falls in front of the drift.
        for depth in 0..<3 {
            let emitter = CAEmitterLayer()
            emitters.append(emitter)
            emitter.zPosition = depth == 2 ? 13 : 11
            if depth == 2 { root.addSublayer(emitter) } else { root.insertSublayer(emitter, below: drift) }
        }

        // Since macOS 14 the host can keep a saver alive after it is dismissed: stop then.
        stopObserver = DistributedNotificationCenter.default().addObserver(
            forName: Notification.Name("com.apple.screensaver.willstop"), object: nil, queue: .main
        ) { [weak self] _ in
            self?.pause()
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
        startSceneTimer()
    }

    override func stopAnimation() {
        super.stopAnimation()
        pause()
    }

    private func pause() {
        emitters.forEach { $0.birthRate = 0 }
        sceneTimer?.invalidate()
        sceneTimer = nil
    }

    override func animateOneFrame() {
        // Everything is animated by Core Animation; just keep the layers matched to the size.
        layoutLayers()
    }

    override var hasConfigureSheet: Bool { false }
    override var configureSheet: NSWindow? { nil }

    // MARK: Scenes

    private func startSceneTimer() {
        sceneTimer?.invalidate()
        guard sceneURLs.count > 1 else { return }
        let timer = Timer(timeInterval: CozySaverView.sceneSeconds, repeats: true) { [weak self] _ in
            guard let self else { return }
            self.sceneIndex = (self.sceneIndex + 1) % self.sceneURLs.count
            self.showScene(fade: CozySaverView.fadeSeconds)
        }
        RunLoop.main.add(timer, forMode: .common)
        sceneTimer = timer
    }

    /// Fades the current scene in over the old one and starts its slow pan.
    private func showScene(fade: TimeInterval) {
        guard !sceneURLs.isEmpty, let image = loadScene(sceneURLs[sceneIndex]) else { return }
        let incoming = sceneLayers[1 - front]
        let outgoing = sceneLayers[front]
        front = 1 - front

        CATransaction.begin()
        CATransaction.setDisableActions(true)
        incoming.removeAllAnimations()
        incoming.frame = bounds
        incoming.contents = image
        incoming.transform = CATransform3DIdentity
        incoming.zPosition = 1
        outgoing.zPosition = 0
        incoming.opacity = 1
        outgoing.opacity = 0
        CATransaction.commit()

        if fade > 0 {
            let fadeIn = CABasicAnimation(keyPath: "opacity")
            fadeIn.fromValue = 0
            fadeIn.toValue = 1
            fadeIn.duration = fade
            incoming.add(fadeIn, forKey: "fade")
            let fadeOut = CABasicAnimation(keyPath: "opacity")
            fadeOut.fromValue = 1
            fadeOut.toValue = 0
            fadeOut.duration = fade
            outgoing.add(fadeOut, forKey: "fade")
        }

        // A slow push in, drifting to one side or the other.
        let direction: CGFloat = sceneIndex % 2 == 0 ? 1 : -1
        var end = CATransform3DMakeScale(1.08, 1.08, 1)
        end = CATransform3DTranslate(end, direction * bounds.width * 0.025, bounds.height * 0.01, 0)
        let pan = CABasicAnimation(keyPath: "transform")
        pan.fromValue = CATransform3DIdentity
        pan.toValue = end
        pan.duration = CozySaverView.sceneSeconds + CozySaverView.fadeSeconds * 2
        pan.fillMode = .forwards
        pan.isRemovedOnCompletion = false
        incoming.add(pan, forKey: "pan")
    }

    /// Decodes a scene no larger than the screen needs (small in the System Settings preview).
    private func loadScene(_ url: URL) -> CGImage? {
        let scale = window?.backingScaleFactor ?? NSScreen.main?.backingScaleFactor ?? 2
        let longest = max(bounds.width, bounds.height) * scale * 1.1
        guard longest > 0, let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
        let options: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceThumbnailMaxPixelSize: Int(longest),
            kCGImageSourceCreateThumbnailWithTransform: true,
        ]
        let image = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary)
        if image == nil { NSLog("CozyApp saver: could not load \(url.lastPathComponent)") }
        return image
    }

    // MARK: Layout

    private func layoutLayers() {
        let size = bounds.size
        guard size.width > 0, size.height > 0, size != builtFor else { return }
        builtFor = size
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        sky.frame = bounds
        shade.frame = bounds
        sceneLayers.forEach { $0.frame = bounds }
        let scale = isPreview ? 0.35 : 1
        // About the app's "Steady" amount: more on bigger screens.
        let rate = Float(Double(size.width * size.height) / (1440 * 900) * scale)
        for (depth, emitter) in emitters.enumerated() {
            emitter.frame = bounds
            emitter.renderMode = .unordered
            emitter.emitterCells = cells(depth: depth, height: Double(size.height), rate: rate)
            if season == .summer {
                // Fireflies rise out of the lower half of the picture.
                emitter.emitterShape = .rectangle
                emitter.emitterMode = .surface
                emitter.emitterPosition = CGPoint(x: size.width / 2, y: size.height * 0.28)
                emitter.emitterSize = CGSize(width: size.width, height: size.height * 0.5)
                emitter.beginTime = CACurrentMediaTime() - 8
            } else {
                emitter.emitterShape = .line
                emitter.emitterMode = .volume
                emitter.emitterPosition = CGPoint(x: size.width / 2, y: size.height + 40)
                emitter.emitterSize = CGSize(width: size.width * 1.3, height: 1)
                // Start part-way through so the screen is already full.
                emitter.beginTime = CACurrentMediaTime() - 30
            }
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

        showScene(fade: 0)
    }

    // MARK: Particles

    private func cells(depth: Int, height: Double, rate: Float) -> [CAEmitterCell] {
        switch season {
        case .winter:
            return [CozySaverView.snowCell(depth: depth, height: height, rate: rate)]
        case .summer:
            return depth == 1 ? [CozySaverView.fireflyCell(rate: rate)] : []
        case .spring:
            guard depth != 1 else { return [] }
            let names = ["petal_1", "petal_2", "petal_3", "petal_4", "blossom_1", "blossom_2", "blossom_3"]
            return names.compactMap {
                fallingCell(name: $0, near: depth == 2, height: height, rate: rate * 2.4 / Float(names.count),
                            size: $0.hasPrefix("petal") ? 16 : 22)
            }
        case .autumn:
            guard depth != 1 else { return [] }
            let names = (1...8).map { "leaf_\($0)" }
            return names.compactMap {
                fallingCell(name: $0, near: depth == 2, height: height, rate: rate * 1.8 / Float(names.count),
                            size: 30)
            }
        }
    }

    /// One depth layer of snow: far flakes are small, slow and dim; near ones big, faster and bright.
    private static func snowCell(depth: Int, height: Double, rate: Float) -> CAEmitterCell {
        let cell = CAEmitterCell()
        cell.contents = flakeImage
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
        cell.spinRange = 0.6
        return cell
    }

    /// A petal or leaf that tumbles down and drifts sideways. `size` is its near size in points.
    private func fallingCell(name: String, near: Bool, height: Double, rate: Float, size: CGFloat) -> CAEmitterCell? {
        guard let image = particleImage(name) else { return nil }
        let cell = CAEmitterCell()
        cell.contents = image
        let speed: CGFloat = near ? 55 : 32
        cell.birthRate = rate * (near ? 0.4 : 0.6)
        cell.velocity = speed
        cell.velocityRange = speed * 0.35
        cell.emissionLongitude = -.pi / 2
        cell.emissionRange = 0.5
        cell.xAcceleration = near ? 9 : 5
        cell.yAcceleration = -3
        cell.lifetime = Float(height / Double(speed) * 1.5 + 10)
        cell.scale = size * (near ? 1 : 0.6) / CGFloat(max(image.width, image.height, 1))
        cell.scaleRange = cell.scale * 0.3
        cell.spin = 0.4
        cell.spinRange = 2.4
        cell.color = NSColor(white: 1, alpha: near ? 1 : 0.75).cgColor
        return cell
    }

    /// Fireflies: soft warm lights that wander up slowly and fade.
    private static func fireflyCell(rate: Float) -> CAEmitterCell {
        let cell = CAEmitterCell()
        cell.contents = flakeImage
        cell.birthRate = 2.5 * rate
        cell.velocity = 9
        cell.velocityRange = 9
        cell.emissionRange = .pi * 2
        cell.yAcceleration = 1.5
        cell.lifetime = 7
        cell.lifetimeRange = 3
        cell.scale = 0.22
        cell.scaleRange = 0.08
        cell.color = NSColor(calibratedRed: 1, green: 0.93, blue: 0.45, alpha: 0.95).cgColor
        cell.alphaRange = 0.4
        cell.alphaSpeed = -0.13
        return cell
    }

    private func particleImage(_ name: String) -> CGImage? {
        if let cached = particleCache[name] { return cached }
        guard let url = CozySaverView.bundle.url(forResource: name, withExtension: "png", subdirectory: "Particles"),
              let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let image = CGImageSourceCreateImageAtIndex(source, 0, nil) else { return nil }
        particleCache[name] = image
        return image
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

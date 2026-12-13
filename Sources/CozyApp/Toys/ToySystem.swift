import AppKit
import CozyKit
import Metal
import QuartzCore

enum ToyKind: Hashable, CaseIterable {
    case tree, gift, campfire
}

/// One toy ready to draw, in global Cocoa coordinates.
struct ToyDrawable {
    var kind: ToyKind
    /// Bottom centre of the picture.
    var base: SIMD2<Double>
    /// Width and height in points.
    var size: SIMD2<Double>
    var alpha: Double
    /// Velocity of the window it stands on, for dead reckoning between window polls.
    var velocity: SIMD2<Float>
    var timestamp: CFTimeInterval
}

/// String lights along one window's top edge, in global Cocoa coordinates.
struct LightsDrawable {
    /// The window's top-left corner.
    var origin: SIMD2<Double>
    var velocity: SIMD2<Float>
    var timestamp: CFTimeInterval
    var lights: LightString
    /// Parts hidden by windows in front are not drawn.
    var bulbVisible: [Bool]
    var segmentVisible: [Bool]
}

/// Places the finished pictures (docs/assets.md): the tree and gift stand on a window's top edge
/// (or on the ground if no window has room), the campfire on the ground of the main screen, where
/// it melts a hollow in the drift. Runs on the main thread; renderers call `step(now:)` and read
/// `drawables`.
final class ToySystem {
    struct Bulb {
        var position: SIMD2<Float> // 0...1 across the tree picture, y up
        var seed: Float
    }

    // Picture proportions (width / height), from the bundled files.
    static let treeAspect = 598.0 / 720.0
    static let giftAspect = 264.0 / 256.0
    static let campfireAspect = 640.0 / 426.0
    static let flameAspect = 360.0 / 498.0

    private static let treeHeightOnWindow = 170.0
    private static let treeHeightOnGround = 230.0
    private static let giftHeightOnWindow = 50.0
    private static let giftHeightOnGround = 66.0
    private static let campfireWidth = 190.0
    /// Points per second melted at the middle of the fire.
    private static let meltRate: Float = 6
    private static let fadeDuration = 0.25
    /// Room the menu bar takes at the top of a screen.
    private static let menuBarAllowance = 28.0

    var showTree = false { didSet { if showTree != oldValue { layout() } } }
    var showGift = false { didSet { if showGift != oldValue { layout() } } }
    var showCampfire = false {
        didSet {
            guard showCampfire != oldValue else { return }
            if !showCampfire { flame?.pause() }
            layout()
        }
    }

    var showLights = false { didSet { if showLights != oldValue { layout() } } }
    /// Lights hang in front of windows, so they are skipped while snow is drawn behind windows.
    var behindWindows = false { didSet { if behindWindows != oldValue { layout() } } }

    var isActive: Bool { showTree || showGift || showCampfire || showLights }

    private(set) var lights: [LightsDrawable] = []
    private var lightCache: [CGWindowID: (width: CGFloat, lights: LightString)] = [:]
    private static let maxLitWindows = 8

    private(set) var drawables: [ToyDrawable] = []
    let bulbs: [Bulb]

    private let settled: SettledSnow
    private let device: MTLDevice
    private var snapshot = WindowSnapshot.empty
    private var screens: [CGRect] = []
    private var hostWindow: CGWindowID?
    private var placements: [ToyKind: Placement] = [:]
    private var alphas: [ToyKind: Double] = [:]
    private var lastStep: CFTimeInterval = 0
    private var lastMelt: CFTimeInterval = 0
    private var flame: FlameVideo?
    private var flameTried = false

    private struct Placement {
        var base: SIMD2<Double>
        var size: SIMD2<Double>
        var visible: Bool
        var velocity: SIMD2<Float>
        /// On the ground: the base rides on the drift at this global x.
        var onGround: Bool
    }

    init(settled: SettledSnow, device: MTLDevice) {
        self.settled = settled
        self.device = device
        self.bulbs = ToySystem.loadBulbs()
    }

    func updateScreens() {
        screens = NSScreen.screens.map(\.frame)
        layout()
    }

    func update(snapshot: WindowSnapshot) {
        self.snapshot = snapshot
        guard isActive else { return }
        layout()
    }

    /// The current frame of the flame clip, if it is bundled and playing.
    func flameTexture(hostTime: CFTimeInterval) -> MTLTexture? {
        guard showCampfire else { return nil }
        if flame == nil && !flameTried {
            flameTried = true
            flame = FlameVideo(device: device)
        }
        flame?.play()
        return flame?.texture(hostTime: hostTime)
    }

    /// Eases fades, keeps ground toys on top of the drift and melts snow under the fire. Every
    /// screen's renderer calls this each frame; only the first call per frame does anything.
    func step(now: CFTimeInterval) {
        let dt = now - lastStep
        guard dt > 0.004 else { return }
        lastStep = now
        guard isActive || !drawables.isEmpty else { return }

        if showCampfire, let fire = placements[.campfire], now - lastMelt > 0.2 {
            let meltDt = min(now - lastMelt, 0.5)
            lastMelt = now
            settled.meltGround(atGlobalX: fire.base.x, halfWidth: fire.size.x * 0.75,
                               amount: ToySystem.meltRate * Float(meltDt))
        }

        var output: [ToyDrawable] = []
        for kind in ToyKind.allCases {
            let target: Double = (placements[kind]?.visible ?? false) ? 1 : 0
            var alpha = alphas[kind] ?? 0
            let step = min(dt, 0.1) / ToySystem.fadeDuration
            alpha = target > alpha ? min(target, alpha + step) : max(target, alpha - step)
            alphas[kind] = alpha
            guard alpha > 0, var placement = placements[kind] else { continue }
            if placement.onGround {
                let height = settled.groundHeight(atGlobalX: placement.base.x) ?? 0
                // Stand in the drift, not on its crust.
                placement.base.y = groundBaseline(atX: placement.base.x) + height * (kind == .campfire ? 0.35 : 0.7)
            }
            output.append(ToyDrawable(kind: kind, base: placement.base, size: placement.size, alpha: alpha,
                                      velocity: placement.velocity, timestamp: snapshot.timestamp))
        }
        drawables = output
    }

    // MARK: Layout

    private func layout() {
        var placements: [ToyKind: Placement] = [:]
        let windows = snapshot.windows

        if showTree || showGift {
            let neededHeight = showTree ? ToySystem.treeHeightOnWindow : ToySystem.giftHeightOnWindow
            let host = chooseHost(in: windows, neededHeight: neededHeight)
            hostWindow = host?.window.id
            if let host {
                let frame = host.window.frame
                let velocity = SIMD2(Float(host.window.velocity.dx), Float(host.window.velocity.dy))
                let occluders = windows[..<host.index].map(\.frame)
                let baseY = Double(frame.maxY) - 1
                let treeSize = SIMD2(ToySystem.treeHeightOnWindow * ToySystem.treeAspect, ToySystem.treeHeightOnWindow)
                let giftSize = SIMD2(ToySystem.giftHeightOnWindow * ToySystem.giftAspect, ToySystem.giftHeightOnWindow)
                let treeX = Double(frame.minX) + max(treeSize.x * 0.6 + 20, Double(frame.width) * 0.16)
                if showTree {
                    let base = SIMD2(treeX, baseY)
                    placements[.tree] = Placement(base: base, size: treeSize,
                                                  visible: !isCovered(base: base, size: treeSize, by: occluders),
                                                  velocity: velocity, onGround: false)
                }
                if showGift {
                    let giftX = showTree ? treeX + treeSize.x * 0.42 + giftSize.x * 0.35 : treeX
                    let base = SIMD2(giftX, baseY)
                    placements[.gift] = Placement(base: base, size: giftSize,
                                                  visible: !isCovered(base: base, size: giftSize, by: occluders),
                                                  velocity: velocity, onGround: false)
                }
            } else if let screen = screens.first {
                let treeSize = SIMD2(ToySystem.treeHeightOnGround * ToySystem.treeAspect, ToySystem.treeHeightOnGround)
                let giftSize = SIMD2(ToySystem.giftHeightOnGround * ToySystem.giftAspect, ToySystem.giftHeightOnGround)
                let treeX = Double(screen.minX) + max(treeSize.x * 0.6 + 24, Double(screen.width) * 0.1)
                if showTree {
                    placements[.tree] = Placement(base: SIMD2(treeX, Double(screen.minY)), size: treeSize,
                                                  visible: true, velocity: .zero, onGround: true)
                }
                if showGift {
                    let giftX = showTree ? treeX + treeSize.x * 0.42 + giftSize.x * 0.35 : treeX
                    placements[.gift] = Placement(base: SIMD2(giftX, Double(screen.minY)), size: giftSize,
                                                  visible: true, velocity: .zero, onGround: true)
                }
            }
        } else {
            hostWindow = nil
        }

        if showCampfire, let screen = screens.first {
            let size = SIMD2(ToySystem.campfireWidth, ToySystem.campfireWidth / ToySystem.campfireAspect)
            let x = Double(screen.minX) + Double(screen.width) * 0.8
            placements[.campfire] = Placement(base: SIMD2(x, Double(screen.minY)), size: size,
                                              visible: true, velocity: .zero, onGround: true)
        }
        self.placements = placements
        layoutLights(windows: windows)
    }

    private func layoutLights(windows: [TrackedWindow]) {
        guard showLights && !behindWindows else {
            lights = []
            lightCache.removeAll()
            return
        }
        var output: [LightsDrawable] = []
        var cache: [CGWindowID: (width: CGFloat, lights: LightString)] = [:]
        for (index, window) in windows.enumerated() where window.layer == 0 {
            guard output.count < ToySystem.maxLitWindows else { break }
            let frame = window.frame
            guard frame.width >= 200, frame.height >= 80,
                  let screen = screens.first(where: { $0.minX <= frame.midX && frame.midX < $0.maxX }),
                  frame.maxY < screen.maxY - 2, frame.maxY > screen.minY + 40 else { continue }
            let string: LightString
            if let cached = lightCache[window.id], cached.width == frame.width {
                string = cached.lights
            } else {
                string = LightString.make(width: Float(frame.width), seed: UInt64(window.id) &* 0x51_7CC1)
            }
            cache[window.id] = (frame.width, string)
            let origin = SIMD2(Double(frame.minX), Double(frame.maxY))
            let front = windows[..<index].map(\.frame)
            func visible(_ p: SIMD2<Float>) -> Bool {
                let point = CGPoint(x: origin.x + Double(p.x), y: origin.y + Double(p.y))
                return !front.contains { $0.contains(point) }
            }
            let bulbVisible = string.bulbs.map { visible($0.position) }
            let segmentVisible = string.wire.indices.dropFirst().map { visible((string.wire[$0 - 1] + string.wire[$0]) / 2) }
            output.append(LightsDrawable(origin: origin,
                                         velocity: SIMD2(Float(window.velocity.dx), Float(window.velocity.dy)),
                                         timestamp: snapshot.timestamp, lights: string,
                                         bulbVisible: bulbVisible, segmentVisible: segmentVisible))
        }
        lightCache = cache
        lights = output
    }

    /// The window the tree and gift stand on: the one they are on already if it is still usable,
    /// otherwise the frontmost window with room above it.
    private func chooseHost(in windows: [TrackedWindow], neededHeight: Double) -> (window: TrackedWindow, index: Int)? {
        func usable(_ window: TrackedWindow) -> Bool {
            guard window.layer == 0, window.frame.width >= 360, window.frame.height >= 160 else { return false }
            guard let screen = screens.first(where: { $0.minX <= window.frame.midX && window.frame.midX < $0.maxX }) else { return false }
            return Double(window.frame.maxY) + neededHeight + ToySystem.menuBarAllowance <= Double(screen.maxY)
                && window.frame.maxY > screen.minY + 60
        }
        if let id = hostWindow, let index = windows.firstIndex(where: { $0.id == id }), usable(windows[index]) {
            return (windows[index], index)
        }
        guard let index = windows.firstIndex(where: usable) else { return nil }
        return (windows[index], index)
    }

    /// True if a window in front hides most of the toy (it would otherwise float over that window).
    private func isCovered(base: SIMD2<Double>, size: SIMD2<Double>, by occluders: [CGRect]) -> Bool {
        let rect = CGRect(x: base.x - size.x / 2, y: base.y, width: size.x, height: size.y).insetBy(dx: size.x * 0.2, dy: size.y * 0.15)
        return occluders.contains { $0.intersects(rect) }
    }

    private func groundBaseline(atX x: Double) -> Double {
        let screen = screens.first { Double($0.minX) <= x && x < Double($0.maxX) } ?? screens.first ?? .zero
        return Double(screen.minY)
    }

    private static func loadBulbs() -> [Bulb] {
        guard let url = TextureLibrary.resourceURL("tree_bulbs", ext: "json"),
              let data = try? Data(contentsOf: url),
              let entries = try? JSONSerialization.jsonObject(with: data) as? [[String: Double]] else { return [] }
        var rng = SplitMix64(seed: 0xB01B)
        return entries.compactMap { entry in
            guard let x = entry["x"], let y = entry["y"] else { return nil }
            return Bulb(position: SIMD2(Float(x), Float(y)), seed: Float.random(in: 0..<1, using: &rng))
        }
    }
}

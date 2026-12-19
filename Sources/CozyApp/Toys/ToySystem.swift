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
    /// How far the tree leans (radians, positive to the right): rocked by its window, or knocked over.
    var tilt: Double = 0
    /// Felled by the yeti: the way it fell (1 to the right, -1 to the left), or 0 while it stands.
    var felled: Double = 0
    /// Being carried off by the raccoon (no shadow under it).
    var carried = false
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
    static let treeAspect = 498.0 / 720.0
    static let giftAspect = 264.0 / 256.0
    static let campfireAspect = 640.0 / 426.0
    static let flameAspect = 360.0 / 498.0

    private static let treeHeightOnWindow = 170.0
    private static let treeHeightOnGround = 230.0
    private static let giftHeightOnWindow = 50.0
    private static let giftHeightOnGround = 66.0
    private static let campfireWidth = 190.0
    private static let campfireWidthOnDock = 120.0
    /// Points per second melted at the middle of the fire.
    private static let meltRate: Float = 6
    /// How fast a snowball by the fire shrinks (points of radius a second, right beside it), and how
    /// far from the fire's edge the warmth reaches. A big snowman takes a couple of minutes.
    static let ballMeltRate = 0.35
    static let ballMeltReach = 150.0
    private static let fadeDuration = 0.25
    /// Room the menu bar takes at the top of a screen.
    private static let menuBarAllowance = 28.0

    var showTree = false { didSet { if showTree != oldValue { layout() } } }
    /// The tree's size against the usual (the toolbar's slider).
    var treeScale = 1.0 { didSet { if treeScale != oldValue { layout() } } }
    var showGift = false { didSet { if showGift != oldValue { layout() } } }
    /// The campfire sits at the right end of the Dock when the Dock is at the bottom (2.9).
    var campfireOnDock = true { didSet { if campfireOnDock != oldValue { layout() } } }
    var showCampfire = false {
        didSet {
            guard showCampfire != oldValue else { return }
            if !showCampfire { flame?.pause() }
            layout()
        }
    }

    var showLights = false { didSet { if showLights != oldValue { layout() } } }
    /// The lights run their show (chases and pulses on a beat) instead of twinkling.
    var lightShow = false
    /// Lights hang in front of windows, so they are skipped while snow is drawn behind windows.
    var behindWindows = false { didSet { if behindWindows != oldValue { layout() } } }

    /// Santa flies across now and then and drops a present.
    var showSanta = false {
        didSet {
            guard showSanta != oldValue else { return }
            // The first flight comes soon after switching it on, so it is clear what it does.
            nextSleigh = showSanta ? CACurrentMediaTime() + 4 : .infinity
        }
    }

    /// Christmas Day: Santa comes round every minute or two instead of every few minutes.
    var frequentSanta = false

    /// Sends Santa across in a few seconds (Settings > Holidays preview).
    func sendSantaSoon() {
        if sleigh == nil { nextSleigh = CACurrentMediaTime() + 2 }
    }

    /// Where the campfire stands (global: its middle, on the edge under it), for the fox to nap by.
    var campfireSpot: SIMD2<Double>? {
        guard showCampfire, let fire = placements[.campfire], fire.visible else { return nil }
        if !fire.onGround, let dock = settled.dockTop { return SIMD2(fire.base.x, Double(dock.y)) }
        guard let screen = screens.first(where: { Double($0.minX) <= fire.base.x && fire.base.x < Double($0.maxX) }) else { return nil }
        return SIMD2(fire.base.x, Double(screen.minY))
    }

    var isActive: Bool {
        showTree || showGift || showCampfire || showLights || showSanta || !snowballs.isEmpty || plough != nil
            || heldWear != nil
            || sleigh != nil || !presents.isEmpty || !ornaments.isEmpty
    }

    /// Santa's sleigh crossing the top of the main screen, left to right.
    struct SleighRun {
        var x: Double // centre, global
        var y: Double
        var dropX: Double
        var dropped = false
        var screenMaxX: Double
    }
    /// A present dropped by Santa: falls, lands on a window top or the drift, stays a while.
    struct Present {
        var position: SIMD2<Double> // bottom centre, global
        var fallSpeed: Double = 0
        var host: CGWindowID?
        var offsetX: Double = 0
        var landedAt: CFTimeInterval?
        var velocity: SIMD2<Float> = .zero
        var tilt: Float
    }
    static let sleighSize = SIMD2<Double>(300, 300 * 403.0 / 960.0)
    static let sleighSpeed: Double = 240
    static let presentHeight: Double = 30
    static let presentLife: Double = 150
    private(set) var sleigh: SleighRun?
    private(set) var presents: [Present] = []
    private var nextSleigh: CFTimeInterval = .infinity
    private var lastOptionBall: CFTimeInterval = 0

    private(set) var snowballs = SnowballSystem()
    /// The ball a click would pick up now (the pointer is over it), and the one a carried ball
    /// would be put down on if let go now.
    private(set) var hoveredBall: Int?
    private(set) var dropTarget: Int?
    /// The overlays should catch clicks: the pointer is over a snowball, or carrying one.
    private(set) var catchesPointer = false
    var onCatchPointer: ((Bool) -> Void)?
    /// A snowman has just been finished: its head's centre and radius.
    var onSnowmanBuilt: ((SIMD2<Double>, Double) -> Void)?
    /// When each standing snowman (bottom, middle and head ids) was finished, for its pop-in.
    private var snowmenFinished: [[Int]: CFTimeInterval] = [:]

    /// The plough driving along the bottom of the main screen, clearing the drift.
    struct PloughRun {
        var x: Double // centre, global
        var baseY: Double
        var direction: Double // 1 = to the right
        var mound: Double = 0 // area of snow pushed, square points
        var bladeX: Double
        /// The bottom of the screen; `baseY` rises from it to the Dock's top while it drives along the Dock.
        var groundY: Double = 0
        var screenMaxX: Double
        var screenMinX: Double
        /// Autumn: a gardener with a leaf blower walks along instead, blowing the fallen leaves away.
        var leafBlower = false
    }
    static let ploughSize = SIMD2<Double>(170, 170 * 259.0 / 480.0)
    static let ploughSpeed: Double = 170
    /// The leaf blower picture (184 x 300) and where its nozzle is, as a fraction of the picture.
    static let leafBlowerSize = SIMD2<Double>(118 * 184.0 / 300.0, 118)
    static let leafBlowerNozzle = SIMD2<Double>(0.99, 0.325)
    static let leafBlowerSpeed: Double = 95
    private(set) var plough: PloughRun?
    /// Set from the season: in autumn, "Plough" sends the leaf blower.
    var autumn = false
    /// The leaf blower's nozzle each frame (global point, direction): ExtrasSystem blows the leaves there.
    var onBlowLeaves: ((SIMD2<Double>, Double) -> Void)?
    /// Called when a plough run has left the screen.
    var onPloughFinished: (() -> Void)?
    private var lastPointer: SIMD2<Double>?
    private var pointerVelocity = SIMD2<Double>.zero
    private var rng = SplitMix64(seed: UInt64.random(in: 0...UInt64.max))

    private(set) var lights: [LightsDrawable] = []
    private var lightCache: [CGWindowID: (width: CGFloat, lights: LightString)] = [:]
    private static let maxLitWindows = 8

    private(set) var drawables: [ToyDrawable] = []
    let bulbs: [Bulb]

    private let settled: SettledSnow
    private let device: MTLDevice
    private var snapshot = WindowSnapshot.empty
    /// When the latest window positions were read (for dead reckoning of things riding on windows).
    var snapshotTime: CFTimeInterval { snapshot.timestamp }
    private var screens: [CGRect] = []
    private var hostWindow: CGWindowID?
    private var placements: [ToyKind: Placement] = [:]
    private var alphas: [ToyKind: Double] = [:]
    private var lastStep: CFTimeInterval = 0
    /// The tree on its window: rocked when the window moves, knocked over when it is shaken.
    private var treeWobble = TreeWobble(height: ToySystem.treeHeightOnWindow)
    private var treeShake = ShakeDetector()
    /// The host window's velocity at the last snapshot, and the change since the tree last stepped.
    private var treeHostVelocity: SIMD2<Double>?
    private var treeImpulse = SIMD2<Double>.zero
    /// Where the user put the tree, or where it came down after a fall; nil while it goes on the front
    /// window by itself. The Dock and the ground are kept between launches; a window only for now.
    enum TreePin: Equatable {
        case window(CGWindowID, offsetX: Double)
        case dock(x: Double)
        case ground(x: Double)
    }
    private var treePin: TreePin? = ToySystem.loadTreePin()
    private static let treePinKey = "tree.place.v1"
    /// The window a thrown tree left (it falls past that window's face, not back onto it).
    private var treeFlightExcludes: CGWindowID?
    /// The user is holding the tree, by this point of its picture (0...1 across, y up).
    private(set) var heldTree = false
    private var treeGrip = SIMD2<Double>(0.5, 0.5)
    /// The pointer is over the tree (and nothing in front of it), so a press picks it up.
    private(set) var hoveringTree = false
    /// Windows in front of the tree's window: a press there is theirs.
    private var treeOccluders: [CGRect] = []
    /// The tree's height as drawn, easing to its place's height (it is taller on the ground).
    private var treeShownHeight: Double?

    /// What a visitor is doing to the tree: the raccoon carrying it off, or the yeti having felled it.
    enum TreeVisit {
        case carried(base: SIMD2<Double>, tilt: Double)
        case felled(direction: Double, since: CFTimeInterval)
    }
    private(set) var treeVisit: TreeVisit?
    /// Fading out after a visit, to come back standing in its place.
    private var treeRestoring = false
    private static let felledSeconds = 8.0

    /// The ornaments put out from the box, on the tree or anywhere; saved between launches.
    private(set) var ornaments: OrnamentBox = {
        if let data = UserDefaults.standard.data(forKey: ToySystem.ornamentsKey), let box = OrnamentBox(encoded: data) {
            return box
        }
        return OrnamentBox()
    }()
    private static let ornamentsKey = "ornaments.v1"
    /// The ornament under the pointer, the one being carried, and where the pointer took hold of it.
    private(set) var hoveredOrnament: Int?
    private(set) var heldOrnament: Int?
    /// The decorations toolbar's frame: an ornament dropped on it is put away.
    var putAwayRect: CGRect?
    /// What the snowmen wear: Settings' choice for all, or what the user put on each from the toolbar.
    private(set) var wardrobe = SnowmanWardrobe()
    /// What Settings > Toys gives every snowman.
    var snowmanDefaults: SnowmanWardrobe.Outfit {
        get { wardrobe.defaults }
        set { wardrobe.defaults = newValue }
    }
    /// Snowmen whose scarf the fox has run off with: not drawn, not taken.
    var scarflessSnowmen: Set<Int> = []
    /// The piece the user is carrying (from the toolbar, or taken off a snowman), held this far from
    /// its middle; and the one under the pointer.
    private(set) var heldWear: Wear?
    private var wearGrip = SIMD2<Double>.zero
    private(set) var hoveringWear = false
    private var wearAspects: [Wear: Double] = [:]

    /// The yeti took the gift: it is gone until the tree is set up again.
    private var giftStolen = false
    private var ornamentGrip = SIMD2<Double>.zero
    private var lastTreeSpin = 0.0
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
        watchTreeHost()
    }

    /// Reads the tree's window as of the new snapshot: its change of speed rocks the tree, a shake
    /// throws it off.
    private func watchTreeHost() {
        guard showTree, let tree = placements[.tree], !tree.onGround,
              let id = hostWindow, let window = snapshot.windows.first(where: { $0.id == id }) else {
            treeHostVelocity = nil
            treeImpulse = .zero
            treeShake = ShakeDetector()
            return
        }
        let velocity = SIMD2(Double(window.velocity.dx), Double(window.velocity.dy))
        if let last = treeHostVelocity { treeImpulse += velocity - last }
        treeHostVelocity = velocity
        let dragging = NSEvent.pressedMouseButtons & 1 != 0
        if treeShake.observe(velocity: velocity, dragging: dragging, now: snapshot.timestamp), treeVisit == nil,
           treeWobble.canPickUp {
            treeWobble.shaken(velocity: velocity, base: tree.base, now: CACurrentMediaTime())
            // It falls past the front of its window to whatever is below.
            treeFlightExcludes = id
        }
    }

    /// Rocks the tree, carries it in the user's hand, drops it onto whatever is below, and stands it
    /// where it came down.
    private func stepTree(dt: Double, now: CFTimeInterval) {
        guard showTree, let tree = placements[.tree] else {
            treeVisit = nil
            treeRestoring = false
            giftStolen = false
            heldTree = false
            hoveringTree = false
            if !treeWobble.isStanding { treeWobble.reset() }
            return
        }
        if let visit = treeVisit {
            treeImpulse = .zero
            hoveringTree = false
            if case .felled(_, let since) = visit, now - since > ToySystem.felledSeconds { treeRestoring = true }
            if treeRestoring, (alphas[.tree] ?? 0) <= 0 {
                treeVisit = nil
                treeRestoring = false
                treeWobble.reset()
                // A new present turns up with the tree.
                giftStolen = false
            }
            return
        }
        let mouse = NSEvent.mouseLocation
        let pointer = SIMD2(Double(mouse.x), Double(mouse.y))
        if heldTree {
            if NSEvent.pressedMouseButtons & 1 == 0 {
                releaseTree()
            } else {
                treeWobble.carry(to: heldTreeBase(pointer: pointer, size: treePose?.size ?? tree.size),
                                 velocity: pointerVelocity, dt: dt)
            }
        }
        let acceleration: SIMD2<Double> = tree.onGround || hostWindow == nil ? .zero : treeImpulse / dt
        treeImpulse = .zero
        var floorY = 0.0
        var landing: TreePin?
        if case .flying(let position, _, _) = treeWobble.state {
            let found = treeLanding(x: position.x, from: position.y, excluding: treeFlightExcludes)
            floorY = found.y
            landing = found.pin
        }
        if case .landed? = treeWobble.step(dt: dt, acceleration: acceleration, floorY: floorY, bounds: treeBounds, now: now),
           let landing {
            pinTree(landing)
        }
        hoveringTree = !heldTree && NSEvent.pressedMouseButtons == 0 && hoveredBall == nil && hoveredOrnament == nil
            && snowballs.heldID == nil && heldOrnament == nil && treeContains(pointer)
        setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
    }

    /// The span of the screens, kept in by a tree in the air.
    private var treeBounds: ClosedRange<Double> {
        guard let low = screens.map({ Double($0.minX) }).min(), let high = screens.map({ Double($0.maxX) }).max(),
              high - low > 120 else { return -.infinity...(.infinity) }
        return (low + 40)...(high - 40)
    }

    /// Stands the tree where it came down, from now on.
    private func pinTree(_ pin: TreePin) {
        let before = placements[.tree]?.base
        treePin = pin
        treeFlightExcludes = nil
        saveTreePin()
        layout()
        // The gift turns up beside it in its new place.
        if let before, let after = placements[.tree]?.base, abs(before.x - after.x) + abs(before.y - after.y) > 30 {
            alphas[.gift] = 0
        }
    }

    private static func loadTreePin() -> TreePin? {
        guard let saved = UserDefaults.standard.dictionary(forKey: treePinKey), let x = saved["x"] as? Double else { return nil }
        switch saved["on"] as? String {
        case "dock": return .dock(x: x)
        case "ground": return .ground(x: x)
        default: return nil
        }
    }

    private func saveTreePin() {
        switch treePin {
        case .dock(let x)?: UserDefaults.standard.set(["on": "dock", "x": x], forKey: ToySystem.treePinKey)
        case .ground(let x)?: UserDefaults.standard.set(["on": "ground", "x": x], forKey: ToySystem.treePinKey)
        default: UserDefaults.standard.removeObject(forKey: ToySystem.treePinKey)
        }
    }

    /// Where the base goes so that the point the user took hold of stays under the pointer.
    private func heldTreeBase(pointer: SIMD2<Double>, size: SIMD2<Double>) -> SIMD2<Double> {
        let p = ToySprites.treePoint(SIMD2(Float(treeGrip.x), Float(treeGrip.y)),
                                     base: SIMD2(Float(pointer.x), Float(pointer.y)),
                                     size: SIMD2(Float(size.x), Float(size.y)), tilt: Float(treeWobble.angle))
        return pointer + (pointer - SIMD2(Double(p.x), Double(p.y)))
    }

    /// True if `point` is on the tree as drawn (its branches or trunk) and no window in front has it.
    private func treeContains(_ point: SIMD2<Double>) -> Bool {
        guard treeVisit == nil, treeWobble.canPickUp, (alphas[.tree] ?? 0) > 0.9, let pose = treePose else { return false }
        if treeOccluders.contains(where: { $0.contains(CGPoint(x: point.x, y: point.y)) }) { return false }
        let f = treePictureFraction(of: point, pose: pose)
        guard f.y > 0.01, f.y < 0.96 else { return false }
        // Broad at the bottom, narrowing to the star.
        return abs(f.x - 0.5) < 0.07 + 0.4 * (1 - f.y)
    }

    /// Picks the tree up if `point` is on it.
    private func grabTree(at point: SIMD2<Double>) -> Bool {
        guard showTree, !heldTree, treeContains(point), let pose = treePose,
              treeWobble.pickUp(base: pose.base) else { return false }
        treeGrip = treePictureFraction(of: point, pose: pose)
        heldTree = true
        hoveringTree = false
        treeFlightExcludes = nil
        setCatchesPointer(true)
        return true
    }

    /// Let go: it drops onto whatever is under it (or flies, if it was flung).
    private func releaseTree() {
        guard heldTree else { return }
        heldTree = false
        treeWobble.letGo(velocity: pointerVelocity)
        setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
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
        if snowballs.isEmpty { setCatchesPointer(false) }
        guard isActive || !drawables.isEmpty else { return }

        if showCampfire, let fire = placements[.campfire], fire.onGround, now - lastMelt > 0.2 {
            let meltDt = min(now - lastMelt, 0.5)
            lastMelt = now
            settled.meltGround(atGlobalX: fire.base.x, halfWidth: fire.size.x * 0.75,
                               amount: ToySystem.meltRate * Float(meltDt))
        }

        // A snowman (or any snowball) near the fire slowly melts away, head first.
        if showCampfire, let fire = placements[.campfire], fire.visible, !snowballs.isEmpty {
            let middle = fire.base + SIMD2(0, fire.size.y * 0.35)
            snowballs.melt(near: middle, halfWidth: fire.size.x * 0.3, reach: ToySystem.ballMeltReach,
                           rate: ToySystem.ballMeltRate, dt: min(dt, 0.1))
        }
        stepSnowballs(dt: dt)
        stepPlough(dt: min(dt, 0.1))
        stepSleigh(dt: min(dt, 0.1), now: now)
        stepPresents(dt: min(dt, 1.0 / 30), now: now)
        stepTree(dt: min(dt, 0.1), now: now)
        stepWear(now: now)
        stepOrnaments(dt: min(dt, 0.1))

        var output: [ToyDrawable] = []
        for kind in ToyKind.allCases {
            var target: Double = (placements[kind]?.visible ?? false) ? 1 : 0
            // In the air or in the user's hand, the tree is not hidden by the windows in front of its window.
            if kind == .tree {
                if treeWobble.isLoose { target = 1 }
                if treeRestoring { target = 0 }
                if case .carried? = treeVisit { target = treeRestoring ? 0 : 1 }
            }
            if kind == .gift, giftStolen { target = 0 }
            var alpha = alphas[kind] ?? 0
            let step = min(dt, 0.1) / ToySystem.fadeDuration
            alpha = target > alpha ? min(target, alpha + step) : max(target, alpha - step)
            alphas[kind] = alpha
            guard alpha > 0, var placement = placements[kind] else {
                if kind == .tree { treeShownHeight = nil }
                continue
            }
            if placement.onGround {
                let height = settled.groundHeight(atGlobalX: placement.base.x) ?? 0
                // Stand in the drift, not on its crust.
                placement.base.y = groundBaseline(atX: placement.base.x) + height * (kind == .campfire ? 0.35 : 0.7)
            }
            var tilt = 0.0, felled = 0.0, carried = false
            if kind == .tree {
                tilt = treeWobble.angle
                // It grows or shrinks to the height of where it now stands.
                var height = treeShownHeight ?? placement.size.y
                height += (placement.size.y - height) * min(1, min(dt, 0.1) * 5)
                treeShownHeight = height
                placement.size = SIMD2(height * ToySystem.treeAspect, height)
                if let position = treeWobble.loosePosition {
                    placement.base = position
                    placement.velocity = .zero
                    carried = true
                }
                switch treeVisit {
                case .carried(let base, let lean)?:
                    placement.base = base
                    placement.velocity = .zero
                    tilt = lean
                    carried = true
                case .felled(let direction, _)?:
                    felled = direction
                    tilt = 0
                case nil:
                    break
                }
            }
            output.append(ToyDrawable(kind: kind, base: placement.base, size: placement.size, alpha: alpha,
                                      velocity: placement.velocity, timestamp: snapshot.timestamp, tilt: tilt,
                                      felled: felled, carried: carried))
        }
        drawables = output
    }

    // MARK: Snowballs

    /// Drops a small snowball onto the front window (or the ground) for the pointer to roll.
    func addSnowball() {
        let x: Double, y: Double
        if let host = chooseHost(in: snapshot.windows, neededHeight: 40) {
            let frame = host.window.frame
            x = Double(frame.minX) + Double(frame.width) * Double.random(in: 0.25...0.45, using: &rng)
            y = Double(frame.maxY) + 50
        } else if let screen = screens.first {
            x = Double(screen.minX) + Double(screen.width) * Double.random(in: 0.3...0.5, using: &rng)
            y = Double(screen.minY) + 140
        } else { return }
        snowballs.add(at: SIMD2(x, y), radius: 9, seed: Float.random(in: 0..<1, using: &rng))
    }

    /// Three balls dropped in a stack on the ground: a snowman, `fraction` of the way across the main screen.
    /// With no fraction it goes where there is most room, away from the snowmen and balls already there.
    func buildSnowman(atFraction fraction: Double? = nil) {
        guard let screen = screens.first else { return }
        let width = Double(screen.width), minX = Double(screen.minX)
        let taken = snowballs.balls.compactMap { ball -> Double? in
            let f = (ball.position.x - minX) / width
            return (0...1).contains(f) && ball.support != .held ? f : nil
        }
        let x = minX + width * (fraction ?? SnowmanSpot.fraction(avoiding: taken, using: &rng))
        let ground = Double(screen.minY) + (settled.groundHeight(atGlobalX: x) ?? 0)
        for (radius, lift) in [(34.0, 60.0), (25.0, 170.0), (17.0, 270.0)] {
            snowballs.add(at: SIMD2(x + Double.random(in: -2...2, using: &rng), ground + lift), radius: radius,
                          seed: Float.random(in: 0..<1, using: &rng))
        }
    }

    // MARK: The fox's snowballs

    /// The balls the fox can play with: lying about or in the air, not carried and not part of a snowman.
    var looseSnowballs: [Companion.Ball] {
        snowballs.balls.compactMap { ball in
            guard snowballs.isLoose(ball.id) else { return nil }
            var surface: Int?
            if case .surface(let id)? = ball.support { surface = id }
            return Companion.Ball(id: ball.id, position: ball.position, radius: ball.radius, velocity: ball.velocity,
                                  surface: surface)
        }
    }

    /// A ball the fox has started with his nose (or one thrown to him from the Fox page).
    @discardableResult
    func addSnowball(at position: SIMD2<Double>, radius: Double) -> Int {
        snowballs.add(at: position, radius: radius, seed: Float.random(in: 0..<1, using: &rng))
    }

    /// His paw hits a ball.
    func batSnowball(_ id: Int, velocity: SIMD2<Double>) {
        snowballs.bat(id: id, velocity: velocity)
    }

    /// On his back he holds a ball in his paws.
    func cradleSnowball(_ id: Int, at point: SIMD2<Double>) {
        snowballs.cradle(id: id, at: point)
    }

    /// His nose pushes a ball along an edge.
    func shoveSnowball(_ id: Int, toX x: Double, speed: Double) {
        snowballs.shove(id: id, toX: x, speed: speed)
    }

    func clearSnowballs() {
        snowballs.removeAll()
        snowmenFinished.removeAll()
        hoveredBall = nil
        dropTarget = nil
        setCatchesPointer(false)
    }

    // MARK: Picking up snowballs

    /// A press on a snowball (the overlay only takes presses while the pointer is over one).
    /// Returns true if it picked one up.
    func grabSnowball(at point: SIMD2<Double>) -> Bool {
        if let id = ornament(at: point), let hook = ornamentHook(id) {
            heldOrnament = id
            hoveredOrnament = nil
            ornamentGrip = hook - point
            setCatchesPointer(true)
            return true
        }
        if let piece = wornPiece(at: point) {
            wardrobe.take(piece.frame.wear.slot, from: piece.snowman)
            heldWear = piece.frame.wear
            wearGrip = piece.frame.centre - point
            hoveringWear = false
            setCatchesPointer(true)
            return true
        }
        if snowballs.grab(at: point) {
            hoveredBall = nil
            setCatchesPointer(true)
            return true
        }
        return grabTree(at: point)
    }

    /// The button came up: put the ball down, on the one under it if there is one, or throw it.
    func releaseSnowball() {
        if heldWear != nil {
            releaseWear()
            return
        }
        if heldTree {
            releaseTree()
            return
        }
        if let id = heldOrnament {
            heldOrnament = nil
            let mouse = NSEvent.mouseLocation
            if let rect = putAwayRect, rect.contains(mouse) {
                ornaments.remove(id)
                saveOrnaments()
            } else if let hook = ornaments.ornament(id)?.hook {
                ornaments.drop(id, global: hook, treePoint: treeFraction(of: hook))
                saveOrnaments()
            }
            setCatchesPointer(false)
            return
        }
        guard snowballs.heldID != nil else { return }
        snowballs.release()
        dropTarget = nil
    }

    /// How far a snowman's face, arms and clothes have popped in (0 to a little over 1, then 1).
    func snowmanAppear(_ ids: [Int], now: CFTimeInterval) -> Float {
        guard let finished = snowmenFinished[ids] else { return 1 }
        return SnowmanAppear.scale(age: now - finished)
    }

    private func setCatchesPointer(_ catches: Bool) {
        let catches = catches || hoveredOrnament != nil || heldOrnament != nil || hoveringTree || heldTree
            || hoveringWear || heldWear != nil
        guard catches != catchesPointer else { return }
        catchesPointer = catches
        onCatchPointer?(catches)
    }

    private func stepSnowballs(dt: Double) {
        let mouse = NSEvent.mouseLocation
        let pointer = SIMD2(Double(mouse.x), Double(mouse.y))
        if let last = lastPointer, dt > 0 {
            let instant = (pointer - last) / min(dt, 0.1)
            pointerVelocity = pointerVelocity * 0.4 + instant * 0.6
        }
        lastPointer = pointer
        // Let go if the button came up where the overlay did not see it.
        if snowballs.heldID != nil, NSEvent.pressedMouseButtons & 1 == 0 { releaseSnowball() }
        rollWithOption(pointer: pointer)
        guard !snowballs.isEmpty else {
            hoveredBall = nil
            dropTarget = nil
            setCatchesPointer(false)
            return
        }
        let floorY = (screens.map { Double($0.minY) }.min() ?? 0) - 40
        let settled = self.settled
        for shake in settled.takeShakes() {
            snowballs.knockOff(surface: shake.surface, windowVelocity: shake.velocity)
        }
        snowballs.step(dt: min(dt, 1.0 / 30), surfaces: settled.landingSurfaces,
                       surfaceTop: { settled.snowHeight(surface: $0, cell: $1) },
                       pointer: pointer, pointerVelocity: pointerVelocity, floorY: floorY,
                       collect: { settled.collectSnow(surface: $0, from: $1, to: $2) })
        // A ball that came off a window breaks where it lands, its snow settling there.
        for ball in snowballs.takeBroken() {
            settled.shatter(centre: ball.position, radius: ball.radius, push: SIMD2(ball.velocity.x * 0.3, 20),
                            snow: .pi * ball.radius * ball.radius * 0.6)
        }
        settled.flushToyChanges()

        if let held = snowballs.heldID {
            hoveredBall = nil
            dropTarget = snowballs.dropTarget(for: held)
        } else {
            // With a button already down (dragging a window, selecting), the press began elsewhere.
            hoveredBall = NSEvent.pressedMouseButtons == 0 ? snowballs.ball(at: pointer) : nil
            dropTarget = nil
        }
        setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
        noteSnowmen()
    }

    /// Notices snowmen that have just been finished (by hand or by the Snowman button).
    private func noteSnowmen() {
        let now = CACurrentMediaTime()
        let standing = snowballs.snowmen
        var finished: [[Int]: CFTimeInterval] = [:]
        for ids in standing {
            if let when = snowmenFinished[ids] {
                finished[ids] = when
                continue
            }
            finished[ids] = now
            if let head = snowballs.balls.first(where: { $0.id == ids[2] }) {
                onSnowmanBuilt?(head.position, head.radius)
            }
        }
        snowmenFinished = finished
    }

    // MARK: Plough

    /// Sends the plough along the bottom of the main screen from left to right.
    func startPlough() {
        guard plough == nil, let screen = screens.first else { return }
        let half = (autumn ? ToySystem.leafBlowerSize.x : ToySystem.ploughSize.x) / 2
        let x = Double(screen.minX) - half - 20
        plough = PloughRun(x: x, baseY: Double(screen.minY), direction: 1, bladeX: x + half, groundY: Double(screen.minY),
                           screenMaxX: Double(screen.maxX), screenMinX: Double(screen.minX), leafBlower: autumn)
    }

    /// Along the Dock the plough (or the gardener) goes up on top of it, rather than through the icons
    /// at the bottom of the screen (owner's recording, 19 Dec 2026). True while on the Dock.
    private func followFloor(_ run: inout PloughRun, half: Double, dt: Double) -> Bool {
        let dock = settled.landingSurfaces.first { $0.id == SettledSnow.dockSurfaceID }
        let onDock = dock.map { d in
            run.x >= d.minX - half * 0.4 && run.x <= d.minX + Double(d.cellCount) * d.cellWidth + half * 0.4
        } ?? false
        let floor = onDock ? dock!.y : run.groundY
        let climb = 520 * dt
        run.baseY = run.baseY < floor ? min(floor, run.baseY + climb) : max(floor, run.baseY - climb)
        return onDock
    }

    private func stepPlough(dt: Double) {
        guard var run = plough else { return }
        if run.leafBlower {
            let size = ToySystem.leafBlowerSize
            _ = followFloor(&run, half: size.x / 2, dt: dt)
            run.x += ToySystem.leafBlowerSpeed * run.direction * dt
            let nozzle = SIMD2(run.x + (ToySystem.leafBlowerNozzle.x - 0.5) * size.x * run.direction,
                               run.baseY + ToySystem.leafBlowerNozzle.y * size.y)
            onBlowLeaves?(nozzle, run.direction)
            if run.x - size.x / 2 > run.screenMaxX + 40 {
                plough = nil
                onPloughFinished?()
                return
            }
            plough = run
            return
        }
        let half = ToySystem.ploughSize.x / 2
        run.x += ToySystem.ploughSpeed * run.direction * dt
        let blade = run.x + half * run.direction
        // The mound sits ahead of the blade and clears the snow it is pushed over.
        let reach = blade + moundWidth(run.mound) * 0.6 * run.direction
        if followFloor(&run, half: half, dt: dt) {
            run.mound += Double(settled.clearSurface(id: SettledSnow.dockSurfaceID, fromGlobalX: run.bladeX, toGlobalX: reach))
        }
        run.mound += Double(settled.clearGround(fromGlobalX: run.bladeX, toGlobalX: reach))
        run.mound += ploughToys(fromX: run.bladeX, toX: reach, direction: run.direction)
        run.bladeX = reach
        if run.x - half > run.screenMaxX + moundWidth(run.mound) + 40 {
            plough = nil
            onPloughFinished?()
            return
        }
        plough = run
    }

    /// Knocks a snowman down (hit three times in a snowball fight): its balls burst into snow, which
    /// settles on whatever it stood on.
    func breakSnowman(_ bottomID: Int) {
        for ball in snowballs.breakStack(from: bottomID) {
            settled.shatter(centre: ball.position, radius: ball.radius, push: SIMD2(0, 30),
                            snow: .pi * ball.radius * ball.radius * 0.6)
        }
        if snowballs.isEmpty { setCatchesPointer(false) }
    }

    /// Snowballs and snowmen on the ground break up in front of the blade and go into its mound;
    /// presents lying in the drift are swept away. Returns the snow added to the mound.
    private func ploughToys(fromX: Double, toX: Double, direction: Double) -> Double {
        var added = 0.0
        let taken = snowballs.plough(fromX: fromX, toX: toX, direction: direction,
                                     isGround: SettledSnow.isGround(surface:))
        for ball in taken {
            settled.shatter(centre: ball.position, radius: ball.radius,
                            push: SIMD2(direction * ToySystem.ploughSpeed * 0.8, 40))
            added += .pi * ball.radius * ball.radius * 0.5
        }
        if !taken.isEmpty, snowballs.isEmpty { setCatchesPointer(false) }
        let low = min(fromX, toX), high = max(fromX, toX)
        presents.removeAll { present in
            guard present.host == nil, present.landedAt != nil,
                  present.position.x >= low - 20, present.position.x <= high else { return false }
            settled.shatter(centre: SIMD2(present.position.x, present.position.y + 8), radius: 10,
                            push: SIMD2(direction * ToySystem.ploughSpeed * 0.8, 40))
            return true
        }
        return added
    }

    /// Holding Option and sweeping the pointer through the drift starts a snowball there.
    private func rollWithOption(pointer: SIMD2<Double>) {
        guard NSEvent.modifierFlags.contains(.option) else { return }
        let now = CACurrentMediaTime()
        guard now - lastOptionBall > 0.8,
              let screen = screens.first(where: { Double($0.minX) <= pointer.x && pointer.x < Double($0.maxX) }),
              let depth = settled.groundHeight(atGlobalX: pointer.x), depth > 8,
              pointer.y < Double(screen.minY) + depth + 6,
              !snowballs.balls.contains(where: { let d = $0.position - pointer; return (d.x * d.x + d.y * d.y) < 3600 }) else { return }
        lastOptionBall = now
        snowballs.add(at: SIMD2(pointer.x, Double(screen.minY) + depth + 10), radius: 8,
                      seed: Float.random(in: 0..<1, using: &rng))
    }

    // MARK: Santa

    private func stepSleigh(dt: Double, now: CFTimeInterval) {
        if sleigh == nil, showSanta, now >= nextSleigh, let screen = screens.first {
            let size = ToySystem.sleighSize
            let dropX: Double
            if let host = chooseHost(in: snapshot.windows, neededHeight: 40) {
                let frame = host.window.frame
                dropX = Double(frame.minX) + Double(frame.width) * Double.random(in: 0.35...0.75, using: &rng)
            } else {
                dropX = Double(screen.minX) + Double(screen.width) * Double.random(in: 0.3...0.6, using: &rng)
            }
            let y = Double(screen.maxY) - ToySystem.menuBarAllowance - size.y * 0.5 - Double(screen.height) * 0.08
            sleigh = SleighRun(x: Double(screen.minX) - size.x / 2 - 20, y: y, dropX: dropX,
                               screenMaxX: Double(screen.maxX))
        }
        guard var run = sleigh else { return }
        run.x += ToySystem.sleighSpeed * dt
        // The presents are in the sack at the back of the sleigh.
        let sack = run.x - ToySystem.sleighSize.x * 0.36
        if !run.dropped, sack >= run.dropX {
            run.dropped = true
            if presents.count >= 3 { presents.removeFirst() }
            presents.append(Present(position: SIMD2(sack, run.y), tilt: Float.random(in: -0.25...0.25, using: &rng)))
        }
        if run.x - ToySystem.sleighSize.x / 2 > run.screenMaxX + 20 {
            sleigh = nil
            nextSleigh = now + (frequentSanta ? Double.random(in: 60...120, using: &rng)
                                              : Double.random(in: 180...360, using: &rng))
            return
        }
        sleigh = run
    }

    /// A present let go at `position` (bottom centre, global): it falls and lands like Santa's from the sleigh.
    func dropPresent(at position: SIMD2<Double>) {
        if presents.count >= 3 { presents.removeFirst() }
        presents.append(Present(position: position, tilt: Float.random(in: -0.15...0.15, using: &rng)))
    }

    private func stepPresents(dt: Double, now: CFTimeInterval) {
        guard !presents.isEmpty else { return }
        let windows = snapshot.windows
        presents = presents.compactMap { present in
            var p = present
            if let landedAt = p.landedAt, now - landedAt > ToySystem.presentLife + 2 { return nil }
            if p.landedAt != nil {
                // Ride on the window it landed on; fall again if that window goes or moves away.
                if let id = p.host {
                    if let window = windows.first(where: { $0.id == id }), window.layer == 0,
                       Double(window.frame.minX) <= p.position.x, p.position.x <= Double(window.frame.maxX) {
                        p.position = SIMD2(Double(window.frame.minX) + p.offsetX, Double(window.frame.maxY) - 1)
                        p.velocity = SIMD2(Float(window.velocity.dx), Float(window.velocity.dy))
                        return p
                    }
                    p.host = nil
                    p.landedAt = nil
                    p.velocity = .zero
                } else {
                    let depth = settled.groundHeight(atGlobalX: p.position.x) ?? 0
                    p.position.y = groundBaseline(atX: p.position.x) + depth * 0.6
                    return p
                }
            }
            p.fallSpeed = min(p.fallSpeed + 1100 * dt, 900)
            let next = p.position.y - p.fallSpeed * dt
            let landing = landingSurface(x: p.position.x, from: p.position.y)
            if next <= landing.y {
                p.position.y = landing.y
                p.fallSpeed = 0
                p.landedAt = now
                p.host = landing.host
                if let host = landing.host, let window = windows.first(where: { $0.id == host }) {
                    p.offsetX = p.position.x - Double(window.frame.minX)
                }
            } else {
                p.position.y = next
            }
            return p
        }
    }

    /// The highest edge below `y` at `x` that a present can land on: a window top that no window in
    /// front covers there, or the drift at the bottom of the screen.
    private func landingSurface(x: Double, from y: Double, excluding: CGWindowID? = nil) -> (y: Double, host: CGWindowID?) {
        let windows = snapshot.windows
        var best: (y: Double, host: CGWindowID?) = {
            let depth = settled.groundHeight(atGlobalX: x) ?? 0
            return (groundBaseline(atX: x) + depth * 0.6, nil)
        }()
        for (index, window) in windows.enumerated() where window.layer == 0 && window.id != excluding {
            let frame = window.frame
            let top = Double(frame.maxY) - 1
            guard Double(frame.minX) + 8 <= x, x <= Double(frame.maxX) - 8, top <= y + 1, top > best.y else { continue }
            let point = CGPoint(x: x, y: top + 4)
            if windows[..<index].contains(where: { $0.frame.contains(point) }) { continue }
            best = (top, window.id)
        }
        return best
    }

    /// How opaque a present is: fades in over its first moment and out at the end of its life.
    func presentAlpha(_ present: Present, now: CFTimeInterval) -> Float {
        guard let landedAt = present.landedAt else { return 1 }
        let left = ToySystem.presentLife + 2 - (now - landedAt)
        return Float(min(1, max(0, left / 2)))
    }

    func moundWidth(_ area: Double) -> Double { min(170, 26 + area.squareRoot() * 1.3) }
    func moundHeight(_ area: Double) -> Double { min(90, 6 + area.squareRoot() * 0.75) }

    // MARK: The tree's visitors

    /// The standing tree, for a visitor: its base (global), height and the window it is on.
    var treeSpot: (base: SIMD2<Double>, height: Double, host: CGWindowID?)? {
        guard showTree, let tree = placements[.tree], tree.visible || tree.onGround, treeWobble.isStanding,
              treeVisit == nil, !treeRestoring, (alphas[.tree] ?? 0) > 0.9 else { return nil }
        var base = tree.base
        if tree.onGround {
            base.y = groundBaseline(atX: base.x) + (settled.groundHeight(atGlobalX: base.x) ?? 0) * 0.7
        }
        return (base, tree.size.y, tree.onGround ? nil : hostWindow)
    }

    /// The raccoon has the tree: it goes where he takes it, leaning `tilt`.
    func carryTree(base: SIMD2<Double>, tilt: Double) {
        guard showTree else { return }
        if treeVisit == nil { takeTreeFromUser() }
        treeVisit = .carried(base: base, tilt: tilt)
    }

    /// He dropped it: it fades and comes back standing in its place.
    func returnTree() {
        guard treeVisit != nil else { return }
        treeRestoring = true
    }

    /// The yeti's third swing: the tree comes down, falling `direction` (1 right, -1 left), and is set up
    /// again a few seconds later.
    func fellTree(direction: Double) {
        guard showTree else { return }
        takeTreeFromUser()
        treeVisit = .felled(direction: direction < 0 ? -1 : 1, since: CACurrentMediaTime())
        // What hung on it falls off where it was and stays on the ground for hanging again.
        dropTreeOrnaments()
    }

    /// A visitor has the tree now: out of the user's hand, and standing in its place.
    private func takeTreeFromUser() {
        if heldTree {
            heldTree = false
            setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
        }
        hoveringTree = false
        if !treeWobble.isStanding { treeWobble.reset() }
    }

    /// An axe or a tug rocks the standing tree.
    func knockTree(_ spin: Double) { treeWobble.nudge(spin) }

    /// The top of whatever is under `x` at or below `y` (a window top or the drift), for a visitor's feet.
    func floorTop(x: Double, below y: Double) -> Double {
        landingSurface(x: x, from: y).y
    }

    /// A snowman dropped onto whatever is below (x, y): bottom, middle and head. Returns the bottom's id.
    @discardableResult
    func buildSnowman(atX x: Double, above y: Double, size: Double = 0.8) -> Int {
        var bottom = 0
        for (i, (radius, lift)) in [(34.0, 60.0), (25.0, 170.0), (17.0, 270.0)].enumerated() {
            let id = snowballs.add(at: SIMD2(x + Double.random(in: -2...2, using: &rng), y + lift * size), radius: radius * size,
                                   seed: Float.random(in: 0..<1, using: &rng))
            if i == 0 { bottom = id }
        }
        return bottom
    }

    // MARK: Ornaments

    /// Hangs one of each on the tree, and turns the tree on if it is off.
    func decorateTree() {
        ornaments.decorateTree(using: &rng)
        saveOrnaments()
    }

    /// A new ornament from the toolbar, under the pointer: it follows the pointer until the button comes
    /// up, then hangs on the tree or stays where it was dropped.
    func takeOrnament(_ kind: Ornament.Kind, at point: SIMD2<Double>) {
        if heldOrnament != nil { releaseSnowball() }
        let pic = RaidArt.picture(kind.file)
        let size = pic.size * RaidArt.ornamentScale
        // The pointer on its middle; the hook is the top of the loop (the star's foot).
        let grip = (pic.anchor - SIMD2(0.5, 0.5)) * size
        let id = ornaments.add(kind, at: point + grip)
        heldOrnament = id
        hoveredOrnament = nil
        ornamentGrip = grip
        setCatchesPointer(true)
        saveOrnaments()
    }

    // MARK: What snowmen wear

    /// A piece from the toolbar's Snowmen page, under the pointer: it follows the pointer until the
    /// button comes up, and goes on the snowman it is dropped on.
    func takeWear(_ wear: Wear, at point: SIMD2<Double>) {
        if heldWear != nil || heldOrnament != nil { releaseSnowball() }
        heldWear = wear
        wearGrip = .zero
        hoveringWear = false
        setCatchesPointer(true)
    }

    /// Takes everything off every snowman (Settings' choice no longer applies to them).
    func undressSnowmen() {
        wardrobe.undress(snowballs.snowmen.map { $0[0] })
    }

    /// Every snowman back in what Settings > Toys picks.
    func dressSnowmenAsSettings() { wardrobe.reset() }

    /// Every piece the snowmen wear, as drawn now (scarves first, things in the hand last), and the
    /// piece being carried. Global points.
    func wornPieces(now: CFTimeInterval) -> [(snowman: Int, frame: WearFrame)] {
        let balls = snowballs.balls
        guard balls.count >= 3 else { return [] }
        var byID: [Int: Snowball] = [:]
        for ball in balls { byID[ball.id] = ball }
        let order: [Wear.Slot] = [.neck, .chest, .face, .head, .hand]
        var pieces: [(snowman: Int, frame: WearFrame)] = []
        for ids in snowballs.snowmen {
            guard let middle = byID[ids[1]], let head = byID[ids[2]] else { continue }
            let outfit = wardrobe.outfit(of: ids[0])
            guard !outfit.isEmpty else { continue }
            let appear = Double(snowmanAppear(ids, now: now))
            guard appear > 0.02 else { continue }
            for slot in order {
                guard let wear = outfit[slot] else { continue }
                if wear.isScarf, scarflessSnowmen.contains(ids[0]) { continue }
                pieces.append((ids[0], wear.frame(head: (head.position, head.radius), middle: (middle.position, middle.radius),
                                                  aspect: aspect(of: wear), appear: appear)))
            }
        }
        return pieces
    }

    /// The carried piece as drawn at the pointer, the size it has on a middling snowman.
    var heldWearFrame: WearFrame? {
        guard let wear = heldWear else { return nil }
        let mouse = NSEvent.mouseLocation
        let pointer = SIMD2(Double(mouse.x), Double(mouse.y))
        var frame = wear.frame(head: (pointer, 19), middle: (pointer, 27), aspect: aspect(of: wear))
        frame.centre = pointer + wearGrip
        return frame
    }

    private func aspect(of wear: Wear) -> Double {
        if let known = wearAspects[wear] { return known }
        let size = ToyPicture.image(wear.file)?.size ?? CGSize(width: 1, height: 1)
        let aspect = Double(size.width) / max(1, Double(size.height))
        wearAspects[wear] = aspect
        return aspect
    }

    /// The worn piece under a point, front-most (drawn last) first.
    private func wornPiece(at point: SIMD2<Double>) -> (snowman: Int, frame: WearFrame)? {
        wornPieces(now: CACurrentMediaTime()).reversed().first { $0.frame.contains(point) }
    }

    /// The standing snowman a piece dropped at `point` goes on: the nearest whose balls (or the space
    /// just above his head, for a hat) are under it.
    private func snowman(near point: SIMD2<Double>) -> Int? {
        var byID: [Int: Snowball] = [:]
        for ball in snowballs.balls { byID[ball.id] = ball }
        var best: (id: Int, score: Double)?
        for ids in snowballs.snowmen {
            guard let bottom = byID[ids[0]], let middle = byID[ids[1]], let head = byID[ids[2]] else { continue }
            let hand = middle.position + Wear.hand * middle.radius
            let reach: [(SIMD2<Double>, Double)] = [
                (head.position + SIMD2(0, head.radius * 0.6), head.radius * 1.9),
                (middle.position, middle.radius * 1.15),
                (bottom.position, bottom.radius * 1.1),
                (hand, middle.radius * 1.2),
            ]
            for (centre, radius) in reach {
                let d = point - centre
                let score = (d.x * d.x + d.y * d.y).squareRoot() / radius
                if score <= 1, score < (best?.score ?? .infinity) { best = (ids[0], score) }
            }
        }
        return best?.id
    }

    private func releaseWear() {
        guard let wear = heldWear, let frame = heldWearFrame else { return }
        heldWear = nil
        // Judged by where the piece is, not the pointer: a hat carried by its brim goes on the head under it.
        if let id = snowman(near: frame.centre) ?? snowman(near: frame.centre - wearGrip) {
            wardrobe.put(wear, on: id)
        }
        setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
    }

    private func stepWear(now: CFTimeInterval) {
        if heldWear != nil, NSEvent.pressedMouseButtons & 1 == 0 { releaseWear() }
        // Outfits go with the snowman's bottom ball; one kept apart for a moment keeps his.
        if !wardrobe.outfits.isEmpty { wardrobe.keep(only: Set(snowballs.balls.map(\.id))) }
        if heldWear == nil, snowballs.heldID == nil, heldOrnament == nil, !heldTree, NSEvent.pressedMouseButtons == 0,
           !snowballs.isEmpty {
            let mouse = NSEvent.mouseLocation
            hoveringWear = wornPiece(at: SIMD2(Double(mouse.x), Double(mouse.y))) != nil
        } else {
            hoveringWear = false
        }
        setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
    }

    // MARK: The yeti's loot

    /// Something the yeti can carry off: an ornament (its id), the gift by the tree, or one of Santa's presents.
    enum Loot: Equatable {
        case ornament(Int)
        case gift
        case present(Int)

        /// As one Int for `YetiRaid`: ornaments keep their ids (from 1), the gift is 0, presents below 0.
        var id: Int {
            switch self {
            case .ornament(let id): return id
            case .gift: return 0
            case .present(let i): return -1 - i
            }
        }

        init(id: Int) {
            self = id > 0 ? .ornament(id) : id == 0 ? .gift : .present(-1 - id)
        }
    }

    /// What is lying on the floor at `floorY` within `reach` of `x`, for the yeti to take.
    func loot(near x: Double, floorY: Double, reach: Double) -> [(id: Int, x: Double)] {
        var found: [(id: Int, x: Double)] = []
        for o in ornaments.ornaments where !o.onTree && o.id != heldOrnament {
            let lift = o.hook.y - floorY
            if abs(o.hook.x - x) < reach, lift > -12, lift < 70 { found.append((Loot.ornament(o.id).id, o.hook.x)) }
        }
        if showGift, !giftStolen, let gift = placements[.gift], (alphas[.gift] ?? 0) > 0.5,
           abs(gift.base.x - x) < reach, abs(gift.base.y - floorY) < 40 {
            found.append((Loot.gift.id, gift.base.x))
        }
        for (i, present) in presents.enumerated() where present.landedAt != nil {
            if abs(present.position.x - x) < reach, abs(present.position.y - floorY) < 40 {
                found.append((Loot.present(i).id, present.position.x))
            }
        }
        return found
    }

    /// The yeti picked it up: it leaves the desktop. Returns the picture to draw in his arms and its
    /// height in points.
    func takeLoot(_ id: Int) -> (picture: String, height: Double)? {
        switch Loot(id: id) {
        case .ornament(let id):
            guard let o = ornaments.ornament(id) else { return nil }
            ornaments.remove(id)
            if hoveredOrnament == id { hoveredOrnament = nil }
            saveOrnaments()
            return (o.kind.file, RaidArt.picture(o.kind.file).size.y * RaidArt.ornamentScale)
        case .gift:
            guard let gift = placements[.gift] else { return nil }
            giftStolen = true
            return ("gift", gift.size.y)
        case .present(let i):
            guard presents.indices.contains(i) else { return nil }
            presents.remove(at: i)
            return ("gift", ToySystem.presentHeight)
        }
    }

    func clearOrnaments() {
        ornaments.removeAll()
        heldOrnament = nil
        hoveredOrnament = nil
        saveOrnaments()
        setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
    }

    private func saveOrnaments() {
        UserDefaults.standard.set(ornaments.encoded, forKey: ToySystem.ornamentsKey)
    }

    /// Points per picture pixel for an ornament: bigger on a bigger tree.
    func ornamentScale(_ ornament: Ornament) -> Double {
        guard ornament.onTree, let height = treePose?.size.y ?? placements[.tree]?.size.y else { return RaidArt.ornamentScale }
        return RaidArt.ornamentScale * height / ToySystem.treeHeightOnWindow
    }

    /// The tree as drawn now, without its sway: base, size and lean, or nil if it is not out standing
    /// or lying (felled, it shows no ornaments).
    var treePose: (base: SIMD2<Double>, size: SIMD2<Double>, tilt: Double)? {
        guard let tree = drawables.first(where: { $0.kind == .tree }), tree.felled == 0 else { return nil }
        return (tree.base, tree.size, tree.tilt)
    }

    /// Where an ornament's hook is now (global).
    func ornamentHook(_ id: Int) -> SIMD2<Double>? {
        guard let o = ornaments.ornament(id) else { return nil }
        guard o.onTree else { return o.hook }
        guard let pose = treePose else { return nil }
        let p = ToySprites.treePoint(SIMD2(Float(o.hook.x), Float(o.hook.y)),
                                     base: SIMD2(Float(pose.base.x), Float(pose.base.y)),
                                     size: SIMD2(Float(pose.size.x), Float(pose.size.y)), tilt: Float(pose.tilt))
        return SIMD2(Double(p.x), Double(p.y))
    }

    /// A global point as a point of the standing tree's picture, if the tree is out and upright.
    private func treeFraction(of point: SIMD2<Double>) -> SIMD2<Double>? {
        guard let pose = treePose, abs(pose.tilt) < 0.4, treeVisit == nil, !treeWobble.isLoose else { return nil }
        return treePictureFraction(of: point, pose: pose)
    }

    /// A global point as a point of the tree's picture as drawn in `pose` (0...1 across, y up from the base).
    private func treePictureFraction(of point: SIMD2<Double>,
                                     pose: (base: SIMD2<Double>, size: SIMD2<Double>, tilt: Double)) -> SIMD2<Double> {
        // Undo the lean about the base's edge (the same transform as ToySprites.treePoint).
        let tilt = pose.tilt
        let pivot = SIMD2(pose.base.x + max(-1, min(1, tilt / 0.3)) * pose.size.x * 0.45, pose.base.y)
        let d = point - pivot
        let c = cos(tilt), s = sin(tilt)
        let p = pivot + SIMD2(d.x * c - d.y * s, d.x * s + d.y * c)
        return SIMD2((p.x - pose.base.x) / pose.size.x + 0.5, (p.y - pose.base.y) / pose.size.y)
    }

    /// The ornament under a point, front-most first.
    private func ornament(at point: SIMD2<Double>) -> Int? {
        for o in ornaments.ornaments.reversed() {
            guard let hook = ornamentHook(o.id) else { continue }
            let pic = RaidArt.picture(o.kind.file)
            let scale = ornamentScale(o)
            let size = pic.size * scale
            let origin = hook - pic.anchor * size
            // The body, not the thread above it.
            let rect = CGRect(x: origin.x - 4, y: origin.y - 4, width: size.x + 8, height: size.y * (o.isTopper ? 1 : 0.72) + 8)
            if rect.contains(CGPoint(x: point.x, y: point.y)) { return o.id }
        }
        return nil
    }

    /// Ornaments on a felled tree fall to the ground under where they hung.
    private func dropTreeOrnaments() {
        for o in ornaments.ornaments where o.onTree {
            guard let hook = ornamentHook(o.id) else { continue }
            let y = landingSurface(x: hook.x, from: hook.y).y
            let pic = RaidArt.picture(o.kind.file)
            ornaments.drop(o.id, global: SIMD2(hook.x, y + pic.size.y * pic.anchor.y * RaidArt.ornamentScale - 2), treePoint: nil)
        }
        saveOrnaments()
    }

    private func stepOrnaments(dt: Double) {
        guard !ornaments.isEmpty else {
            hoveredOrnament = nil
            return
        }
        let mouse = NSEvent.mouseLocation
        let pointer = SIMD2(Double(mouse.x), Double(mouse.y))
        if let id = heldOrnament {
            if NSEvent.pressedMouseButtons & 1 == 0 {
                releaseSnowball()
            } else {
                ornaments.carry(id, to: pointer + ornamentGrip, velocity: pointerVelocity)
            }
        } else if snowballs.heldID == nil {
            hoveredOrnament = NSEvent.pressedMouseButtons == 0 ? ornament(at: pointer) : nil
        }
        let spin = treeWobble.spin
        ornaments.step(dt: dt, treePush: -(spin - lastTreeSpin) * 0.9)
        lastTreeSpin = spin
        setCatchesPointer(snowballs.heldID != nil || hoveredBall != nil)
    }

    // MARK: Layout

    private func layout() {
        var placements: [ToyKind: Placement] = [:]
        let windows = snapshot.windows

        treeOccluders = []
        // The window the tree stood on by itself has gone (closed, minimised): it falls from there too.
        if showTree, treePin == nil, let old = hostWindow, !windows.contains(where: { $0.id == old }) {
            treePin = .window(old, offsetX: 0)
        }
        if showTree || showGift {
            let stand = treeStand(in: windows)
            let host: (window: TrackedWindow, index: Int)?
            switch stand {
            case .window(let index, _)?: host = (windows[index], index)
            case nil:
                let neededHeight = showTree ? ToySystem.treeHeightOnWindow * treeScale : ToySystem.giftHeightOnWindow
                host = chooseHost(in: windows, neededHeight: neededHeight)
            default: host = nil
            }
            if host?.window.id != hostWindow {
                // On another window now: standing, it stands up straight there.
                if treeWobble.isStanding { treeWobble.reset() }
                treeHostVelocity = nil
                treeImpulse = .zero
            }
            hostWindow = host?.window.id
            let giftOnWindow = SIMD2(ToySystem.giftHeightOnWindow * ToySystem.giftAspect, ToySystem.giftHeightOnWindow)
            if let host {
                let frame = host.window.frame
                let velocity = SIMD2(Float(host.window.velocity.dx), Float(host.window.velocity.dy))
                let occluders = windows[..<host.index].map(\.frame)
                let baseY = Double(frame.maxY) - 1
                let treeHeight = ToySystem.treeHeightOnWindow * treeScale
                let treeSize = SIMD2(treeHeight * ToySystem.treeAspect, treeHeight)
                var treeX = Double(frame.minX) + max(treeSize.x * 0.6 + 20, Double(frame.width) * 0.16)
                if case .window(_, let x)? = stand { treeX = x }
                if showTree {
                    let base = SIMD2(treeX, baseY)
                    placements[.tree] = Placement(base: base, size: treeSize,
                                                  visible: !isCovered(base: base, size: treeSize, by: occluders),
                                                  velocity: velocity, onGround: false)
                    treeOccluders = occluders
                }
                if showGift {
                    let giftX = showTree ? treeX + treeSize.x * 0.42 + giftOnWindow.x * 0.35 : treeX
                    let base = SIMD2(giftX, baseY)
                    placements[.gift] = Placement(base: base, size: giftOnWindow,
                                                  visible: !isCovered(base: base, size: giftOnWindow, by: occluders),
                                                  velocity: velocity, onGround: false)
                }
            } else if case .dock(let x, let y)? = stand {
                let treeHeight = ToySystem.treeHeightOnWindow * treeScale
                let treeSize = SIMD2(treeHeight * ToySystem.treeAspect, treeHeight)
                placements[.tree] = Placement(base: SIMD2(x, y), size: treeSize, visible: true, velocity: .zero, onGround: false)
                if showGift {
                    placements[.gift] = Placement(base: SIMD2(x + treeSize.x * 0.42 + giftOnWindow.x * 0.35, y), size: giftOnWindow,
                                                  visible: true, velocity: .zero, onGround: false)
                }
            } else if let screen = groundScreen(for: stand) {
                let treeHeight = ToySystem.treeHeightOnGround * treeScale
                let treeSize = SIMD2(treeHeight * ToySystem.treeAspect, treeHeight)
                let giftSize = SIMD2(ToySystem.giftHeightOnGround * ToySystem.giftAspect, ToySystem.giftHeightOnGround)
                var treeX = Double(screen.minX) + max(treeSize.x * 0.6 + 24, Double(screen.width) * 0.1)
                if case .ground(_, let x)? = stand { treeX = x }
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

        if showCampfire, campfireOnDock, let dock = settled.dockTop, dock.width > 100 {
            let width = ToySystem.campfireWidthOnDock
            let size = SIMD2(width, width / ToySystem.campfireAspect)
            // Inside the Dock's right end, on its top edge, clear of the rounded corner.
            let x = Double(dock.minX + dock.width) - width * 0.5 - 18
            placements[.campfire] = Placement(base: SIMD2(x, Double(dock.y) - size.y * 0.12), size: size,
                                              visible: true, velocity: .zero, onGround: false)
        } else if showCampfire, let screen = screens.first {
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

    /// Where the tree stands when the user put it somewhere (or it fell there).
    private enum TreeStand {
        case window(index: Int, x: Double)
        case dock(x: Double, y: Double)
        case ground(screen: CGRect, x: Double)
    }

    /// The tree's place from its pin, or nil to put it on the front window by itself. A window that went
    /// away (or has no room above it now) drops the tree from where it stood.
    private func treeStand(in windows: [TrackedWindow]) -> TreeStand? {
        guard showTree, let pin = treePin else { return nil }
        switch pin {
        case .window(let id, let offset):
            if let index = windows.firstIndex(where: { $0.id == id }), canHoldTree(windows[index]) {
                let frame = windows[index].frame
                return .window(index: index, x: Double(frame.minX) + min(max(offset, 14), max(14, Double(frame.width) - 14)))
            }
            if let old = placements[.tree], treeVisit == nil, !treeRestoring, !heldTree, (alphas[.tree] ?? 0) > 0.5 {
                treeWobble.drop(from: old.base)
                treeFlightExcludes = id
            }
            treePin = nil
            return nil
        case .dock(let x):
            if let dock = settled.dockTop, Double(dock.minX) + 12 <= x, x <= Double(dock.minX + dock.width) - 12 {
                return .dock(x: x, y: Double(dock.y))
            }
            return groundStand(x: x)
        case .ground(let x):
            return groundStand(x: x)
        }
    }

    private func groundStand(x: Double) -> TreeStand? {
        guard let screen = screens.first(where: { Double($0.minX) <= x && x < Double($0.maxX) }) else { return nil }
        return .ground(screen: screen, x: min(max(x, Double(screen.minX) + 40), Double(screen.maxX) - 40))
    }

    private func groundScreen(for stand: TreeStand?) -> CGRect? {
        if case .ground(let screen, _)? = stand { return screen }
        return screens.first
    }

    /// A window the tree can stand on: an ordinary window, on a screen, with some room above it.
    private func canHoldTree(_ window: TrackedWindow) -> Bool {
        guard window.layer == 0, window.frame.width >= 120, window.frame.height >= 60,
              let screen = screens.first(where: { $0.minX <= window.frame.midX && window.frame.midX < $0.maxX }) else { return false }
        return window.frame.maxY + 40 <= screen.maxY && window.frame.maxY > screen.minY + 40
    }

    /// What a falling tree at `x` comes down on, below `y`: a window top it can stand on that no window in
    /// front covers there, the Dock, or the drift.
    private func treeLanding(x: Double, from y: Double, excluding: CGWindowID?) -> (y: Double, pin: TreePin) {
        let windows = snapshot.windows
        let depth = settled.groundHeight(atGlobalX: x) ?? 0
        var best: (y: Double, pin: TreePin) = (groundBaseline(atX: x) + depth * 0.7, .ground(x: x))
        if let dock = settled.dockTop, Double(dock.minX) + 12 <= x, x <= Double(dock.minX + dock.width) - 12,
           Double(dock.y) <= y + 1, Double(dock.y) > best.y {
            best = (Double(dock.y), .dock(x: x))
        }
        for (index, window) in windows.enumerated() where window.id != excluding && canHoldTree(window) {
            let frame = window.frame
            let top = Double(frame.maxY) - 1
            guard Double(frame.minX) + 8 <= x, x <= Double(frame.maxX) - 8, top <= y + 1, top > best.y else { continue }
            let point = CGPoint(x: x, y: top + 4)
            if windows[..<index].contains(where: { $0.frame.contains(point) }) { continue }
            best = (top, .window(window.id, offsetX: x - Double(frame.minX)))
        }
        return best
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

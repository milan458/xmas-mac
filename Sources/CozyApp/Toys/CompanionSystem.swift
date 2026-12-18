import AppKit
import CozyKit
import CoreGraphics
import Metal
import QuartzCore

/// The fox companion (docs/COMPANION.md): a cartoon fox who lives on the desktop. He walks the
/// bottom of the screen, the Dock and the tops of windows, rides a window you move, jumps down when it
/// closes or is flung, keeps off the window you are working in, naps while you type and wanders when
/// you step away. Click him and he laughs.
///
/// The mind is `Companion` and the drawing `FoxPuppet` and `FoxRig` (CozyKit); this class feeds them
/// the windows, the pointer and idle time, and turns the rig's quads into sprites from `fox_atlas`.
/// Windows come from the same `CGWindowListCopyWindowInfo` snapshot as the snow, the pointer from
/// `NSEvent.mouseLocation` and clicks from a global mouse-down monitor: none of them needs a permission.
/// Shared by every screen's renderer; runs on the main thread; positions are global Cocoa coordinates.
final class CompanionSystem {
    var enabled = false {
        didSet {
            guard enabled != oldValue else { return }
            if enabled { start() } else { stop() }
        }
    }
    /// The overlay is under the windows: window tops are hidden, so he keeps to the ground.
    var behindWindows = false
    /// Hidden for a while (the scarf fox is visiting: one fox at a time).
    var stepAside = false

    /// Standing height, ears to paws (points).
    static let size = 90.0
    private static var scale: Float { Float(size) / FoxRig.standingHeight }
    /// A window front edge in front of his spot, this high above the edge, hides it.
    private static let standingBand = 34.0

    private let settled: SettledSnow
    private var screens: [CGRect] = []
    private var visibleTops: [CGFloat] = []
    private var snapshot = WindowSnapshot.empty
    private var mind = Companion(size: CompanionSystem.size)
    private var puppet = FoxPuppet(seed: UInt64.random(in: 0...UInt64.max))
    private var lastStep: CFTimeInterval = 0
    private var pointer = SIMD2<Double>.zero
    private var pointerVelocity = SIMD2<Double>.zero
    private var idleSeconds = 0.0
    private var lastIdleCheck: CFTimeInterval = 0
    private var clickMonitor: Any?
    /// Fades him in when he arrives and out when he steps aside.
    private var alpha = 0.0
    /// -1...1 while turning round (a quick squash through zero), the facing otherwise.
    private var turn = 1.0
    /// How far he sits up on the snow under him (points), smoothed.
    private var lift = 0.0
    private var lastFacing = 1.0
    /// This frame's pieces of the fox, shared by every screen.
    private var quads: [FoxQuad] = []

    init(settled: SettledSnow) {
        self.settled = settled
    }

    func updateScreens() {
        screens = NSScreen.screens.map(\.frame)
        visibleTops = NSScreen.screens.map(\.visibleFrame.maxY)
    }

    func update(snapshot: WindowSnapshot) {
        self.snapshot = snapshot
    }

    private func start() {
        mind = Companion(size: CompanionSystem.size)
        alpha = 0
        clickMonitor = NSEvent.addGlobalMonitorForEvents(matching: .leftMouseDown) { [weak self] _ in
            self?.clicked(at: NSEvent.mouseLocation)
        }
    }

    private func stop() {
        if let monitor = clickMonitor { NSEvent.removeMonitor(monitor) }
        clickMonitor = nil
    }

    private func clicked(at point: NSPoint) {
        guard enabled, alpha > 0.5 else { return }
        let p = SIMD2(Double(point.x), Double(point.y))
        let middle = mind.position + SIMD2(0, CompanionSystem.size * 0.45)
        let d = p - middle
        guard abs(d.x) < CompanionSystem.size * 0.7, abs(d.y) < CompanionSystem.size * 0.55 else { return }
        if mind.isAsleep {
            mind.poke()
        } else {
            puppet.laugh()
        }
    }

    // MARK: Step

    /// Every screen's renderer calls this each frame; only the first call per frame does anything.
    func step(now: CFTimeInterval) {
        guard enabled else { return }
        let dt = min(now - lastStep, 0.1)
        guard dt > 0.004 else { return }
        lastStep = now

        let mouse = NSEvent.mouseLocation
        let current = SIMD2(Double(mouse.x), Double(mouse.y))
        pointerVelocity = pointerVelocity * 0.35 + (current - pointer) / dt * 0.65
        pointer = current
        if now - lastIdleCheck >= 1 {
            lastIdleCheck = now
            idleSeconds = PlaySystem.secondsIdle()
        }

        let surfaces = companionSurfaces()
        let front = behindWindows ? nil : snapshot.windows.first(where: { $0.layer == 0 }).map { Int($0.id) }
        mind.step(dt: dt, input: Companion.Input(surfaces: surfaces, frontWindow: front, pointer: pointer,
                                                 pointerVelocity: pointerVelocity, idleSeconds: idleSeconds),
                  puppetUp: puppet.isUp)

        let scale = Double(CompanionSystem.scale)
        var drive = FoxPuppet.Drive()
        drive.speed = Float(mind.speed / scale)
        drive.whole = mind.wantsWhole
        drive.crouch = Float(mind.crouch)
        drive.air = Float(mind.air)
        drive.tilt = Float(mind.tilt)
        drive.look = Float(mind.look)
        let a = mind.acceleration
        drive.acceleration = SIMD2(Float(a.x * mind.facing / scale), Float(-a.y / scale))
        puppet.step(dt: dt, drive: drive)

        // Turning round: a quick squash through zero.
        if mind.facing != lastFacing {
            lastFacing = mind.facing
            if mind.isAirborne { turn = mind.facing }
        }
        let towards = mind.facing
        turn += (towards - turn).clamped(to: -dt / 0.09...dt / 0.09)

        let target = mind.placed && !stepAside ? 1.0 : 0.0
        alpha += (target - alpha).clamped(to: -dt / 0.4...dt / 0.6)
        if stepAside && alpha == 0 { mind = Companion(size: CompanionSystem.size) }

        let wanted = mind.isAirborne ? 0 : snowLift()
        lift += (wanted - lift) * min(1, dt * 8)
        quads = alpha > 0.001 && mind.placed ? FoxRig.quads(puppet.pose) : []
    }

    /// The edges he can stand on: the bottom of each screen and the Dock (from the snow's own edges),
    /// and the tops of the windows with what is in front of them taken out.
    private func companionSurfaces() -> [CompanionSurface] {
        var out: [CompanionSurface] = []
        for s in settled.landingSurfaces where s.id < 0 {
            out.append(CompanionSurface(s, isWindow: false))
        }
        guard !behindWindows else { return out }
        let windows = snapshot.windows
        let cellWidth = 4.0
        for (index, w) in windows.enumerated() where w.layer == 0 {
            let f = w.frame
            guard f.width >= CompanionSystem.size * 2.4, f.height >= 60 else { continue }
            // Room above it for him, under the menu bar.
            guard let screen = screens.indices.first(where: { screens[$0].minX <= f.midX && f.midX < screens[$0].maxX }),
                  Double(f.maxY) + CompanionSystem.size * 0.8 <= Double(visibleTops[screen]) else { continue }
            let count = Int(Double(f.width) / cellWidth)
            let runs = EdgeVisibility.visibleCells(edgeMinX: Double(f.minX), edgeY: Double(f.maxY), cellCount: count,
                                                   cellWidth: cellWidth, bandHeight: CompanionSystem.standingBand,
                                                   occluders: windows[..<index].map(\.frame))
            let edge = LandingSurface(id: Int(w.id), minX: Double(f.minX), y: Double(f.maxY), cellWidth: cellWidth,
                                      cellCount: count, visible: runs)
            out.append(CompanionSurface(edge, isWindow: true,
                                        velocity: SIMD2(Double(w.velocity.dx), Double(w.velocity.dy))))
        }
        return out
    }

    /// He stands on the snow, a little sunk into it.
    private func snowLift() -> Double {
        guard let id = mind.surfaceID, let s = settled.landingSurfaces.first(where: { $0.id == id }),
              let cell = s.cell(at: mind.position.x), let h = settled.snowHeight(surface: id, cell: cell) else { return 0 }
        return Double(h) * 0.6
    }

    // MARK: Drawing

    /// Adds this screen's sprites. `screen` is the screen's frame in global coordinates.
    func appendSprites(into sprites: SpriteBatch, screen: CGRect, now: CFTimeInterval, textures: TextureLibrary) {
        guard enabled, !quads.isEmpty, let atlas = textures.texture(named: "fox_atlas") else { return }
        let s = CompanionSystem.scale
        let base = SIMD2(Float(mind.position.x - Double(screen.minX)), Float(mind.position.y + lift - Double(screen.minY)))
        // Only the screens he is on.
        let reach = Float(CompanionSystem.size) * 1.6
        guard base.x > -reach, base.x < Float(screen.width) + reach, base.y > -reach, base.y < Float(screen.height) + reach
        else { return }
        let a = Float(alpha)

        if !mind.isAirborne {
            let width: Float = mind.wantsWhole == .sleep ? 0.95 : 0.8
            sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + 1.5),
                                       size: SIMD2(Float(CompanionSystem.size) * width, 9), mode: .shadow,
                                       color: SIMD4(0, 0, 0, 0.3 * a)))
        }

        let x = Float(turn)
        let facing: Float = x < 0 ? -1 : 1
        let squeeze = max(abs(x), 0.08)
        let size = SIMD2<Float>(FoxRigData.atlasSize.x, FoxRigData.atlasSize.y)
        for q in quads {
            let centre = SIMD2(base.x + x * q.center.x * s, base.y - q.center.y * s)
            let uv = SIMD4(q.atlas.x / size.x, q.atlas.y / size.y, (q.atlas.x + q.atlas.z) / size.x, (q.atlas.y + q.atlas.w) / size.y)
            var sprite = SpriteInstance(center: centre, size: SIMD2(q.size.x * s * squeeze, q.size.y * s), mode: .texture,
                                        color: SIMD4(1, 1, 1, a), uv: uv, rotation: -q.rotation * facing)
            if facing < 0 { sprite.flipX() }
            sprites.add(sprite, texture: atlas)
        }
    }
}

private extension Double {
    func clamped(to range: ClosedRange<Double>) -> Double { Swift.min(Swift.max(self, range.lowerBound), range.upperBound) }
}

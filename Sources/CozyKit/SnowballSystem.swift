import Foundation

private func length(_ v: SIMD2<Double>) -> Double { (v.x * v.x + v.y * v.y).squareRoot() }

/// A ball of snow that the pointer rolls along window tops and the ground, or picks up and carries.
/// It picks up snow as it rolls, falls off edges, lands on whatever is below (including another
/// ball) and stacks. Global coordinates, y up, points. `position` is the centre.
public struct Snowball: Equatable {
    public enum Support: Equatable {
        case surface(Int)
        case ball(Int)
        /// Picked up: it follows the pointer until it is let go.
        case held
        /// Hugged by the fox on his back: it stays where he holds it (`SnowballSystem.cradle`).
        case fox
    }

    public var id: Int
    public var position: SIMD2<Double>
    public var radius: Double
    public var velocity: SIMD2<Double>
    /// Rolling angle, radians; turns the surface texture.
    public var roll: Double
    public var support: Support? {
        didSet { if support != oldValue { surfaceMinX = nil } }
    }
    public var seed: Float
    /// It came off a window top (rolled off, or shaken off) and has not landed yet: it breaks where it
    /// comes down.
    public var fromWindow = false
    /// Where the left end of the surface it rests on was last step, so it moves with a dragged window.
    var surfaceMinX: Double?

    public init(id: Int, position: SIMD2<Double>, radius: Double, seed: Float) {
        self.id = id
        self.position = position
        self.radius = radius
        self.velocity = .zero
        self.roll = 0
        self.support = nil
        self.seed = seed
        self.surfaceMinX = nil
    }

    public var bottom: Double { position.y - radius }
    public var top: Double { position.y + radius }
}

public struct SnowballSystem {
    public static let gravity: Double = 1500
    public static let maxFallSpeed: Double = 1400
    /// Rolling resistance, per second.
    public static let friction: Double = 1.6
    public static let maxRadius: Double = 60
    public static let maxBalls = 12
    /// Fraction of the snow under a rolling ball that sticks to it.
    public static let pickUp: Float = 0.35
    /// A ball landing this close to another's centre (as a fraction of the lower ball's radius) stays on top.
    public static let stackTolerance: Double = 0.55
    /// A ball bigger than this times the one below it does not stay on top: it rolls off.
    public static let maxStackRatio: Double = 1.15
    /// Three balls make a snowman; nothing more goes on a head.
    public static let maxStack = 3
    /// How far outside a ball the pointer can still pick it up, points.
    public static let grabSlack: Double = 4
    /// A carried ball catches up with the pointer at this rate (per second).
    public static let carryFollow: Double = 28
    /// The fastest a ball let go of flies, points per second.
    public static let maxThrowSpeed: Double = 1100
    /// Let go faster than this, a ball is thrown rather than put down on the ball under it.
    public static let placeSpeed: Double = 450

    public private(set) var balls: [Snowball] = []
    /// The ball the pointer is carrying.
    public private(set) var heldID: Int?
    /// Where the pointer took hold of it, from its centre.
    private var grabOffset = SIMD2<Double>.zero
    private var nextID = 1
    /// Steps since the fox last held each ball he has: one he stops holding falls.
    private var cradleAge: [Int: Int] = [:]
    /// Balls that broke since the last `takeBroken()`: fallen from a window, or a snowman knocked down.
    private var broken: [Snowball] = []

    public init() {}

    public var isEmpty: Bool { balls.isEmpty }

    @discardableResult
    public mutating func add(at position: SIMD2<Double>, radius: Double, seed: Float) -> Int {
        if balls.count >= SnowballSystem.maxBalls, let oldest = balls.firstIndex(where: { $0.id != heldID }) {
            balls.remove(at: oldest)
        }
        let id = nextID
        nextID += 1
        balls.append(Snowball(id: id, position: position, radius: radius, seed: seed))
        return id
    }

    public mutating func removeAll() {
        balls.removeAll()
        heldID = nil
    }

    /// Stacks of three (bottom, middle, top ball ids) that make a snowman. One being carried or
    /// falling stays a snowman.
    public var snowmen: [[Int]] {
        var result: [[Int]] = []
        for bottom in balls {
            if case .ball? = bottom.support { continue }
            guard let middle = balls.first(where: { $0.support == .ball(bottom.id) }),
                  let top = balls.first(where: { $0.support == .ball(middle.id) }) else { continue }
            result.append([bottom.id, middle.id, top.id])
        }
        return result
    }

    // MARK: Picking up

    /// The ball a click at `point` would pick up: the one the point is most inside of.
    public func ball(at point: SIMD2<Double>) -> Int? {
        var best: (id: Int, closeness: Double)?
        for ball in balls {
            let d = point - ball.position
            let reach = max(ball.radius, 10) + SnowballSystem.grabSlack
            let distance = (d.x * d.x + d.y * d.y).squareRoot()
            guard distance <= reach else { continue }
            let closeness = distance / reach
            if best.map({ closeness < $0.closeness }) ?? true { best = (ball.id, closeness) }
        }
        return best?.id
    }

    /// Picks up the ball at `point`, with any balls stacked on it. Returns false if there is none.
    @discardableResult
    public mutating func grab(at point: SIMD2<Double>) -> Bool {
        guard heldID == nil, let id = ball(at: point), let index = balls.firstIndex(where: { $0.id == id }) else { return false }
        heldID = id
        grabOffset = point - balls[index].position
        balls[index].support = .held
        balls[index].velocity = .zero
        return true
    }

    /// Lets go of the carried ball. Over another ball it is put down on top of it (the id returned);
    /// otherwise it falls, or flies off if it was moving fast.
    @discardableResult
    public mutating func release() -> Int? {
        defer { heldID = nil }
        guard let id = heldID, let index = balls.firstIndex(where: { $0.id == id }) else { return nil }
        var ball = balls[index]
        ball.support = nil
        let speed = length(ball.velocity)
        if speed > SnowballSystem.maxThrowSpeed { ball.velocity *= SnowballSystem.maxThrowSpeed / speed }
        var placedOn: Int?
        if speed < SnowballSystem.placeSpeed, let target = dropTarget(for: id), let base = balls.first(where: { $0.id == target }) {
            ball.position.x = base.position.x
            ball.velocity = .zero
            if ball.bottom <= base.top + 2 {
                // Overlapping it: straight on top.
                ball.support = .ball(target)
                ball.position.y = base.top + ball.radius * 0.86
            }
            // Otherwise it drops straight down onto it.
            placedOn = target
        }
        balls[index] = ball
        return placedOn
    }

    /// The ball a carried ball would be put down on if let go now: under it, near its middle, with
    /// nothing on it yet, at least nearly as big, and low enough in its stack for everything carried.
    public func dropTarget(for id: Int) -> Int? {
        guard let ball = balls.first(where: { $0.id == id }) else { return nil }
        let carried = stackHeight(of: ball)
        var best: Snowball?
        for other in balls where other.id != id {
            guard let support = other.support, support != .held, support != .fox, !rests(other, on: id) else { continue }
            guard ball.radius <= other.radius * SnowballSystem.maxStackRatio,
                  depth(of: other) + 1 + carried <= SnowballSystem.maxStack,
                  !balls.contains(where: { $0.support == .ball(other.id) }) else { continue }
            let dx = abs(ball.position.x - other.position.x)
            guard dx < other.radius * 0.9 + ball.radius * 0.4,
                  ball.position.y > other.position.y,
                  ball.bottom - other.top < 260 else { continue }
            if best.map({ other.top > $0.top }) ?? true { best = other }
        }
        return best?.id
    }

    /// The lowest surface with a visible cell at `x`: the ground, or the Dock over it.
    public static func floorSurface(at x: Double, surfaces: [LandingSurface]) -> LandingSurface? {
        var best: LandingSurface?
        for surface in surfaces where surface.cell(at: x) != nil {
            if best.map({ surface.y < $0.y }) ?? true { best = surface }
        }
        return best
    }

    /// Advances every ball by `dt`.
    /// - surfaces: window tops, the Dock and the ground, as for falling clumps.
    /// - surfaceTop: snow height on a surface's cell.
    /// - pointer, pointerVelocity: where the mouse is and how fast it moves (a carried ball follows it).
    /// - collect: removes snow from cells `from..<to` of a surface and returns the area taken (square points).
    public mutating func step(dt: Double, surfaces: [LandingSurface], surfaceTop: (Int, Int) -> Float?,
                              pointer: SIMD2<Double>?, pointerVelocity: SIMD2<Double>, floorY: Double,
                              collect: (Int, Int, Int) -> Float) {
        guard dt > 0, !balls.isEmpty else { return }
        if let id = heldID, !balls.contains(where: { $0.id == id }) { heldID = nil }
        let byID = Dictionary(surfaces.map { ($0.id, $0) }, uniquingKeysWith: { first, _ in first })

        // Bottom balls first, then the ones resting on them, so a stack moves together.
        let order = balls.indices.sorted { depth(of: balls[$0]) < depth(of: balls[$1]) }
        for index in order {
            var ball = balls[index]
            switch ball.support {
            case .surface(let id)?:
                guard let surface = byID[id] else { ball.support = nil; break }
                // A dragged window carries the ball with it; the snow under it moves the same way.
                if let last = ball.surfaceMinX { ball.position.x += surface.minX - last }
                ball.surfaceMinX = surface.minX
                // The pointer only moves a ball by picking it up: passing over it leaves it be.
                let oldX = ball.position.x
                ball.velocity.x *= exp(-SnowballSystem.friction * dt)
                if abs(ball.velocity.x) < 2 { ball.velocity.x = 0 }
                ball.position.x += ball.velocity.x * dt
                ball.roll -= (ball.position.x - oldX) / ball.radius

                guard let cell = surface.cell(at: ball.position.x) else {
                    // Rolled off the edge.
                    ball.support = nil
                    ball.velocity.y = 0
                    ball.fromWindow = SnowballSystem.isWindow(id)
                    break
                }
                // Pick up snow from the cells rolled over.
                if ball.position.x != oldX, let from = surface.cell(at: oldX) {
                    let lower = min(from, cell), upper = max(from, cell) + 1
                    let area = Double(collect(id, lower, upper))
                    if area > 0 {
                        ball.radius = min(SnowballSystem.maxRadius, (ball.radius * ball.radius + area / .pi).squareRoot())
                    }
                }
                let height = Double(surfaceTop(id, cell) ?? 0)
                ball.position.y = surface.y + height * 0.6 + ball.radius * 0.94

            case .ball(let baseID)?:
                // A stack moves together, carried or falling.
                guard let base = balls.first(where: { $0.id == baseID }) else {
                    ball.support = nil
                    break
                }
                ball.position = SIMD2(base.position.x, base.top + ball.radius * 0.86)
                ball.velocity = base.velocity
                ball.roll = base.roll * 0.15

            case .held?:
                guard let pointer else { break }
                carry(&ball, to: pointer - grabOffset, dt: dt, surfaces: surfaces, surfaceTop: surfaceTop, collect: collect)

            case .fox?:
                // He has to keep holding it: a ball he lets go of without a kick drops.
                let age = (cradleAge[ball.id] ?? 0) + 1
                cradleAge[ball.id] = age
                if age > 3 {
                    ball.support = nil
                    ball.velocity = .zero
                    cradleAge[ball.id] = nil
                }

            case nil:
                break
            }

            if ball.support == nil {
                let previousBottom = ball.bottom
                ball.velocity.y = max(-SnowballSystem.maxFallSpeed, ball.velocity.y - SnowballSystem.gravity * dt)
                ball.velocity.x *= exp(-0.4 * dt)
                ball.position += ball.velocity * dt
                ball.roll -= ball.velocity.x * dt / ball.radius
                land(&ball, index: index, previousBottom: previousBottom, surfaces: surfaces, surfaceTop: surfaceTop)
            }
            balls[index] = ball
        }

        separateNeighbours()
        breakFallen()
        balls.removeAll { $0.position.y < floorY - $0.radius }
    }

    /// Window tops have ids from 0 up; the bottoms of the screens and the Dock are below 0.
    public static func isWindow(_ surface: Int) -> Bool { surface >= 0 }

    /// The balls that broke since the last call (fallen from a window and landed), once each: the app
    /// bursts each into snow where it lies.
    public mutating func takeBroken() -> [Snowball] {
        defer { broken.removeAll() }
        return broken
    }

    /// Breaks a ball and everything stacked on it (a snowman hit three times, say): they are taken away
    /// and returned, to be burst into snow. A carried ball is left alone.
    @discardableResult
    public mutating func breakStack(from id: Int) -> [Snowball] {
        guard id != heldID, balls.contains(where: { $0.id == id }) else { return [] }
        let gone = balls.filter { $0.id == id || rests($0, on: id) }
        let ids = Set(gone.map(\.id))
        balls.removeAll { ids.contains($0.id) }
        return gone
    }

    /// A ball that came off a window and has landed breaks, with whatever is stacked on it.
    private mutating func breakFallen() {
        for ball in balls where ball.fromWindow {
            guard case .surface? = ball.support else { continue }
            broken += breakStack(from: ball.id)
        }
    }

    /// The plough's blade swept the ground from `fromX` to `toX` (moving `direction`, +1 or -1). Balls
    /// lying on a ground surface whose leading side it reached are taken away and returned; balls
    /// stacked on them topple forward, the higher the further, so a snowman comes apart and its
    /// pieces are ploughed in turn when they land ahead of the blade. A carried ball is left alone.
    public mutating func plough(fromX: Double, toX: Double, direction: Double,
                                isGround: (Int) -> Bool) -> [Snowball] {
        let low = min(fromX, toX), high = max(fromX, toX)
        let hit = balls.filter { ball in
            guard case .surface(let id)? = ball.support, isGround(id) else { return false }
            let leading = ball.position.x - ball.radius * direction
            return leading >= low - ball.radius && leading <= high
        }
        guard !hit.isEmpty else { return [] }
        let hitIDs = Set(hit.map(\.id))
        // Everything stacked on them, found before any support changes.
        let stacked = Set(balls.filter { ball in
            !hitIDs.contains(ball.id) && ball.support != .held && hitIDs.contains(where: { rests(ball, on: $0) })
        }.map(\.id))
        for index in balls.indices where stacked.contains(balls[index].id) {
            let height = max(0, balls[index].position.y - (hit.map(\.position.y).min() ?? 0))
            balls[index].support = nil
            // Faster than the plough, so the pieces land ahead of the blade and are ploughed in turn.
            balls[index].velocity = SIMD2(direction * (230 + height * 1.2), 170 + height * 0.6)
        }
        balls.removeAll { hitIDs.contains($0.id) }
        return hit
    }

    /// Smaller than this, a melting ball is gone.
    public static let meltedRadius: Double = 3

    /// Balls near a fire melt. Each loses up to `rate` points of radius a second, less the further it
    /// is from the fire (`fire` is its middle, `halfWidth` half its width), and none beyond `reach`
    /// of its edge. A snowman melts from the top: its head, the smallest ball, goes first, and the
    /// balls above one that melts away drop onto what is below. A carried ball is left alone.
    /// Returns the balls that melted away.
    @discardableResult
    public mutating func melt(near fire: SIMD2<Double>, halfWidth: Double, reach: Double, rate: Double,
                              dt: Double) -> [Snowball] {
        guard dt > 0, rate > 0, reach > 0 else { return [] }
        var gone: [Snowball] = []
        for index in balls.indices where balls[index].support != .held {
            let d = balls[index].position - fire
            let distance = max(0, (d.x * d.x + d.y * d.y).squareRoot() - balls[index].radius - halfWidth)
            let warmth = 1 - distance / reach
            guard warmth > 0 else { continue }
            balls[index].radius -= rate * warmth * dt
            if balls[index].radius < SnowballSystem.meltedRadius { gone.append(balls[index]) }
        }
        guard !gone.isEmpty else { return [] }
        let goneIDs = Set(gone.map(\.id))
        for index in balls.indices {
            if case .ball(let base)? = balls[index].support, goneIDs.contains(base) {
                balls[index].support = nil
                balls[index].velocity = .zero
            }
        }
        balls.removeAll { goneIDs.contains($0.id) }
        return gone
    }

    /// A ball the fox can play with: lying on an edge, not carried, with nothing stacked on it.
    public func isLoose(_ id: Int) -> Bool {
        guard let ball = balls.first(where: { $0.id == id }), id != heldID else { return false }
        if case .ball? = ball.support { return false }
        if case .held? = ball.support { return false }
        return !balls.contains { $0.support == .ball(id) }
    }

    /// The fox's paw hits a ball: it rolls off at `velocity.x` and, if `velocity.y` is above 0, hops.
    /// A zero velocity stops it (a paw on it). A ball in his paws flies off at `velocity`. Snowmen and carried balls are left alone.
    public mutating func bat(id: Int, velocity: SIMD2<Double>) {
        guard isLoose(id), let index = balls.firstIndex(where: { $0.id == id }) else { return }
        balls[index].velocity.x = velocity.x
        if case .fox? = balls[index].support {
            // Kicked out of his paws.
            balls[index].support = nil
            balls[index].velocity.y = velocity.y
            cradleAge[id] = nil
        } else if velocity.y > 0, case .surface? = balls[index].support {
            balls[index].support = nil
            balls[index].velocity.y = velocity.y
        }
    }

    /// The fox on his back holds a ball in his paws, its middle at `at`: it stays there, still, until
    /// he kicks it off (`bat`) or stops holding it (then it falls a few steps later). Only a loose ball,
    /// not one carried by the pointer or part of a snowman.
    public mutating func cradle(id: Int, at point: SIMD2<Double>) {
        guard isLoose(id), let index = balls.firstIndex(where: { $0.id == id }) else { return }
        let old = balls[index].position
        balls[index].support = .fox
        balls[index].velocity = .zero
        balls[index].roll -= (point.x - old.x) / max(balls[index].radius, 1)
        balls[index].position = point
        cradleAge[id] = 0
    }

    /// The fox's nose pushes a ball along an edge: its middle is kept at least at `x` (ahead of him,
    /// the way `speed` goes) and it rolls at his speed, picking up snow as it goes.
    public mutating func shove(id: Int, toX x: Double, speed: Double) {
        guard isLoose(id), let index = balls.firstIndex(where: { $0.id == id }),
              case .surface? = balls[index].support else { return }
        if (x - balls[index].position.x) * (speed == 0 ? 1 : speed) > 0 { balls[index].position.x = x }
        balls[index].velocity.x = speed
    }

    /// A shaken window throws off the balls on it (and the stacks on them), as it does its snow: a
    /// little of the window's sideways speed and a short hop, then they fall onto whatever is below.
    public mutating func knockOff(surface id: Int, windowVelocity: SIMD2<Double>) {
        for index in balls.indices where balls[index].support == .surface(id) {
            balls[index].support = nil
            balls[index].velocity = SIMD2(min(max(windowVelocity.x * 0.15, -160), 160), 140)
            balls[index].fromWindow = SnowballSystem.isWindow(id)
        }
    }

    /// Follows the pointer. Pressed into the snow on the floor, it rolls along it and picks it up.
    private func carry(_ ball: inout Snowball, to target: SIMD2<Double>, dt: Double, surfaces: [LandingSurface],
                       surfaceTop: (Int, Int) -> Float?, collect: (Int, Int, Int) -> Float) {
        let old = ball.position
        var next = old + (target - old) * min(1, dt * SnowballSystem.carryFollow)
        if let floor = SnowballSystem.floorSurface(at: next.x, surfaces: surfaces), let cell = floor.cell(at: next.x) {
            let snowTop = floor.y + Double(surfaceTop(floor.id, cell) ?? 0) * 0.6
            if next.y <= snowTop + ball.radius * 0.94 + 0.5 {
                if next.x != old.x, let from = floor.cell(at: old.x) {
                    let area = Double(collect(floor.id, min(from, cell), max(from, cell) + 1))
                    if area > 0 {
                        ball.radius = min(SnowballSystem.maxRadius, (ball.radius * ball.radius + area / .pi).squareRoot())
                    }
                    ball.roll -= (next.x - old.x) / ball.radius
                }
                next.y = snowTop + ball.radius * 0.94
            }
        }
        let moved = (next - old) / dt
        ball.velocity = ball.velocity * 0.4 + moved * 0.6
        ball.position = next
    }

    /// True if `ball` sits on the ball `id`, directly or higher up its stack.
    private func rests(_ ball: Snowball, on id: Int) -> Bool {
        var current = ball
        var steps = 0
        while case .ball(let baseID)? = current.support, steps < SnowballSystem.maxBalls {
            if baseID == id { return true }
            guard let base = balls.first(where: { $0.id == baseID }) else { return false }
            current = base
            steps += 1
        }
        return false
    }

    /// How many balls the stack from this one up has, itself included.
    private func stackHeight(of ball: Snowball) -> Int {
        var height = 1
        var current = ball.id
        while let above = balls.first(where: { $0.support == .ball(current) }), height < SnowballSystem.maxBalls {
            height += 1
            current = above.id
        }
        return height
    }

    /// 0 for a ball on a surface or falling, 1 on another ball, 2 on top of that.
    private func depth(of ball: Snowball) -> Int {
        var depth = 0
        var current = ball
        while case .ball(let id)? = current.support, let base = balls.first(where: { $0.id == id }), depth < 4 {
            depth += 1
            current = base
        }
        return depth
    }

    private mutating func land(_ ball: inout Snowball, index: Int, previousBottom: Double,
                               surfaces: [LandingSurface], surfaceTop: (Int, Int) -> Float?) {
        guard ball.velocity.y <= 0 else { return }
        var best: (y: Double, support: Snowball.Support, x: Double?)?
        for surface in surfaces {
            guard let cell = surface.cell(at: ball.position.x) else { continue }
            let top = surface.y + Double(surfaceTop(surface.id, cell) ?? 0) * 0.6
            if previousBottom >= top - 1, ball.bottom <= top, best.map({ top > $0.y }) ?? true {
                best = (top, .surface(surface.id), nil)
            }
        }
        let carried = stackHeight(of: ball)
        for other in balls where other.id != ball.id && other.support != nil && !rests(other, on: ball.id) {
            let dx = ball.position.x - other.position.x
            guard abs(dx) < other.radius * SnowballSystem.stackTolerance, ball.radius <= other.radius * SnowballSystem.maxStackRatio,
                  depth(of: other) + 1 + carried <= SnowballSystem.maxStack else { continue }
            let top = other.top - ball.radius * 0.14
            // Nothing else may already sit on it.
            guard !balls.contains(where: { $0.support == .ball(other.id) }) else { continue }
            if previousBottom >= top - 1, ball.bottom <= top, best.map({ top > $0.y }) ?? true {
                best = (top, .ball(other.id), other.position.x)
            }
        }
        guard let best else { return }
        if case .ball = best.support { ball.fromWindow = false }
        ball.support = best.support
        ball.position.y = best.y + ball.radius * 0.94
        if let x = best.x { ball.position.x = x }
        ball.velocity.y = 0
    }

    /// Balls rolling on the same surface bump instead of passing through each other.
    private mutating func separateNeighbours() {
        guard balls.count > 1 else { return }
        for i in balls.indices {
            guard case .surface(let a)? = balls[i].support else { continue }
            for j in balls.indices where j > i {
                guard case .surface(let b)? = balls[j].support, a == b else { continue }
                let dx = balls[j].position.x - balls[i].position.x
                let minimum = balls[i].radius + balls[j].radius
                guard abs(dx) < minimum else { continue }
                let push = (minimum - abs(dx)) / 2 * (dx >= 0 ? 1 : -1)
                balls[i].position.x -= push
                balls[j].position.x += push
                let vi = balls[i].velocity.x, vj = balls[j].velocity.x
                balls[i].velocity.x = vj * 0.8
                balls[j].velocity.x = vi * 0.8
            }
        }
    }
}

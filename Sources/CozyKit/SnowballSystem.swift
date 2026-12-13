import Foundation

/// A ball of snow that the pointer rolls along window tops and the ground. It picks up snow as it
/// rolls, falls off edges, lands on whatever is below (including another ball) and stacks.
/// Global coordinates, y up, points. `position` is the centre.
public struct Snowball: Equatable {
    public enum Support: Equatable {
        case surface(Int)
        case ball(Int)
    }

    public var id: Int
    public var position: SIMD2<Double>
    public var radius: Double
    public var velocity: SIMD2<Double>
    /// Rolling angle, radians; turns the surface texture.
    public var roll: Double
    public var support: Support?
    public var seed: Float

    public init(id: Int, position: SIMD2<Double>, radius: Double, seed: Float) {
        self.id = id
        self.position = position
        self.radius = radius
        self.velocity = .zero
        self.roll = 0
        self.support = nil
        self.seed = seed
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

    public private(set) var balls: [Snowball] = []
    private var nextID = 1

    public init() {}

    public var isEmpty: Bool { balls.isEmpty }

    @discardableResult
    public mutating func add(at position: SIMD2<Double>, radius: Double, seed: Float) -> Int {
        if balls.count >= SnowballSystem.maxBalls { balls.removeFirst() }
        let id = nextID
        nextID += 1
        balls.append(Snowball(id: id, position: position, radius: radius, seed: seed))
        return id
    }

    public mutating func removeAll() { balls.removeAll() }

    /// Stacks of three (bottom, middle, top ball ids) that make a snowman.
    public var snowmen: [[Int]] {
        var result: [[Int]] = []
        for bottom in balls {
            guard case .surface = bottom.support else { continue }
            guard let middle = balls.first(where: { $0.support == .ball(bottom.id) }),
                  let top = balls.first(where: { $0.support == .ball(middle.id) }) else { continue }
            result.append([bottom.id, middle.id, top.id])
        }
        return result
    }

    /// Advances every ball by `dt`.
    /// - surfaces: window tops, the Dock and the ground, as for falling clumps.
    /// - surfaceTop: snow height on a surface's cell.
    /// - pointer, pointerVelocity: where the mouse is and how fast it moves; a ball it runs into rolls.
    /// - collect: removes snow from cells `from..<to` of a surface and returns the area taken (square points).
    public mutating func step(dt: Double, surfaces: [LandingSurface], surfaceTop: (Int, Int) -> Float?,
                              pointer: SIMD2<Double>?, pointerVelocity: SIMD2<Double>, floorY: Double,
                              collect: (Int, Int, Int) -> Float) {
        guard dt > 0, !balls.isEmpty else { return }
        let byID = Dictionary(surfaces.map { ($0.id, $0) }, uniquingKeysWith: { first, _ in first })

        // Bottom balls first, then the ones resting on them, so a stack moves together.
        let order = balls.indices.sorted { depth(of: balls[$0]) < depth(of: balls[$1]) }
        for index in order {
            var ball = balls[index]
            switch ball.support {
            case .surface(let id)?:
                guard let surface = byID[id] else { ball.support = nil; break }
                // The pointer pushes a ball it runs into from the side.
                if let pointer, abs(pointerVelocity.x) > 30 {
                    let d = ball.position - pointer
                    let reach = ball.radius + 6
                    if d.x * d.x + d.y * d.y < reach * reach, d.x * pointerVelocity.x > -ball.radius * 0.3 * abs(pointerVelocity.x) {
                        let push = pointerVelocity.x * 0.9
                        if abs(push) > abs(ball.velocity.x) || push * ball.velocity.x < 0 { ball.velocity.x = push }
                    }
                }
                let oldX = ball.position.x
                ball.velocity.x *= exp(-SnowballSystem.friction * dt)
                if abs(ball.velocity.x) < 2 { ball.velocity.x = 0 }
                ball.position.x += ball.velocity.x * dt
                ball.roll -= (ball.position.x - oldX) / ball.radius

                guard let cell = surface.cell(at: ball.position.x) else {
                    // Rolled off the edge.
                    ball.support = nil
                    ball.velocity.y = 0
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
                guard let base = balls.first(where: { $0.id == baseID }), base.support != nil else {
                    ball.support = nil
                    break
                }
                ball.position = SIMD2(base.position.x, base.top + ball.radius * 0.86)
                ball.velocity = base.velocity
                ball.roll = base.roll * 0.15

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
        balls.removeAll { $0.position.y < floorY - $0.radius }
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
        for other in balls where other.id != ball.id && other.support != nil {
            let dx = ball.position.x - other.position.x
            guard abs(dx) < other.radius * SnowballSystem.stackTolerance, ball.radius <= other.radius * 1.1 else { continue }
            let top = other.top - ball.radius * 0.14
            // Nothing else may already sit on it.
            guard !balls.contains(where: { $0.support == .ball(other.id) }) else { continue }
            if previousBottom >= top - 1, ball.bottom <= top, best.map({ top > $0.y }) ?? true {
                best = (top, .ball(other.id), other.position.x)
            }
        }
        guard let best else { return }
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

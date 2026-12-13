import CozyKit
import Metal

/// Sprites for one frame, grouped into runs that share a texture so each run is one draw call.
/// Order is kept: later sprites draw on top.
final class SpriteBatch {
    struct Run {
        var texture: MTLTexture?
        var start: Int
        var count: Int
    }

    private(set) var instances: [SpriteInstance] = []
    private(set) var runs: [Run] = []

    var isEmpty: Bool { instances.isEmpty }

    func reset() {
        instances.removeAll(keepingCapacity: true)
        runs.removeAll(keepingCapacity: true)
    }

    /// `texture` nil means the sprite's mode reads no texture.
    func add(_ sprite: SpriteInstance, texture: MTLTexture? = nil) {
        if var last = runs.last, last.texture === texture {
            last.count += 1
            runs[runs.count - 1] = last
        } else {
            runs.append(Run(texture: texture, start: instances.count, count: 1))
        }
        instances.append(sprite)
    }
}

import CozyKit
import Foundation

/// Sizes and anchors of the yeti, the raccoon, the tree and the ornament pictures, from
/// `raid_sprites.json` (made by docs/prototypes/raid-src/make_app_assets.py). The anchor is a
/// fraction of the picture, x from the left and y from the bottom: the middle of the feet for the
/// characters, the base for the tree, the top of the hanging loop for an ornament.
enum RaidArt {
    struct Picture {
        var size: SIMD2<Double>
        var anchor: SIMD2<Double>
    }

    static let pictures: [String: Picture] = {
        guard let url = TextureLibrary.resourceURL("raid_sprites", ext: "json"),
              let data = try? Data(contentsOf: url),
              let entries = try? JSONSerialization.jsonObject(with: data) as? [String: [String: [Double]]] else { return [:] }
        var out: [String: Picture] = [:]
        for (name, entry) in entries {
            guard let size = entry["size"], size.count == 2, let anchor = entry["anchor"], anchor.count == 2 else { continue }
            out[name] = Picture(size: SIMD2(size[0], size[1]), anchor: SIMD2(anchor[0], anchor[1]))
        }
        return out
    }()

    static func picture(_ name: String) -> Picture {
        pictures[name] ?? Picture(size: SIMD2(100, 100), anchor: SIMD2(0.5, 0))
    }

    /// Ornaments are drawn at this many points per picture pixel (on a 170-point tree).
    static let ornamentScale = 0.3
}

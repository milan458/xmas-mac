import AppKit
import CoreGraphics
import ImageIO
import Metal

/// Loads the finished pictures bundled with the app (and art drawn with Core Graphics) into
/// premultiplied BGRA Metal textures with mipmaps. Textures are cached by name.
final class TextureLibrary {
    private let device: MTLDevice
    private let queue: MTLCommandQueue?
    private var cache: [String: MTLTexture] = [:]
    private var missing: Set<String> = []

    init(device: MTLDevice) {
        self.device = device
        self.queue = device.makeCommandQueue()
    }

    /// The folder of toy pictures. In the .app it sits in Contents/Resources/Toys (copied by
    /// scripts/bundle.sh); when run from `swift run` it is inside the SwiftPM resource bundle.
    static func resourceURL(_ name: String, ext: String) -> URL? {
        if let url = Bundle.main.url(forResource: name, withExtension: ext, subdirectory: "Toys") { return url }
        let executableDir = Bundle.main.executableURL?.deletingLastPathComponent()
        let candidates = [
            executableDir?.appendingPathComponent("CozyApp_CozyApp.bundle"),
            Bundle.main.resourceURL?.appendingPathComponent("CozyApp_CozyApp.bundle"),
        ]
        for case let bundleURL? in candidates {
            if let bundle = Bundle(url: bundleURL),
               let url = bundle.url(forResource: name, withExtension: ext, subdirectory: "Toys") ?? bundle.url(forResource: name, withExtension: ext) {
                return url
            }
        }
        return nil
    }

    /// A bundled PNG, or nil if it is not there.
    func texture(named name: String) -> MTLTexture? {
        if let cached = cache[name] { return cached }
        if missing.contains(name) { return nil }
        guard let url = Self.resourceURL(name, ext: "png"),
              let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let image = CGImageSourceCreateImageAtIndex(source, 0, nil),
              let texture = makeTexture(width: image.width, height: image.height, draw: { context, rect in
                  context.draw(image, in: rect)
              }) else {
            NSLog("SkyDrift: missing toy picture \(name).png")
            missing.insert(name)
            return nil
        }
        cache[name] = texture
        return texture
    }

    /// Art drawn in code with Core Graphics, in a context whose origin is the bottom left.
    func texture(drawn name: String, width: Int, height: Int, draw: (CGContext, CGRect) -> Void) -> MTLTexture? {
        if let cached = cache[name] { return cached }
        guard let texture = makeTexture(width: width, height: height, draw: draw) else { return nil }
        cache[name] = texture
        return texture
    }

    /// A single-channel texture, used for the frost scrape mask.
    func makeMask(width: Int, height: Int) -> MTLTexture? {
        let descriptor = MTLTextureDescriptor.texture2DDescriptor(pixelFormat: .r8Unorm, width: width, height: height, mipmapped: false)
        descriptor.usage = .shaderRead
        descriptor.storageMode = .shared
        return device.makeTexture(descriptor: descriptor)
    }

    /// One white pixel, bound when a sprite mode reads no texture.
    lazy var white: MTLTexture? = texture(drawn: "_white", width: 4, height: 4) { context, rect in
        context.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 1))
        context.fill(rect)
    }

    private func makeTexture(width: Int, height: Int, draw: (CGContext, CGRect) -> Void) -> MTLTexture? {
        guard width > 0, height > 0 else { return nil }
        let bytesPerRow = width * 4
        var pixels = [UInt8](repeating: 0, count: bytesPerRow * height)
        let drew: Bool = pixels.withUnsafeMutableBytes { raw in
            guard let context = CGContext(data: raw.baseAddress, width: width, height: height, bitsPerComponent: 8,
                                          bytesPerRow: bytesPerRow, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                          bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
            else { return false }
            context.interpolationQuality = .high
            draw(context, CGRect(x: 0, y: 0, width: width, height: height))
            return true
        }
        guard drew else { return nil }
        let descriptor = MTLTextureDescriptor.texture2DDescriptor(pixelFormat: .bgra8Unorm, width: width, height: height, mipmapped: true)
        descriptor.usage = .shaderRead
        guard let texture = device.makeTexture(descriptor: descriptor) else { return nil }
        // CGContext rows run top to bottom in memory, which matches Metal's texture origin.
        pixels.withUnsafeBytes { raw in
            texture.replace(region: MTLRegionMake2D(0, 0, width, height), mipmapLevel: 0,
                            withBytes: raw.baseAddress!, bytesPerRow: bytesPerRow)
        }
        if texture.mipmapLevelCount > 1, let buffer = queue?.makeCommandBuffer(), let blit = buffer.makeBlitCommandEncoder() {
            blit.generateMipmaps(for: texture)
            blit.endEncoding()
            buffer.commit()
            buffer.waitUntilCompleted()
        }
        return texture
    }
}

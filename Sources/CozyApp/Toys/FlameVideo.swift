import AVFoundation
import CoreVideo
import Metal

/// Plays the bundled flame loop (docs/assets.md) and hands its current frame to Metal. The clip is
/// flame on black, drawn with a luma key, so it needs no alpha channel. The loop is cut so the last
/// frame runs into the first; we seek back to the start at the end.
final class FlameVideo {
    private let player: AVPlayer
    private let output: AVPlayerItemVideoOutput
    private var cache: CVMetalTextureCache?
    /// Core Video textures stay alive while the GPU may still read them.
    private var held: [CVMetalTexture] = []
    private var current: MTLTexture?
    private var endObserver: NSObjectProtocol?
    private var playing = false

    init?(device: MTLDevice) {
        guard let url = TextureLibrary.resourceURL("campfire_flame", ext: "mp4") else {
            NSLog("SkyDrift: flame clip missing, using the drawn flame")
            return nil
        }
        let item = AVPlayerItem(url: url)
        let attributes: [String: Any] = [
            kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA,
            kCVPixelBufferMetalCompatibilityKey as String: true,
        ]
        output = AVPlayerItemVideoOutput(pixelBufferAttributes: attributes)
        item.add(output)
        player = AVPlayer(playerItem: item)
        player.isMuted = true
        player.actionAtItemEnd = .none
        player.preventsDisplaySleepDuringVideoPlayback = false
        CVMetalTextureCacheCreate(kCFAllocatorDefault, nil, device, nil, &cache)
        guard cache != nil else { return nil }

        endObserver = NotificationCenter.default.addObserver(
            forName: .AVPlayerItemDidPlayToEndTime, object: item, queue: .main
        ) { [weak self] _ in
            guard let self else { return }
            self.player.seek(to: .zero, toleranceBefore: .zero, toleranceAfter: .zero)
            if self.playing { self.player.play() }
        }
    }

    deinit {
        if let endObserver { NotificationCenter.default.removeObserver(endObserver) }
        player.pause()
    }

    func play() {
        guard !playing else { return }
        playing = true
        player.play()
    }

    func pause() {
        guard playing else { return }
        playing = false
        player.pause()
    }

    /// The frame to show at `hostTime` (CACurrentMediaTime), or the last one if none is new.
    func texture(hostTime: CFTimeInterval) -> MTLTexture? {
        let itemTime = output.itemTime(forHostTime: hostTime)
        guard output.hasNewPixelBuffer(forItemTime: itemTime),
              let pixelBuffer = output.copyPixelBuffer(forItemTime: itemTime, itemTimeForDisplay: nil),
              let cache else { return current }
        var cvTexture: CVMetalTexture?
        let width = CVPixelBufferGetWidth(pixelBuffer)
        let height = CVPixelBufferGetHeight(pixelBuffer)
        CVMetalTextureCacheCreateTextureFromImage(kCFAllocatorDefault, cache, pixelBuffer, nil,
                                                  .bgra8Unorm, width, height, 0, &cvTexture)
        if let cvTexture, let texture = CVMetalTextureGetTexture(cvTexture) {
            held.append(cvTexture)
            if held.count > 4 { held.removeFirst() }
            current = texture
        }
        return current
    }
}

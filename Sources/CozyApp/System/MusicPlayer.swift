import AVFoundation
import CozyKit

/// Christmas carols on a music box, one after another in a shuffled order. Each tune is rendered
/// in code (`MusicBox`) on a background queue just before it plays and dropped once it has played,
/// so only one tune is ever held in memory. Output only: no microphone permission.
final class MusicPlayer {
    static let shared = MusicPlayer()

    private var engine: AVAudioEngine?
    private var player: AVAudioPlayerNode?
    private let format = AVAudioFormat(standardFormatWithSampleRate: 44_100, channels: 2)
    private let renderQueue = DispatchQueue(label: "app.skydriftmac.skydrift.music", qos: .utility)
    private var order: [Int] = []
    private var position = 0
    /// Bumped on every start and stop, so a tune that finishes rendering late is not played.
    private var generation = 0
    private var configObserver: NSObjectProtocol?

    private(set) var isPlaying = false
    /// The tune playing now, for the panel's tooltip.
    private(set) var nowPlaying: String?

    var volume: Float = 0.5 {
        didSet { engine?.mainMixerNode.outputVolume = volume * 0.7 }
    }

    func setPlaying(_ on: Bool) {
        if on { start() } else { stop() }
    }

    private func start() {
        guard !isPlaying, let format else { return }
        let engine = AVAudioEngine()
        let player = AVAudioPlayerNode()
        let reverb = AVAudioUnitReverb()
        reverb.loadFactoryPreset(.mediumHall)
        reverb.wetDryMix = 26
        engine.attach(player)
        engine.attach(reverb)
        engine.connect(player, to: reverb, format: format)
        engine.connect(reverb, to: engine.mainMixerNode, format: format)
        engine.mainMixerNode.outputVolume = volume * 0.7
        do {
            try engine.start()
        } catch {
            NSLog("SkyDrift: music could not start: \(error)")
            return
        }
        player.play()
        self.engine = engine
        self.player = player
        isPlaying = true
        generation += 1
        if order.isEmpty || position >= order.count {
            order = Array(Jingle.all.indices).shuffled()
            position = 0
        }
        // Headphones in or out stop the engine; carry on with the next tune on the new output.
        configObserver = NotificationCenter.default.addObserver(forName: .AVAudioEngineConfigurationChange,
                                                                object: engine, queue: .main) { [weak self] _ in
            guard let self, self.isPlaying else { return }
            self.stop()
            self.start()
        }
        playNext(generation: generation)
    }

    private func stop() {
        guard isPlaying else { return }
        isPlaying = false
        generation += 1
        nowPlaying = nil
        if let configObserver { NotificationCenter.default.removeObserver(configObserver) }
        configObserver = nil
        player?.stop()
        engine?.stop()
        player = nil
        engine = nil
    }

    private func playNext(generation: Int) {
        guard isPlaying, generation == self.generation, let format else { return }
        if position >= order.count {
            // A new shuffle that does not start with the tune that just ended.
            let last = order.last
            order = Array(Jingle.all.indices).shuffled()
            if order.first == last, order.count > 1 { order.swapAt(0, 1) }
            position = 0
        }
        let jingle = Jingle.all[order[position]]
        position += 1
        renderQueue.async { [weak self] in
            let audio = MusicBox.render(jingle, sampleRate: format.sampleRate)
            guard let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: AVAudioFrameCount(audio.left.count)),
                  let channels = buffer.floatChannelData else { return }
            buffer.frameLength = AVAudioFrameCount(audio.left.count)
            audio.left.withUnsafeBufferPointer { channels[0].update(from: $0.baseAddress!, count: audio.left.count) }
            audio.right.withUnsafeBufferPointer { channels[1].update(from: $0.baseAddress!, count: audio.right.count) }
            DispatchQueue.main.async {
                guard let self, self.isPlaying, generation == self.generation, let player = self.player else { return }
                self.nowPlaying = jingle.title
                // Short tunes play twice through.
                let times = jingle.seconds < 40 ? 2 : 1
                for time in 1...times {
                    if time < times {
                        player.scheduleBuffer(buffer, completionHandler: nil)
                    } else {
                        player.scheduleBuffer(buffer, at: nil, options: [], completionCallbackType: .dataPlayedBack) { _ in
                            DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) { [weak self] in
                                self?.playNext(generation: generation)
                            }
                        }
                    }
                }
            }
        }
    }
}

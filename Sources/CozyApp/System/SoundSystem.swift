import AVFoundation

/// Quiet ambient sound, made in code (no audio files): wind that rises with the storm and its
/// gusts, a soft hiss in rain, crackle while the campfire is out, and sleigh bells while Santa
/// flies. Off by default; the engine only runs while sound is on and something is playing.
/// Output only: the input node is never touched, so no microphone permission is asked for.
final class SoundSystem {
    static let shared = SoundSystem()

    /// What to play. Written on the main thread, read by the audio thread; plain floats are fine
    /// for levels that only need to be roughly current.
    final class Levels {
        var wind: Float = 0
        var gust: Float = 0
        var rain: Float = 0
        var fire: Float = 0
        var bells: Float = 0
        /// Counts thunderclaps; the synth starts a rumble each time it goes up.
        var thunderClaps: Int = 0
    }

    private let levels = Levels()
    private var engine: AVAudioEngine?
    private var source: AVAudioSourceNode?

    var volume: Float = 0.5 {
        didSet { engine?.mainMixerNode.outputVolume = volume }
    }

    /// Sets what should be heard. Starts or stops the engine as needed.
    func update(enabled: Bool, wind: Float, gust: Float, rain: Float, fire: Float, bells: Float) {
        levels.wind = enabled ? wind : 0
        levels.gust = enabled ? gust : 0
        levels.rain = enabled ? rain : 0
        levels.fire = enabled ? fire : 0
        levels.bells = enabled ? bells : 0
        let audible = enabled && (wind + rain + fire + bells) > 0.001
        if audible { start() } else { stop() }
    }

    /// One roll of thunder, if sound is playing (it plays with the rain of a storm).
    func thunder() {
        guard engine != nil else { return }
        levels.thunderClaps &+= 1
    }

    private func start() {
        guard engine == nil else { return }
        let engine = AVAudioEngine()
        let output = engine.outputNode.inputFormat(forBus: 0)
        let sampleRate = output.sampleRate > 0 ? output.sampleRate : 48_000
        guard let format = AVAudioFormat(standardFormatWithSampleRate: sampleRate, channels: 2) else { return }
        let synth = Synth(levels: levels, sampleRate: Float(sampleRate))
        let node = AVAudioSourceNode(format: format) { _, _, frameCount, audioBufferList -> OSStatus in
            synth.render(frames: Int(frameCount), buffers: UnsafeMutableAudioBufferListPointer(audioBufferList))
            return noErr
        }
        engine.attach(node)
        engine.connect(node, to: engine.mainMixerNode, format: format)
        engine.mainMixerNode.outputVolume = volume
        do {
            try engine.start()
            self.engine = engine
            self.source = node
        } catch {
            NSLog("SkyDrift: sound could not start: \(error)")
        }
    }

    private func stop() {
        guard let engine else { return }
        engine.stop()
        if let source { engine.detach(source) }
        self.engine = nil
        source = nil
    }
}

/// The sound generator. Runs on the audio thread; all state is its own.
private final class Synth {
    private let levels: SoundSystem.Levels
    private let sampleRate: Float
    private var seed: UInt32 = 0x1234_5678

    // Smoothed levels so changes never click.
    private var wind: Float = 0, rain: Float = 0, fire: Float = 0, bells: Float = 0, gust: Float = 0
    // Wind: brown noise through a lowpass whose cutoff breathes.
    private var brownL: Float = 0, brownR: Float = 0, lowL: Float = 0, lowR: Float = 0
    private var breath: Float = 0
    // Rain: white noise, softened.
    private var hissL: Float = 0, hissR: Float = 0
    // Fire: short noise bursts.
    private var crack: Float = 0, crackPan: Float = 0.5, rumble: Float = 0
    // Bells: a few struck partials.
    private var bellPhase: [Float] = [0, 0, 0, 0, 0, 0]
    private var bellFreq: [Float] = [0, 0, 0, 0, 0, 0]
    private var bellAmp: [Float] = [0, 0, 0, 0, 0, 0]
    private var untilBell: Float = 0
    // Thunder: deep brown noise under a long decaying envelope, with a sharp crack at the start.
    private var clapsHeard = 0
    private var boom: Float = 0, boomCrack: Float = 0, boomLow: Float = 0, boomLow2: Float = 0, boomBrown: Float = 0
    private lazy var boomDecay: Float = expf(-1 / (sampleRate * 1.6))
    private lazy var crackDecay: Float = expf(-1 / (sampleRate * 0.12))

    init(levels: SoundSystem.Levels, sampleRate: Float) {
        self.levels = levels
        self.sampleRate = sampleRate
    }

    private func noise() -> Float {
        seed = seed &* 1_664_525 &+ 1_013_904_223
        return Float(seed >> 8) / Float(1 << 24) * 2 - 1
    }

    func render(frames: Int, buffers: UnsafeMutableAudioBufferListPointer) {
        guard buffers.count >= 2,
              let left = buffers[0].mData?.assumingMemoryBound(to: Float.self),
              let right = buffers[1].mData?.assumingMemoryBound(to: Float.self) else {
            for buffer in buffers { if let data = buffer.mData { memset(data, 0, Int(buffer.mDataByteSize)) } }
            return
        }
        let smooth: Float = 1 / (sampleRate * 0.5)
        let dt = 1 / sampleRate
        let targetWind = levels.wind, targetGust = levels.gust, targetRain = levels.rain
        let targetFire = levels.fire, targetBells = levels.bells
        if levels.thunderClaps != clapsHeard {
            clapsHeard = levels.thunderClaps
            boom = 0.7 + 0.3 * abs(noise())
            boomCrack = 0.5 * boom
        }
        for i in 0..<frames {
            wind += (targetWind - wind) * smooth
            gust += (targetGust - gust) * smooth
            rain += (targetRain - rain) * smooth
            fire += (targetFire - fire) * smooth
            bells += (targetBells - bells) * smooth

            var l: Float = 0, r: Float = 0

            if wind > 0.0005 {
                breath += dt * 0.13
                if breath > 1 { breath -= 1 }
                brownL = (brownL + noise() * 0.02) * 0.998
                brownR = (brownR + noise() * 0.02) * 0.998
                let cutoff = 0.004 + 0.012 * (0.5 + 0.5 * sinf(breath * 2 * .pi)) + 0.03 * gust
                lowL += (brownL - lowL) * cutoff
                lowR += (brownR - lowR) * cutoff
                let level = wind * (1 + 1.5 * gust) * 9
                l += lowL * level
                r += lowR * level
            }
            if rain > 0.0005 {
                hissL += (noise() - hissL) * 0.35
                hissR += (noise() - hissR) * 0.35
                l += hissL * rain * 0.05
                r += hissR * rain * 0.05
            }
            if fire > 0.0005 {
                // About eight crackles a second, each a few milliseconds of noise.
                if noise() > 1 - 2 * 8 / sampleRate {
                    crack = 0.4 + 0.6 * abs(noise())
                    crackPan = 0.5 + 0.35 * noise()
                }
                crack *= 0.9965
                rumble += (noise() * 0.05 - rumble) * 0.01
                let c = noise() * crack * fire * 0.22 + rumble * fire * 0.6
                l += c * (1 - crackPan) * 2
                r += c * crackPan * 2
            }
            if bells > 0.0005 || bellAmp.contains(where: { $0 > 0.0001 }) {
                untilBell -= dt
                if untilBell <= 0, bells > 0.0005 {
                    untilBell = 0.12 + 0.18 * abs(noise())
                    let base: Float = 2300 + 900 * abs(noise())
                    let slot = abs(noise()) > 0.5 ? 0 : 3
                    bellFreq[slot] = base; bellFreq[slot + 1] = base * 2.76; bellFreq[slot + 2] = base * 5.4
                    bellAmp[slot] = 0.05 * bells; bellAmp[slot + 1] = 0.025 * bells; bellAmp[slot + 2] = 0.012 * bells
                }
                var b: Float = 0
                for k in 0..<6 where bellAmp[k] > 0.0001 {
                    bellPhase[k] += bellFreq[k] * dt
                    if bellPhase[k] > 1 { bellPhase[k] -= 1 }
                    b += sinf(bellPhase[k] * 2 * .pi) * bellAmp[k]
                    bellAmp[k] *= 0.99985
                }
                l += b
                r += b
            }

            if boom > 0.0005 {
                boomBrown = (boomBrown + noise() * 0.03) * 0.997
                boomLow += (boomBrown - boomLow) * 0.012
                boomLow2 += (boomLow - boomLow2) * 0.02
                // It swells for a moment before it rolls away.
                let roll = boom * (0.6 + 0.4 * sinf(Float(clapsHeard) + boom * 9))
                let t = boomLow2 * roll * 14 + noise() * boomCrack * 0.25
                l += t
                r += t * 0.9
                boom *= boomDecay
                boomCrack *= crackDecay
            }

            left[i] = max(-1, min(1, l))
            right[i] = max(-1, min(1, r))
        }
    }
}

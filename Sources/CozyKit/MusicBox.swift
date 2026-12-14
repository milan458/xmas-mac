import Foundation

/// Plays a `Jingle` on a music box: struck metal tines that ring and fade, a soft bass under them,
/// and sleigh bells for Jingle Bells. Rendered ahead of time into a stereo buffer (a minute of
/// tune takes a fraction of a second), so nothing runs on the audio thread but playback.
public enum MusicBox {
    public struct Audio {
        public var left: [Float]
        public var right: [Float]
        public let sampleRate: Double
        public var seconds: Double { Double(left.count) / sampleRate }
    }

    /// One partial of a voice: frequency ratio, level, and how long it rings relative to the note.
    private struct Partial {
        let ratio: Double
        let level: Double
        let ring: Double
    }

    /// A tine: the fundamental, a quiet octave, and a bright inharmonic "ting" that dies at once.
    private static let tine: [Partial] = [
        Partial(ratio: 1, level: 1, ring: 1),
        Partial(ratio: 1.0023, level: 0.35, ring: 0.9),
        Partial(ratio: 2, level: 0.14, ring: 0.5),
        Partial(ratio: 4.18, level: 0.07, ring: 0.12),
        Partial(ratio: 6.9, level: 0.025, ring: 0.05),
    ]
    /// The bass: round, with a second harmonic so small speakers can still place it.
    private static let bassVoice: [Partial] = [
        Partial(ratio: 1, level: 1, ring: 1),
        Partial(ratio: 2, level: 0.45, ring: 0.6),
        Partial(ratio: 3, level: 0.12, ring: 0.35),
    ]

    public static func frequency(_ pitch: Int) -> Double { 440 * pow(2, Double(pitch - 69) / 12) }

    public static func render(_ jingle: Jingle, sampleRate: Double = 44_100, seed: UInt64 = 0x5EED) -> Audio {
        var rng = SplitMix64(seed: seed)
        let secondsPerBeat = 60 / jingle.bpm
        let tail = 3.0
        let count = Int((jingle.seconds + tail) * sampleRate)
        var left = [Float](repeating: 0, count: count)
        var right = [Float](repeating: 0, count: count)

        for note in jingle.notes {
            // A hand winding the crank: a few milliseconds early or late, a little louder or softer.
            let jitter = Double.random(in: -0.006...0.006, using: &rng)
            let start = max(0, note.beat * secondsPerBeat + jitter)
            let accent = Double.random(in: 0.9...1.08, using: &rng)
            let f = frequency(note.pitch)
            switch note.voice {
            case .melody:
                // Low tines ring longer than high ones.
                let ring = min(2.6, 1.3 * pow(523.25 / f, 0.6))
                addVoice(tine, frequency: f, start: start, ring: ring, attack: 0.002, level: 0.2 * accent,
                         pan: 0.56, sampleRate: sampleRate, left: &left, right: &right)
            case .chord:
                addVoice(tine, frequency: f, start: start, ring: 0.55, attack: 0.003, level: 0.045 * accent,
                         pan: 0.38, sampleRate: sampleRate, left: &left, right: &right)
            case .bass:
                addVoice(bassVoice, frequency: f, start: start, ring: 0.75, attack: 0.008, level: 0.15 * accent,
                         pan: 0.47, sampleRate: sampleRate, left: &left, right: &right)
            }
        }

        if jingle.bells {
            // A shake on every beat, a lighter one between.
            var beat = 0.0
            while beat < jingle.lengthBeats {
                let start = beat * secondsPerBeat + Double.random(in: -0.004...0.004, using: &rng)
                let strong = beat.truncatingRemainder(dividingBy: 1) == 0
                addBells(start: max(0, start), level: strong ? 0.05 : 0.025, sampleRate: sampleRate,
                         rng: &rng, left: &left, right: &right)
                beat += 0.5
            }
        }

        // Keep the loudest moment well under full scale.
        let peak = max(left.map(abs).max() ?? 0, right.map(abs).max() ?? 0)
        if peak > 0.8 {
            let scale = 0.8 / peak
            for i in 0..<count {
                left[i] *= scale
                right[i] *= scale
            }
        }
        return Audio(left: left, right: right, sampleRate: sampleRate)
    }

    /// Adds one struck note. Each partial is a rotating phasor (no sin per sample) under an
    /// exponential decay.
    private static func addVoice(_ partials: [Partial], frequency f: Double, start: Double, ring: Double,
                                 attack: Double, level: Double, pan: Double, sampleRate: Double,
                                 left: inout [Float], right: inout [Float]) {
        let first = Int(start * sampleRate)
        guard first < left.count else { return }
        let gainL = Float(level * cos(pan * .pi / 2)) * 1.41
        let gainR = Float(level * sin(pan * .pi / 2)) * 1.41
        let attackSamples = max(1, attack * sampleRate)
        for partial in partials {
            let pf = f * partial.ratio
            guard pf < sampleRate * 0.45 else { continue }
            let tau = ring * partial.ring
            let length = min(left.count - first, Int(tau * 5 * sampleRate))
            guard length > 0 else { continue }
            let w = 2 * Double.pi * pf / sampleRate
            let rotC = cos(w), rotS = sin(w)
            let fade = exp(-1 / (tau * sampleRate))
            var c = 1.0, s = 0.0
            var envelope = partial.level
            for i in 0..<length {
                let rise = Double(i) < attackSamples ? Double(i) / attackSamples : 1
                let v = Float(s * envelope * rise)
                left[first + i] += v * gainL
                right[first + i] += v * gainR
                let nc = c * rotC - s * rotS
                s = s * rotC + c * rotS
                c = nc
                envelope *= fade
            }
        }
    }

    /// A sleigh bell shake: a burst of bright noise with a few high bell partials.
    private static func addBells(start: Double, level: Double, sampleRate: Double, rng: inout SplitMix64,
                                 left: inout [Float], right: inout [Float]) {
        let first = Int(start * sampleRate)
        let length = min(left.count - first, Int(0.18 * sampleRate))
        guard length > 0 else { return }
        let fade = exp(-1 / (0.045 * sampleRate))
        var envelope = level
        var previous = 0.0
        let pan = Double.random(in: 0.3...0.7, using: &rng)
        let tones = (0..<3).map { _ in Double.random(in: 5200...8400, using: &rng) }
        for i in 0..<length {
            let noise = Double.random(in: -1...1, using: &rng)
            // High-passed: only the sizzle, none of the thud.
            let hiss = noise - previous
            previous = noise
            let t = Double(i) / sampleRate
            var bell = 0.0
            for f in tones { bell += sin(2 * .pi * f * t) }
            let v = (hiss * 0.5 + bell * 0.25) * envelope
            left[first + i] += Float(v * (1 - pan) * 1.41)
            right[first + i] += Float(v * pan * 1.41)
            envelope *= fade
        }
    }
}

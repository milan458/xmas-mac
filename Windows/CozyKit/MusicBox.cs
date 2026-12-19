// Twin of Sources/CozyKit/MusicBox.swift
namespace CozyKit;

/// Plays a `Jingle` on a music box: struck metal tines that ring and fade, a soft bass under them,
/// and sleigh bells for Jingle Bells. Rendered ahead of time into a stereo buffer (a minute of
/// tune takes a fraction of a second), so nothing runs on the audio thread but playback.
public static class MusicBox
{
    /// The samples are arrays rather than lists: they are a fixed size, and the audio code wants them so.
    public struct Audio(float[] left, float[] right, double sampleRate)
    {
        public float[] left = left;
        public float[] right = right;
        public readonly double sampleRate = sampleRate;
        public readonly double seconds => left.Length / sampleRate;
    }

    /// One partial of a voice: frequency ratio, level, and how long it rings relative to the note.
    private readonly record struct Partial(double ratio, double level, double ring);

    /// A tine: the fundamental, a quiet octave, and a bright inharmonic "ting" that dies at once.
    private static readonly Partial[] tine =
    [
        new(ratio: 1, level: 1, ring: 1),
        new(ratio: 1.0023, level: 0.35, ring: 0.9),
        new(ratio: 2, level: 0.14, ring: 0.5),
        new(ratio: 4.18, level: 0.07, ring: 0.12),
        new(ratio: 6.9, level: 0.025, ring: 0.05),
    ];
    /// The bass: round, with a second harmonic so small speakers can still place it.
    private static readonly Partial[] bassVoice =
    [
        new(ratio: 1, level: 1, ring: 1),
        new(ratio: 2, level: 0.45, ring: 0.6),
        new(ratio: 3, level: 0.12, ring: 0.35),
    ];

    public static double frequency(int pitch) => 440 * Math.Pow(2, (double)(pitch - 69) / 12);

    public static Audio render(Jingle jingle, double sampleRate = 44_100, ulong seed = 0x5EED)
    {
        var rng = new SplitMix64(seed);
        var secondsPerBeat = 60 / jingle.bpm;
        var tail = 3.0;
        var count = (int)((jingle.seconds + tail) * sampleRate);
        var left = new float[count];
        var right = new float[count];

        foreach (var note in jingle.notes)
        {
            // A hand winding the crank: a few milliseconds early or late, a little louder or softer.
            var jitter = SwiftRandom.random(R.closed(-0.006, 0.006), ref rng);
            var start = Math.Max(0, note.beat * secondsPerBeat + jitter);
            var accent = SwiftRandom.random(R.closed(0.9, 1.08), ref rng);
            var f = frequency(note.pitch);
            switch (note.voice)
            {
                case Jingle.Voice.melody:
                    // Low tines ring longer than high ones.
                    var ring = Math.Min(2.6, 1.3 * Math.Pow(523.25 / f, 0.6));
                    addVoice(tine, f, start, ring, attack: 0.002, level: 0.2 * accent,
                             pan: 0.56, sampleRate, left, right);
                    break;
                case Jingle.Voice.chord:
                    addVoice(tine, f, start, ring: 0.55, attack: 0.003, level: 0.045 * accent,
                             pan: 0.38, sampleRate, left, right);
                    break;
                case Jingle.Voice.bass:
                    addVoice(bassVoice, f, start, ring: 0.75, attack: 0.008, level: 0.15 * accent,
                             pan: 0.47, sampleRate, left, right);
                    break;
            }
        }

        if (jingle.bells)
        {
            // A shake on every beat, a lighter one between.
            var beat = 0.0;
            var lengthBeats = jingle.lengthBeats;
            while (beat < lengthBeats)
            {
                var start = beat * secondsPerBeat + SwiftRandom.random(R.closed(-0.004, 0.004), ref rng);
                var strong = beat % 1 == 0;
                addBells(Math.Max(0, start), strong ? 0.05 : 0.025, sampleRate, ref rng, left, right);
                beat += 0.5;
            }
        }

        // Keep the loudest moment well under full scale.
        var peak = Math.Max(count > 0 ? left.Max(MathF.Abs) : 0, count > 0 ? right.Max(MathF.Abs) : 0);
        if (peak > 0.8f)
        {
            var scale = 0.8f / peak;
            for (var i = 0; i < count; i++)
            {
                left[i] *= scale;
                right[i] *= scale;
            }
        }
        return new Audio(left, right, sampleRate);
    }

    /// Adds one struck note. Each partial is a rotating phasor (no sin per sample) under an
    /// exponential decay.
    private static void addVoice(Partial[] partials, double frequency, double start, double ring,
                                 double attack, double level, double pan, double sampleRate,
                                 float[] left, float[] right)
    {
        var f = frequency;
        var first = (int)(start * sampleRate);
        if (!(first < left.Length)) return;
        var gainL = (float)(level * Math.Cos(pan * Math.PI / 2)) * 1.41f;
        var gainR = (float)(level * Math.Sin(pan * Math.PI / 2)) * 1.41f;
        var attackSamples = Math.Max(1, attack * sampleRate);
        foreach (var partial in partials)
        {
            var pf = f * partial.ratio;
            if (!(pf < sampleRate * 0.45)) continue;
            var tau = ring * partial.ring;
            var length = Math.Min(left.Length - first, (int)(tau * 5 * sampleRate));
            if (!(length > 0)) continue;
            var w = 2 * Math.PI * pf / sampleRate;
            double rotC = Math.Cos(w), rotS = Math.Sin(w);
            var fade = Math.Exp(-1 / (tau * sampleRate));
            double c = 1.0, s = 0.0;
            var envelope = partial.level;
            for (var i = 0; i < length; i++)
            {
                var rise = i < attackSamples ? i / attackSamples : 1;
                var v = (float)(s * envelope * rise);
                left[first + i] += v * gainL;
                right[first + i] += v * gainR;
                var nc = c * rotC - s * rotS;
                s = s * rotC + c * rotS;
                c = nc;
                envelope *= fade;
            }
        }
    }

    /// A sleigh bell shake: a burst of bright noise with a few high bell partials.
    private static void addBells(double start, double level, double sampleRate, ref SplitMix64 rng,
                                 float[] left, float[] right)
    {
        var first = (int)(start * sampleRate);
        var length = Math.Min(left.Length - first, (int)(0.18 * sampleRate));
        if (!(length > 0)) return;
        var fade = Math.Exp(-1 / (0.045 * sampleRate));
        var envelope = level;
        var previous = 0.0;
        var pan = SwiftRandom.random(R.closed(0.3, 0.7), ref rng);
        var tones = new double[3];
        for (var k = 0; k < 3; k++) tones[k] = SwiftRandom.random(R.closed(5200.0, 8400.0), ref rng);
        for (var i = 0; i < length; i++)
        {
            var noise = SwiftRandom.random(R.closed(-1.0, 1.0), ref rng);
            // High-passed: only the sizzle, none of the thud.
            var hiss = noise - previous;
            previous = noise;
            var t = i / sampleRate;
            var bell = 0.0;
            foreach (var f in tones) bell += Math.Sin(2 * Math.PI * f * t);
            var v = (hiss * 0.5 + bell * 0.25) * envelope;
            left[first + i] += (float)(v * (1 - pan) * 1.41);
            right[first + i] += (float)(v * pan * 1.41);
            envelope *= fade;
        }
    }
}

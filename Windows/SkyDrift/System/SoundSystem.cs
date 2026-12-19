using System.Runtime.InteropServices;
using CozyKit;
using Vortice.Multimedia;
using Vortice.XAudio2;

namespace SkyDrift;

/// Quiet ambient sound, made in code (no audio files): wind that rises with the storm and its
/// gusts, a soft hiss in rain, crackle while the campfire is out, and sleigh bells while Santa
/// flies. Off by default; the engine only runs while sound is on and something is playing.
/// Output only: no microphone is ever opened. Twin of SoundSystem.swift; XAudio2 stands in for
/// AVAudioEngine, with a small thread that keeps three short buffers queued.
internal sealed class SoundSystem
{
    public static readonly SoundSystem shared = new();

    /// What to play. Written on the UI thread, read by the audio thread; plain floats are fine
    /// for levels that only need to be roughly current.
    internal sealed class Levels
    {
        public volatile float wind;
        public volatile float gust;
        public volatile float rain;
        public volatile float fire;
        public volatile float bells;
        /// Counts thunderclaps; the synth starts a rumble each time it goes up.
        public volatile int thunderClaps;
    }

    readonly Levels levels = new();
    Engine? engine;

    float _volume = 0.5f;
    public float volume
    {
        get => _volume;
        set
        {
            _volume = value;
            engine?.setVolume(value);
        }
    }

    /// Sets what should be heard. Starts or stops the engine as needed.
    public void update(bool enabled, float wind, float gust, float rain, float fire, float bells)
    {
        levels.wind = enabled ? wind : 0;
        levels.gust = enabled ? gust : 0;
        levels.rain = enabled ? rain : 0;
        levels.fire = enabled ? fire : 0;
        levels.bells = enabled ? bells : 0;
        var audible = enabled && (wind + rain + fire + bells) > 0.001f;
        if (audible) start(); else stop();
    }

    /// One roll of thunder, if sound is playing (it plays with the rain of a storm).
    public void thunder()
    {
        if (engine is null) return;
        levels.thunderClaps = unchecked(levels.thunderClaps + 1);
    }

    void start()
    {
        if (engine is not null) return;
        try
        {
            engine = new Engine(levels, volume, onLost: () =>
            {
                // The output device went away (headphones out, a dock unplugged): start again on the new one.
                Log.Write("Sound device changed; restarting sound");
                stop();
                if (levels.wind + levels.rain + levels.fire + levels.bells > 0.001f) start();
            });
        }
        catch (Exception e)
        {
            Log.Write($"Sound could not start: {e.Message}");
            engine = null;
        }
    }

    void stop()
    {
        engine?.Dispose();
        engine = null;
    }

    /// XAudio2 with one stereo float voice fed by `Synth` on a thread of its own.
    sealed unsafe class Engine : IDisposable
    {
        const int framesPerBuffer = 1024;
        const int queued = 3;

        readonly IXAudio2 audio;
        readonly IXAudio2MasteringVoice master;
        readonly IXAudio2SourceVoice voice;
        readonly Synth synth;
        readonly float*[] memory = new float*[queued];
        readonly AutoResetEvent bufferDone = new(false);
        readonly Thread thread;
        volatile bool running = true;

        public Engine(Levels levels, float volume, Action onLost)
        {
            audio = XAudio2.XAudio2Create();
            audio.CriticalError += (_, _) => App.wpf?.Dispatcher.BeginInvoke(onLost);
            master = audio.CreateMasteringVoice(0, 0, AudioStreamCategory.SoundEffects);
            master.SetVolume(volume);
            var rate = (int)master.VoiceDetails.InputSampleRate;
            var sampleRate = rate > 0 ? rate : 48_000;
            voice = audio.CreateSourceVoice(WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2), enableCallbackEvents: true);
            voice.BufferEnd += _ => bufferDone.Set();
            synth = new Synth(levels, sampleRate);
            for (var i = 0; i < queued; i++)
                memory[i] = (float*)NativeMemory.AllocZeroed((nuint)(framesPerBuffer * 2 * sizeof(float)));
            voice.Start();
            thread = new Thread(Feed) { IsBackground = true, Name = "SkyDrift sound", Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        public void setVolume(float value) => master.SetVolume(value);

        void Feed()
        {
            var left = new float[framesPerBuffer];
            var right = new float[framesPerBuffer];
            var next = 0;
            while (running)
            {
                while (running && voice.State.BuffersQueued < queued)
                {
                    synth.render(framesPerBuffer, left, right);
                    var target = memory[next];
                    for (var i = 0; i < framesPerBuffer; i++)
                    {
                        target[2 * i] = left[i];
                        target[2 * i + 1] = right[i];
                    }
                    voice.SubmitSourceBuffer(new AudioBuffer((nint)target, (uint)(framesPerBuffer * 2 * sizeof(float)), BufferFlags.None));
                    next = (next + 1) % queued;
                }
                bufferDone.WaitOne(100);
            }
        }

        public void Dispose()
        {
            running = false;
            bufferDone.Set();
            thread.Join(500);
            try
            {
                voice.Stop();
                voice.FlushSourceBuffers();
                voice.DestroyVoice();
                master.DestroyVoice();
                audio.Dispose();
            }
            catch (Exception e) { Log.Write($"Sound stop: {e.Message}"); }
            foreach (var block in memory) NativeMemory.Free(block);
            bufferDone.Dispose();
        }
    }
}

/// The sound generator. Runs on the audio thread; all state is its own.
internal sealed class Synth
{
    readonly SoundSystem.Levels levels;
    readonly float sampleRate;
    uint seed = 0x1234_5678;

    // Smoothed levels so changes never click.
    float wind, rain, fire, bells, gust;
    // Wind: brown noise through a lowpass whose cutoff breathes.
    float brownL, brownR, lowL, lowR;
    float breath;
    // Rain: white noise, softened.
    float hissL, hissR;
    // Fire: short noise bursts.
    float crack, crackPan = 0.5f, rumble;
    // Bells: a few struck partials.
    readonly float[] bellPhase = [0, 0, 0, 0, 0, 0];
    readonly float[] bellFreq = [0, 0, 0, 0, 0, 0];
    readonly float[] bellAmp = [0, 0, 0, 0, 0, 0];
    float untilBell;
    // Thunder: deep brown noise under a long decaying envelope, with a sharp crack at the start.
    int clapsHeard;
    float boom, boomCrack, boomLow, boomLow2, boomBrown;
    readonly float boomDecay;
    readonly float crackDecay;

    public Synth(SoundSystem.Levels levels, float sampleRate)
    {
        this.levels = levels;
        this.sampleRate = sampleRate;
        boomDecay = MathF.Exp(-1 / (sampleRate * 1.6f));
        crackDecay = MathF.Exp(-1 / (sampleRate * 0.12f));
    }

    float noise()
    {
        seed = unchecked(seed * 1_664_525 + 1_013_904_223);
        return (float)(seed >> 8) / (float)(1 << 24) * 2 - 1;
    }

    bool anyBellRinging()
    {
        foreach (var amp in bellAmp) if (amp > 0.0001f) return true;
        return false;
    }

    public void render(int frames, Span<float> left, Span<float> right)
    {
        var smooth = 1 / (sampleRate * 0.5f);
        var dt = 1 / sampleRate;
        float targetWind = levels.wind, targetGust = levels.gust, targetRain = levels.rain;
        float targetFire = levels.fire, targetBells = levels.bells;
        var claps = levels.thunderClaps;
        if (claps != clapsHeard)
        {
            clapsHeard = claps;
            boom = 0.7f + 0.3f * MathF.Abs(noise());
            boomCrack = 0.5f * boom;
        }
        var pi = SwiftMath.floatPi;
        for (var i = 0; i < frames; i++)
        {
            wind += (targetWind - wind) * smooth;
            gust += (targetGust - gust) * smooth;
            rain += (targetRain - rain) * smooth;
            fire += (targetFire - fire) * smooth;
            bells += (targetBells - bells) * smooth;

            float l = 0, r = 0;

            if (wind > 0.0005f)
            {
                breath += dt * 0.13f;
                if (breath > 1) breath -= 1;
                brownL = (brownL + noise() * 0.02f) * 0.998f;
                brownR = (brownR + noise() * 0.02f) * 0.998f;
                var cutoff = 0.004f + 0.012f * (0.5f + 0.5f * MathF.Sin(breath * 2 * pi)) + 0.03f * gust;
                lowL += (brownL - lowL) * cutoff;
                lowR += (brownR - lowR) * cutoff;
                var level = wind * (1 + 1.5f * gust) * 9;
                l += lowL * level;
                r += lowR * level;
            }
            if (rain > 0.0005f)
            {
                hissL += (noise() - hissL) * 0.35f;
                hissR += (noise() - hissR) * 0.35f;
                l += hissL * rain * 0.05f;
                r += hissR * rain * 0.05f;
            }
            if (fire > 0.0005f)
            {
                // About eight crackles a second, each a few milliseconds of noise.
                if (noise() > 1 - 2 * 8 / sampleRate)
                {
                    crack = 0.4f + 0.6f * MathF.Abs(noise());
                    crackPan = 0.5f + 0.35f * noise();
                }
                crack *= 0.9965f;
                rumble += (noise() * 0.05f - rumble) * 0.01f;
                var c = noise() * crack * fire * 0.22f + rumble * fire * 0.6f;
                l += c * (1 - crackPan) * 2;
                r += c * crackPan * 2;
            }
            if (bells > 0.0005f || anyBellRinging())
            {
                untilBell -= dt;
                if (untilBell <= 0 && bells > 0.0005f)
                {
                    untilBell = 0.12f + 0.18f * MathF.Abs(noise());
                    var @base = 2300f + 900 * MathF.Abs(noise());
                    var slot = MathF.Abs(noise()) > 0.5f ? 0 : 3;
                    bellFreq[slot] = @base; bellFreq[slot + 1] = @base * 2.76f; bellFreq[slot + 2] = @base * 5.4f;
                    bellAmp[slot] = 0.05f * bells; bellAmp[slot + 1] = 0.025f * bells; bellAmp[slot + 2] = 0.012f * bells;
                }
                float b = 0;
                for (var k = 0; k < 6; k++)
                {
                    if (!(bellAmp[k] > 0.0001f)) continue;
                    bellPhase[k] += bellFreq[k] * dt;
                    if (bellPhase[k] > 1) bellPhase[k] -= 1;
                    b += MathF.Sin(bellPhase[k] * 2 * pi) * bellAmp[k];
                    bellAmp[k] *= 0.99985f;
                }
                l += b;
                r += b;
            }

            if (boom > 0.0005f)
            {
                boomBrown = (boomBrown + noise() * 0.03f) * 0.997f;
                boomLow += (boomBrown - boomLow) * 0.012f;
                boomLow2 += (boomLow - boomLow2) * 0.02f;
                // It swells for a moment before it rolls away.
                var roll = boom * (0.6f + 0.4f * MathF.Sin((float)clapsHeard + boom * 9));
                var t = boomLow2 * roll * 14 + noise() * boomCrack * 0.25f;
                l += t;
                r += t * 0.9f;
                boom *= boomDecay;
                boomCrack *= crackDecay;
            }

            left[i] = Math.Max(-1, Math.Min(1, l));
            right[i] = Math.Max(-1, Math.Min(1, r));
        }
    }
}

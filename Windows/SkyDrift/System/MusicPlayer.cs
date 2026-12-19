using System.Runtime.InteropServices;
using System.Windows.Threading;
using CozyKit;
using Vortice.Multimedia;
using Vortice.XAudio2;
using Vortice.XAudio2.Fx;

namespace SkyDrift;

/// Christmas carols on a music box, one after another in a shuffled order. Each tune is rendered
/// in code (`MusicBox`) on a background thread just before it plays and dropped once it has played,
/// so only one tune is ever held in memory. Output only: no microphone. Twin of MusicPlayer.swift;
/// XAudio2 with its reverb (the Medium Hall preset, 26% wet, as on the Mac) stands in for
/// AVAudioEngine and AVAudioUnitReverb.
internal sealed unsafe class MusicPlayer
{
    public static readonly MusicPlayer shared = new();

    const int sampleRate = 44_100;

    IXAudio2? engine;
    IXAudio2MasteringVoice? master;
    IXAudio2SourceVoice? player;
    /// The tune queued now, freed when it has played or the music stops.
    float* tune;
    List<int> order = new();
    int position;
    /// Bumped on every start and stop, so a tune that finishes rendering late is not played.
    int generation;

    public bool isPlaying { get; private set; }
    /// The tune playing now, for the panel's tooltip.
    public string? nowPlaying { get; private set; }

    float _volume = 0.5f;
    public float volume
    {
        get => _volume;
        set
        {
            _volume = value;
            master?.SetVolume(value * 0.7f);
        }
    }

    public void setPlaying(bool on)
    {
        if (on) start(); else stop();
    }

    void start()
    {
        if (isPlaying) return;
        try
        {
            engine = XAudio2.XAudio2Create();
            // Headphones in or out end the device: carry on with the next tune on the new output.
            var dispatcher = Dispatcher.CurrentDispatcher;
            engine.CriticalError += (_, _) => dispatcher.BeginInvoke(() =>
            {
                if (!isPlaying) return;
                stop();
                start();
            });
            master = engine.CreateMasteringVoice(0, 0, AudioStreamCategory.Media);
            master.SetVolume(volume * 0.7f);
            player = createVoice(engine);
            player.BufferEnd += context =>
            {
                // The last copy of a tune carries the generation it was queued for.
                if (context == 0) return;
                dispatcher.BeginInvoke(() => tunePlayed((int)context));
            };
            player.Start();
        }
        catch (Exception e)
        {
            Log.Write($"Music could not start: {e.Message}");
            teardown();
            return;
        }
        isPlaying = true;
        generation += 1;
        if (order.Count == 0 || position >= order.Count)
        {
            order = shuffled();
            position = 0;
        }
        playNext(generation);
    }

    /// A float stereo voice with the reverb, or without it if the reverb can't be made.
    static IXAudio2SourceVoice createVoice(IXAudio2 engine)
    {
        var format = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2);
        try
        {
            using var reverb = Fx.XAudio2CreateReverb();
            var voice = engine.CreateSourceVoice(format, VoiceFlags.None, 1, true, [new EffectDescriptor(reverb, 2)]);
            var hall = Presets.MediumHall;
            hall.WetDryMix = 26;
            voice.SetEffectParameters(0, Fx.ReverbConvertI3DL2ToNative(hall, false), 0);
            return voice;
        }
        catch (Exception e)
        {
            Log.Write($"Music reverb unavailable: {e.Message}");
            return engine.CreateSourceVoice(format, true);
        }
    }

    void stop()
    {
        if (!isPlaying) return;
        isPlaying = false;
        generation += 1;
        nowPlaying = null;
        teardown();
    }

    void teardown()
    {
        try
        {
            player?.Stop();
            player?.FlushSourceBuffers();
            player?.DestroyVoice();
            master?.DestroyVoice();
            engine?.Dispose();
        }
        catch (Exception e) { Log.Write($"Music stop: {e.Message}"); }
        player = null;
        master = null;
        engine = null;
        freeTune();
    }

    void freeTune()
    {
        if (tune is null) return;
        NativeMemory.Free(tune);
        tune = null;
    }

    static List<int> shuffled()
    {
        var list = Enumerable.Range(0, Jingle.all.Count).ToList();
        Random.Shared.Shuffle(CollectionsMarshal.AsSpan(list));
        return list;
    }

    void playNext(int generation)
    {
        if (!isPlaying || generation != this.generation) return;
        if (position >= order.Count)
        {
            // A new shuffle that does not start with the tune that just ended.
            int? last = order.Count > 0 ? order[^1] : null;
            order = shuffled();
            if (order[0] == last && order.Count > 1) (order[0], order[1]) = (order[1], order[0]);
            position = 0;
        }
        var jingle = Jingle.all[order[position]];
        position += 1;
        var dispatcher = Dispatcher.CurrentDispatcher;
        Task.Run(() =>
        {
            var audio = MusicBox.render(jingle, sampleRate: sampleRate);
            var frames = audio.left.Length;
            var block = (float*)NativeMemory.Alloc((nuint)(frames * 2 * sizeof(float)));
            for (var i = 0; i < frames; i++)
            {
                block[2 * i] = audio.left[i];
                block[2 * i + 1] = audio.right[i];
            }
            dispatcher.BeginInvoke(() =>
            {
                if (!isPlaying || generation != this.generation || player is null)
                {
                    NativeMemory.Free(block);
                    return;
                }
                freeTune();
                tune = block;
                nowPlaying = jingle.title;
                var bytes = (uint)(frames * 2 * sizeof(float));
                // Short tunes play twice through.
                var times = jingle.seconds < 40 ? 2 : 1;
                for (var time = 1; time <= times; time++)
                {
                    var buffer = new AudioBuffer((nint)block, bytes, BufferFlags.None);
                    if (time == times) buffer.Context = generation;
                    player.SubmitSourceBuffer(buffer);
                }
            });
        });
    }

    void tunePlayed(int generation)
    {
        if (!isPlaying || generation != this.generation) return;
        var timer = new DispatcherTimer(TimeSpan.FromSeconds(1.5), DispatcherPriority.Normal, null, Dispatcher.CurrentDispatcher);
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            playNext(generation);
        };
        timer.Start();
    }
}

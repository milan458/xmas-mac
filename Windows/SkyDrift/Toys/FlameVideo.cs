// Twin of Sources/CozyApp/Toys/FlameVideo.swift
namespace SkyDrift;

/// Plays the bundled flame loop (docs/assets.md) and hands its current frame to the sprite pass. The
/// clip is flame on black, drawn with a luma key, so it needs no alpha channel. The loop is cut so the
/// last frame runs into the first.
///
/// The Mac plays `campfire_flame.mp4` (360 x 498, 24 fps, 109 frames) with AVPlayer. Windows has no
/// video player in this pipeline, so the clip ships as still frames instead: every second frame of the
/// clip, scaled to 144 x 200 (the Mac draws the flame about 106 points wide), as 256-colour PNGs in
/// `Resources/Flame/flame_NN.png` (made with ffmpeg from the Mac's clip). They are shown on the clip's
/// own clock (each held for two of its 24 frames a second), so the loop takes as long as the Mac's.
internal sealed class FlameVideo
{
    /// The clip's frame rate, and how many of its frames each still stands for.
    public const double frameRate = 24;
    public const int frameStep = 2;

    readonly TextureLibrary library;
    readonly int frameCount;
    readonly Texture?[] frames;
    readonly bool[] failed;
    Texture? current;
    bool playing;
    /// Seconds into the clip, advanced while it plays (AVPlayer keeps its place when paused).
    double position;
    double? lastHostTime;

    /// Null when the frames are not bundled: the drawn flame is used then.
    public static FlameVideo? make(TextureLibrary library)
    {
        var count = 0;
        while (TextureLibrary.OpenResource(FrameName(count)) is Stream s)
        {
            s.Dispose();
            count++;
        }
        if (count == 0)
        {
            Log.Write("SkyDrift: flame frames missing, using the drawn flame");
            return null;
        }
        return new FlameVideo(library, count);
    }

    FlameVideo(TextureLibrary library, int frameCount)
    {
        this.library = library;
        this.frameCount = frameCount;
        frames = new Texture?[frameCount];
        failed = new bool[frameCount];
    }

    static string FrameName(int index) => $"Flame/flame_{index:00}.png";

    public void play()
    {
        if (playing) return;
        playing = true;
        lastHostTime = null;
    }

    public void pause()
    {
        if (!playing) return;
        playing = false;
        lastHostTime = null;
    }

    /// The frame to show at `hostTime` (Clock.now), or the last one if the next cannot be loaded.
    public Texture? texture(double hostTime)
    {
        if (playing)
        {
            if (lastHostTime is double last && hostTime > last) position += hostTime - last;
            lastHostTime = hostTime;
        }
        var loop = frameCount * frameStep / frameRate;
        position %= loop;
        var index = (int)(position * frameRate / frameStep) % frameCount;
        if (Frame(index) is Texture frame) current = frame;
        return current;
    }

    /// Decodes a frame the first time it is shown, and keeps it (about 115 KB of video memory each).
    Texture? Frame(int index)
    {
        if (frames[index] is Texture made) return made;
        if (failed[index]) return null;
        try
        {
            using var stream = TextureLibrary.OpenResource(FrameName(index)) ?? throw new FileNotFoundException(FrameName(index));
            var (w, h, pixels) = TextureLibrary.DecodePremultiplied(stream);
            frames[index] = library.Create(w, h, pixels, mipmaps: true);
        }
        catch (Exception e)
        {
            Log.Write($"Flame frame {index} unreadable ({e.Message})");
            failed[index] = true;
        }
        return frames[index];
    }
}

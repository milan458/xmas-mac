// Twin of Sources/CozyApp/Effects/EffectsSystem.swift
using CozyKit;

namespace SkyDrift;

/// Full-screen effects shared by every screen: the bury-and-dig-out sequence and frost.
/// Runs on the UI thread; each screen's `EffectsLayer` calls `step(now)` and reads the state.
internal sealed class EffectsSystem
{
    public abstract record Effect
    {
        private Effect() { }

        public sealed record Bury(double start) : Effect;
        public sealed record Frost(double start, double thawAt) : Effect;

        public static Effect bury(double start) => new Bury(start);
        public static Effect frost(double start, double thawAt) => new Frost(start, thawAt);
    }

    public const double frostFadeIn = 2.5;
    public const double frostThawAfter = 40;
    public const double frostThawDuration = 4;
    /// The Mac's `static let cancelFade` (C# cannot give a constant and a method the same name).
    public const double cancelFadeDuration = 0.5;

    public Effect? effect { get; private set; }
    /// Changes with every new effect, so renderers reset per-effect state (the frost mask).
    public int session { get; private set; } = 0;
    /// Set when the user stops an effect early; everything fades out from here.
    public double? cancelledAt { get; private set; }
    public readonly BuryTimeline timeline = new();

    /// The overlay must take clicks and keys while this is true.
    public Action<bool>? onInteractiveChange { get; set; }
    /// The bury sequence ran to the end: the snow has been dug out.
    public Action? onDugOut { get; set; }

    public bool isActive => effect is not null;

    public void startBury(double? now = null)
    {
        begin(Effect.bury(now ?? Clock.now));
    }

    public void startFrost(double? now = null)
    {
        var t = now ?? Clock.now;
        if (effect is Effect.Frost)
        {
            // Frost again while frosted: thaw now.
            thaw(t);
            return;
        }
        begin(Effect.frost(t, t + frostFadeIn + frostThawAfter));
    }

    /// Click or Esc during the bury, or Esc during frost.
    public void cancel(double? now = null)
    {
        var t = now ?? Clock.now;
        if (effect is null || cancelledAt is not null) return;
        if (effect is Effect.Frost)
        {
            thaw(t);
        }
        else
        {
            cancelledAt = t;
        }
    }

    void thaw(double now)
    {
        if (effect is not Effect.Frost(var start, var thawAt) || !(thawAt > now)) return;
        effect = Effect.frost(start, now);
    }

    void begin(Effect @new)
    {
        effect = @new;
        session = unchecked(session + 1);
        cancelledAt = null;
        onInteractiveChange?.Invoke(true);
    }

    /// Overall opacity multiplier from an early stop.
    public float cancelFade(double now)
    {
        if (cancelledAt is not double at) return 1;
        return (float)Math.Max(0, 1 - (now - at) / cancelFadeDuration);
    }

    /// Frost opacity at `now`: fades in, holds, thaws.
    public float frostLevel(double now)
    {
        if (effect is not Effect.Frost(var start, var thawAt)) return 0;
        var fadeIn = Math.Min(1, (now - start) / frostFadeIn);
        var thaw = now < thawAt ? 1 : Math.Max(0, 1 - (now - thawAt) / frostThawDuration);
        var eased = fadeIn * fadeIn * (3 - 2 * fadeIn);
        return (float)(eased * thaw);
    }

    public void step(double now)
    {
        if (effect is not { } current) return;
        var finished = false;
        if (cancelledAt is double at && now - at >= cancelFadeDuration) finished = true;
        switch (current)
        {
            case Effect.Bury(var start):
                if (timeline.phase(now - start) is BuryTimeline.Phase.Done)
                {
                    finished = true;
                    onDugOut?.Invoke();
                }
                break;
            case Effect.Frost(_, var thawAt):
                if (now - thawAt >= frostThawDuration) finished = true;
                break;
        }
        if (finished)
        {
            effect = null;
            cancelledAt = null;
            onInteractiveChange?.Invoke(false);
        }
    }
}

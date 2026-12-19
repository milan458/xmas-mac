// Twin of Sources/CozyKit/SnowSchedule.swift
namespace CozyKit;

/// When the snow runs, for people who want to get work done (docs/CHANGE_PLAN.md, 2.7).
public static class SnowSchedule
{
    /// "Snow only when I step away": snow starts after `after` seconds with no input, and clears the
    /// moment the user is back (input within the last `backWithin` seconds).
    public const double backWithin = 2;

    public static bool awaySnows(double idleSeconds, double after, bool wasSnowing)
    {
        if (wasSnowing) return idleSeconds >= backWithin;
        return idleSeconds >= after;
    }
}

public static class FocusTimerPhaseExtensions
{
    // Extension members rather than base-record properties: a positional `remaining` in the cases
    // would otherwise bind to an inherited one.
    extension(FocusTimer.Phase phase)
    {
        public bool isFlurry => phase is FocusTimer.Phase.Flurry;

        public double remaining => phase switch
        {
            FocusTimer.Phase.Focus f => f.remaining,
            FocusTimer.Phase.Flurry f => f.remaining,
            _ => throw new InvalidOperationException(),
        };
    }
}

/// The focus timer: 25 minutes clear, then a 5-minute flurry as the break signal, repeating.
public static class FocusTimer
{
    public const double focus = 25 * 60;
    public const double flurry = 5 * 60;

    public abstract record Phase
    {
        private Phase() { }

        public sealed record Focus(double remaining, int round) : Phase;
        public sealed record Flurry(double remaining, int round) : Phase;

        /// Swift's `.focus(remaining:round:)`.
        public static Phase focus(double remaining, int round) => new Focus(remaining, round);
        /// Swift's `.flurry(remaining:round:)`.
        public static Phase flurry(double remaining, int round) => new Flurry(remaining, round);
    }

    public static Phase phase(DateTime startedAt, DateTime now)
    {
        var elapsed = Math.Max(0, (now - startedAt).TotalSeconds);
        var cycle = focus + flurry;
        var round = (int)(elapsed / cycle) + 1;
        var into = elapsed % cycle;
        if (into < focus) return Phase.focus(focus - into, round);
        return Phase.flurry(cycle - into, round);
    }

    /// "Focus 18:04" or "Break 3:10".
    public static string text(Phase phase)
    {
        var seconds = (int)Math.Ceiling(phase.remaining);
        var clock = $"{seconds / 60}:{seconds % 60:00}";
        return phase.isFlurry ? $"Break {clock}" : $"Focus {clock}";
    }
}

// Twin of Sources/CozyKit/Trial.swift
using System.Text.Json.Serialization;

namespace CozyKit;

/// The three-day free trial (docs/CHANGE_PLAN.md, 2.2). It starts the first time SkyDrift opens without
/// a key and runs on the clock, open or not. A clock set backwards never gives time back: the latest
/// time seen is kept, and the trial is measured against that. Nothing heavier: a determined person can
/// reset it, and that is accepted.
public static class Trial
{
    public const double length = 3 * 24 * 3600;
    /// The one reminder goes this long before the end.
    public const double reminderLead = 24 * 3600;

    public abstract record State
    {
        private State() { }
        public sealed record NotStarted : State;
        public sealed record Running(double remaining) : State;
        public sealed record Ended : State;

        public static readonly State notStarted = new NotStarted();
        public static readonly State ended = new Ended();
        public static State running(double remaining) => new Running(remaining);
    }

    /// What is kept between launches, in UserDefaults and the Keychain both.
    public record struct Record
    {
        public DateTime startedAt { get; set; }
        /// The latest time this Mac's clock has shown while the trial was known.
        public DateTime latestSeen { get; set; }

        [JsonConstructor]
        public Record(DateTime startedAt, DateTime latestSeen)
        {
            this.startedAt = startedAt;
            this.latestSeen = startedAt > latestSeen ? startedAt : latestSeen;
        }

        [JsonIgnore]
        public readonly DateTime endsAt => startedAt.AddSeconds(Trial.length);

        /// The record after looking at the clock: the latest time only moves forward.
        public readonly Record seen(DateTime now) => new(startedAt, latestSeen > now ? latestSeen : now);

        /// Two copies (UserDefaults and the Keychain) combined: the earlier start and the later clock.
        public static Record? merged(IEnumerable<Record?> records)
        {
            var present = records.Where(r => r is not null).Select(r => r!.Value).ToList();
            if (present.Count == 0) return null;
            return new Record(present.Min(r => r.startedAt), present.Max(r => r.latestSeen));
        }
    }

    public static State state(DateTime now, Record? record)
    {
        if (record is not { } r) return State.notStarted;
        var effectiveNow = now > r.latestSeen ? now : r.latestSeen;
        var remaining = (r.endsAt - effectiveNow).TotalSeconds;
        return remaining > 0 ? new State.Running(remaining) : State.ended;
    }

    public static State state(DateTime now, DateTime? startedAt) =>
        state(now, record: startedAt is { } s ? new Record(s, s) : null);

    /// True once the reminder is due and the trial has not ended.
    public static bool reminderDue(DateTime now, Record? record) =>
        state(now, record: record) is State.Running running && running.remaining <= reminderLead;

    /// "2 days left", "1 day left", "5 hours left", "less than an hour left".
    public static string remainingText(double remaining)
    {
        var hours = (int)Math.Ceiling(remaining / 3600);
        if (remaining > 24 * 3600)
        {
            var days = (int)Math.Ceiling(remaining / 86400);
            return days == 1 ? "1 day left" : $"{days} days left";
        }
        if (remaining <= 3600) return "less than an hour left";
        return hours == 1 ? "1 hour left" : $"{hours} hours left";
    }
}

/// What the app should do, from the licence and the trial together.
public abstract record Entitlement
{
    private Entitlement() { }

    /// A key is active (or offline within the grace period).
    public sealed record Licensed : Entitlement;
    public sealed record Trial(DateTime endsAt) : Entitlement;
    /// The trial is over and there is no usable key.
    public sealed record TrialEnded : Entitlement;
    /// A key needs checking with the server before the snow runs.
    public sealed record NeedsCheck : Entitlement;

    public static readonly Entitlement licensed = new Licensed();
    public static readonly Entitlement trialEnded = new TrialEnded();
    public static readonly Entitlement needsCheck = new NeedsCheck();
    public static Entitlement trial(DateTime endsAt) => new Trial(endsAt);

    public bool runs => this switch
    {
        Licensed or Trial => true,
        _ => false,
    };

    /// `licence` is nil when no key is stored. A key always wins over the trial; a key that stops being
    /// valid (refunded, removed) falls back to whatever is left of the trial.
    public static Entitlement decide(LicenceRecord? licence, DateTime now, global::CozyKit.Trial.Record? trial)
    {
        if (licence is { } l)
            return LicencePolicy.isUsable(l, now) ? licensed : needsCheck;
        return global::CozyKit.Trial.state(now, record: trial) switch
        {
            global::CozyKit.Trial.State.Running => new Trial(trial!.Value.endsAt),
            _ => trialEnded,
        };
    }
}

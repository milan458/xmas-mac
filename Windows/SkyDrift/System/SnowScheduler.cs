using System.Windows.Threading;
using CozyKit;

namespace SkyDrift;

/// "Snow only when I step away" and the focus timer (docs/CHANGE_PLAN.md, 2.7). Says when the snow
/// should rest (`quietReason`, read by the overlay's config) and when the focus break's flurry is on.
/// Idle time comes from `GetLastInputInfo`, as for the icicles: no hook. Twin of SnowScheduler.swift.
internal sealed class SnowScheduler : ServiceObject
{
    public static readonly SnowScheduler shared = new();

    string? _quietReason;
    public string? quietReason { get => _quietReason; private set => Publish(ref _quietReason, value); }
    bool _flurry;
    public bool flurry { get => _flurry; private set => Publish(ref _flurry, value); }
    /// When the focus timer was started, null when it is off.
    DateTime? _focusStartedAt;
    public DateTime? focusStartedAt { get => _focusStartedAt; private set => Publish(ref _focusStartedAt, value); }
    bool awaySnowing;
    DispatcherTimer? timer;

    public bool focusRunning => focusStartedAt is not null;

    public void toggleFocus()
    {
        focusStartedAt = focusStartedAt is null ? DateTime.UtcNow : null;
        if (focusStartedAt is not null && !AppSettings.shared.snowEnabled) AppSettings.shared.snowEnabled = true;
        update();
    }

    /// Checks once a second while the focus timer or step-away snow is on; otherwise sleeps.
    public void update()
    {
        var settings = AppSettings.shared;
        var needed = focusStartedAt is not null || settings.snowOnlyWhenAway;
        if (needed && timer is null)
        {
            timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => tick(),
                                        Dispatcher.CurrentDispatcher);
            timer.Start();
        }
        else if (!needed)
        {
            timer?.Stop();
            timer = null;
        }
        tick();
    }

    void tick()
    {
        var settings = AppSettings.shared;
        string? reason = null;
        var flurry = false;
        if (focusStartedAt is { } started)
        {
            var phase = FocusTimer.phase(startedAt: started, now: DateTime.UtcNow);
            if (phase.isFlurry) flurry = true; else reason = "Focus timer: clear until the break";
        }
        else if (settings.snowOnlyWhenAway)
        {
            awaySnowing = SnowSchedule.awaySnows(idleSeconds: Pointer.secondsIdle,
                                                 after: Math.Max(1, settings.awayMinutes) * 60.0, wasSnowing: awaySnowing);
            if (!awaySnowing) reason = "Snow comes when you step away";
        }
        else
        {
            awaySnowing = false;
        }
        if (reason != quietReason) quietReason = reason;
        if (flurry != this.flurry) this.flurry = flurry;
    }
}

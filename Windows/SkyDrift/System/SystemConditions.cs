namespace SkyDrift;

/// System state the snow should be polite about: battery saver, battery power and "Show animations"
/// turned off. Twin of SystemConditions.swift. Read every few seconds (cheap calls, no notifications
/// to register), and `Changed` fires when anything differs.
internal sealed unsafe class SystemConditions
{
    public static readonly SystemConditions shared = new();

    /// Battery saver is on (the Mac's Low Power Mode).
    public bool lowPowerMode { get; private set; }
    public bool onBattery { get; private set; }
    /// Settings > Accessibility > Visual effects > Animation effects is off (the Mac's Reduce Motion).
    public bool reduceMotion { get; private set; }

    public event Action? Changed;
    double readAt = -1;

    SystemConditions() => Read();

    /// Called from the frame loop and timers; re-reads at most every 3 seconds.
    public void Poll()
    {
        if (Clock.now - readAt < 3) return;
        if (Read()) Changed?.Invoke();
    }

    bool Read()
    {
        readAt = Clock.now;
        bool battery = false, saver = false, reduce = false;
        if (Native.GetSystemPowerStatus(out var status))
        {
            battery = status.ACLineStatus == 0;
            saver = status.SystemStatusFlag == 1;
        }
        int animations = 1;
        if (Native.SystemParametersInfoW(Native.SPI_GETCLIENTAREAANIMATION, 0, &animations, 0)) reduce = animations == 0;
        var changed = battery != onBattery || saver != lowPowerMode || reduce != reduceMotion;
        onBattery = battery;
        lowPowerMode = saver;
        reduceMotion = reduce;
        return changed;
    }
}

using System.Diagnostics;
using System.Globalization;
using System.Windows.Threading;
using CozyKit;

namespace SkyDrift;

/// SkyDrift's own CPU, GPU, memory, frame rate and flake count, for Settings > General and Copy
/// Diagnostics (docs/CHANGE_PLAN.md, 2.5). Read from its own process only: no permission is needed.
/// Twin of CostMonitor.swift.
///
/// Windows differences: CPU is a share of the whole computer, as Task Manager shows it (the Mac shows
/// a share of one core, as Activity Monitor does), and the GPU is added from the same per-process
/// counters Task Manager's GPU column reads.
internal sealed class CostMonitor : ServiceObject
{
    public static readonly CostMonitor shared = new();

    string _line = "Measuring…";
    public string line { get => _line; private set => Publish(ref _line, value); }
    /// Percent of the busiest GPU engine used by SkyDrift, null until measured.
    public double? gpuPercent { get; private set; }

    readonly CPUMeter cpu = new();
    readonly Dictionary<object, FrameMeter> frames = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<object, int> flakes = new(ReferenceEqualityComparer.Instance);
    DispatcherTimer? timer;
    readonly GpuCounter gpu = new();

    /// Samples every two seconds: one process-times call and one counter read, cheap enough to leave running.
    public void start()
    {
        if (timer is not null) return;
        sample();
        timer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => sample(),
                                    Dispatcher.CurrentDispatcher);
        timer.Start();
        App.onQuit.Add(gpu.Dispose);
    }

    /// Each screen's renderer, after every frame (UI thread). `time` is `Clock.now`.
    public void frameDrawn(object renderer, int flakes, double time)
    {
        if (!frames.TryGetValue(renderer, out var meter)) frames[renderer] = meter = new FrameMeter();
        meter.frame(at: time);
        this.flakes[renderer] = flakes;
    }

    void sample()
    {
        var now = Clock.now;
        cpu.add(wall: now, cpu: cpuSeconds() / Environment.ProcessorCount);
        var fps = 0.0;
        var flakeTotal = 0;
        foreach (var (id, meter) in frames.ToList())
        {
            var rate = meter.fps(now: now);
            if (rate == 0)
            {
                // That screen stopped drawing (or its overlay went away).
                frames.Remove(id);
                flakes.Remove(id);
                continue;
            }
            fps = Math.Max(fps, rate);
            flakeTotal += flakes.TryGetValue(id, out var count) ? count : 0;
        }
        gpuPercent = gpu.read();
        var text = CostText.line(cpu: cpu.percent, memoryBytes: memoryBytes(), fps: fps, flakes: flakeTotal);
        if (gpuPercent is { } g) text += string.Format(CultureInfo.InvariantCulture, " · GPU {0:F1}%", g);
        if (text != line) line = text;
    }

    /// User plus system CPU seconds used by SkyDrift so far.
    public static double cpuSeconds()
    {
        using var process = Process.GetCurrentProcess();
        return process.TotalProcessorTime.TotalSeconds;
    }

    /// The memory figure Task Manager's details page shows for the app (its private bytes).
    public static ulong memoryBytes()
    {
        using var process = Process.GetCurrentProcess();
        return (ulong)Math.Max(0, process.PrivateMemorySize64);
    }

    /// The "GPU Engine" performance counters for this process: utilisation per engine, summed per engine
    /// type, and the busiest type taken, as Task Manager does.
    sealed unsafe class GpuCounter : IDisposable
    {
        nint query;
        nint counter;
        double openedAt = -1;
        bool failed;

        void open()
        {
            close();
            openedAt = Clock.now;
            if (Native.PdhOpenQueryW(null, 0, out query) != 0) { failed = true; return; }
            var path = $@"\GPU Engine(pid_{Environment.ProcessId}_*)\Utilization Percentage";
            if (Native.PdhAddEnglishCounterW(query, path, 0, out counter) != 0) { failed = true; close(); return; }
            Native.PdhCollectQueryData(query);
        }

        void close()
        {
            if (query != 0) Native.PdhCloseQuery(query);
            query = 0;
            counter = 0;
        }

        public double? read()
        {
            if (failed) return null;
            // The engines appear once the GPU device exists and can change after a GPU reset: the
            // wildcard is looked at again every minute.
            if (query == 0 || Clock.now - openedAt > 60) open();
            if (query == 0 || Native.PdhCollectQueryData(query) != 0) return null;
            uint size = 0;
            var status = Native.PdhGetFormattedCounterArrayW(counter, Native.PDH_FMT_DOUBLE, ref size, out var count, null);
            if (status != Native.PDH_MORE_DATA || size == 0) return null;
            var buffer = new byte[size];
            fixed (byte* items = buffer)
            {
                if (Native.PdhGetFormattedCounterArrayW(counter, Native.PDH_FMT_DOUBLE, ref size, out count, items) != 0) return null;
                var byType = new Dictionary<string, double>();
                var list = (Native.PDH_FMT_COUNTERVALUE_ITEM_W*)items;
                for (var i = 0; i < count; i++)
                {
                    if (list[i].FmtValue.CStatus > 1) continue;
                    var name = new string(list[i].szName);
                    // "pid_1234_luid_0x…_0x…_phys_0_eng_3_engtype_3D": group by adapter and engine type.
                    var luid = name.IndexOf("_luid_", StringComparison.Ordinal);
                    var engine = name.IndexOf("_eng_", StringComparison.Ordinal);
                    var type = name.IndexOf("engtype_", StringComparison.Ordinal);
                    var key = (luid >= 0 && engine > luid ? name[luid..engine] : "") + (type >= 0 ? name[type..] : name);
                    byType[key] = byType.GetValueOrDefault(key) + list[i].FmtValue.doubleValue;
                }
                return byType.Count == 0 ? 0 : Math.Min(100, byType.Values.Max());
            }
        }

        public void Dispose() => close();
    }
}

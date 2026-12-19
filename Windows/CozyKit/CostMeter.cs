// Twin of Sources/CozyKit/CostMeter.swift
using System.Globalization;

namespace CozyKit;

/// SkyDrift's own cost, measured on its own process with no permission (docs/CHANGE_PLAN.md, 2.5):
/// CPU averaged over the last ten seconds, and frames per second.
public sealed class CPUMeter
{
    public const double window = 10;
    private List<(double wall, double cpu)> samples = [];

    public CPUMeter() { }

    public CPUMeter copy() => new() { samples = new(samples) };

    /// `cpu`: the process's user plus system CPU seconds so far; `wall`: a monotonic clock.
    public void add(double wall, double cpu)
    {
        samples.Add((wall, cpu));
        // Keep one sample at or before the window's start, so the average spans the whole window.
        while (samples.Count > 2 && samples[1].wall <= wall - window) samples.RemoveAt(0);
    }

    /// Percent of one core over the window; nil until a second of samples is in.
    public double? percent
    {
        get
        {
            if (samples.Count == 0) return null;
            var first = samples[0];
            var last = samples[^1];
            if (!(last.wall - first.wall >= 1)) return null;
            return Math.Max(0, (last.cpu - first.cpu) / (last.wall - first.wall) * 100);
        }
    }
}

/// Frames drawn per second over the last two seconds.
public sealed class FrameMeter
{
    public const double window = 2;
    private List<double> times = [];

    public FrameMeter() { }

    public FrameMeter copy() => new() { times = new(times) };

    public void frame(double at)
    {
        times.Add(at);
        trim(at);
    }

    public void trim(double now)
    {
        var cut = times.FindIndex(t => t > now - window);
        if (cut >= 0)
        {
            if (cut > 0) times.RemoveRange(0, cut);
        }
        else
        {
            times.Clear();
        }
    }

    public double fps(double now)
    {
        var recent = times.Count(t => t > now - window);
        return recent / window;
    }
}

public static class CostText
{
    /// "CPU 2.1% · 84 MB · 60 fps · 1,240 flakes".
    public static string line(double? cpu, ulong memoryBytes, double fps, int flakes)
    {
        var inv = CultureInfo.InvariantCulture;
        var cpuText = cpu is { } c ? string.Format(inv, "CPU {0:F1}%", c) : "CPU measuring…";
        var megabytes = (int)((double)memoryBytes / 1_048_576).rounded();
        // en_US decimal style: the invariant culture groups thousands with commas too.
        var flakeText = flakes.ToString("N0", inv);
        return string.Format(inv, "{0} · {1} MB · {2} fps · {3} flakes", cpuText, megabytes, (int)fps.rounded(), flakeText);
    }
}

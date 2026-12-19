// Twin of Sources/CozyKit/RainSplash.swift
using System.Runtime.InteropServices;

namespace CozyKit;

/// Rain meeting a surface: where drops hit a window top, the Dock or the bottom of the screen, a small
/// flat flash and a crown of droplets thrown up; and water running off the ends of each window top
/// in drips. Global coordinates, y up.
public sealed class RainSplashes
{
    /// A stretch of edge the rain can hit. `dripsLeft`/`dripsRight`: water runs off this end (a window
    /// top's corner that is in view).
    public record struct Edge(double minX, double maxX, double y, bool dripsLeft = false, bool dripsRight = false);

    public struct Droplet
    {
        public Double2 position;
        public Double2 velocity;
        public double age = 0;
        public double life;
        public float size;
        /// It is gone once it falls back below this (the edge it was thrown up from).
        public double floor;
        /// A drip running off a window's end, drawn longer as it speeds up.
        public bool isDrip;

        public Droplet(Double2 position, Double2 velocity, double life, float size, double floor, bool isDrip)
        {
            this.position = position;
            this.velocity = velocity;
            this.life = life;
            this.size = size;
            this.floor = floor;
            this.isDrip = isDrip;
        }
    }

    /// The flat flash where a drop lands.
    public struct Ring
    {
        public Double2 position;
        public double age = 0;
        public double life;
        public float width;

        public Ring(Double2 position, double life, float width)
        {
            this.position = position;
            this.life = life;
            this.width = width;
        }
    }

    public List<Droplet> droplets { get; private set; } = new();
    public List<Ring> rings { get; private set; } = new();

    /// Points per second squared.
    public static readonly double gravity = 1100.0;
    public static readonly int maxDroplets = 1600;
    public static readonly int maxRings = 600;
    /// Drops hitting each point of edge per second, at intensity 1.
    public static readonly double hitsPerPoint = 0.05;
    /// Drips off each visible window corner per second, at intensity 1.
    public static readonly double dripsPerSecond = 1.4;

    private SplitMix64 rng;

    public RainSplashes(ulong seed)
    {
        rng = new SplitMix64(seed);
    }

    public bool isEmpty => droplets.Count == 0 && rings.Count == 0;

    /// Advances the splashes by `dt` seconds and, while `raining`, starts new ones along `edges`.
    /// `floorY` is below everything: drips that reach it are gone.
    public void step(double dt, IReadOnlyList<Edge> edges, double intensity, bool raining, double floorY)
    {
        var drops = CollectionsMarshal.AsSpan(droplets);
        for (int i = 0; i < drops.Length; i++)
        {
            drops[i].age += dt;
            drops[i].velocity.y -= RainSplashes.gravity * dt;
            drops[i].position += drops[i].velocity * dt;
        }
        droplets.RemoveAll(d => d.age > d.life || d.position.y < d.floor);
        var rs = CollectionsMarshal.AsSpan(rings);
        for (int i = 0; i < rs.Length; i++) rs[i].age += dt;
        rings.RemoveAll(r => r.age > r.life);

        if (!(raining && intensity > 0 && dt > 0)) return;
        var strength = Math.Min(intensity, 1.5);
        foreach (var edge in edges)
        {
            if (!(edge.maxX - edge.minX > 1)) continue;
            var hits = count(expected: (edge.maxX - edge.minX) * RainSplashes.hitsPerPoint * strength * dt);
            for (int n = 0; n < hits; n++)
                splash(at: new Double2(SwiftRandom.random(R.closed(edge.minX, edge.maxX), ref rng), edge.y), strength: strength);
            var drips = RainSplashes.dripsPerSecond * strength * dt;
            if (edge.dripsLeft) { var c = count(expected: drips); for (int n = 0; n < c; n++) drip(from: new Double2(edge.minX + 2, edge.y - 1), floorY: floorY); }
            if (edge.dripsRight) { var c = count(expected: drips); for (int n = 0; n < c; n++) drip(from: new Double2(edge.maxX - 2, edge.y - 1), floorY: floorY); }
        }
    }

    /// A whole number of events for an expected (fractional) count.
    private int count(double expected)
    {
        var whole = Math.Floor(expected);
        return (int)whole + (SwiftRandom.random(R.halfOpen(0.0, 1.0), ref rng) < expected - whole ? 1 : 0);
    }

    private void splash(Double2 at, double strength)
    {
        var point = at;
        if (rings.Count < RainSplashes.maxRings)
        {
            var life = SwiftRandom.random(R.closed(0.12, 0.22), ref rng);
            var width = SwiftRandom.random(R.closed(5f, 9f), ref rng);
            rings.Add(new Ring(position: point, life: life, width: width));
        }
        var pieces = SwiftRandom.random(R.closed(2, 4), ref rng);
        for (int n = 0; n < pieces; n++)
        {
            if (!(droplets.Count < RainSplashes.maxDroplets)) continue;
            var up = SwiftRandom.random(R.closed(70.0, 150.0), ref rng) * (0.8 + 0.2 * strength);
            var side = SwiftRandom.random(R.closed(-90.0, 90.0), ref rng);
            var life = SwiftRandom.random(R.closed(0.3, 0.5), ref rng);
            var size = SwiftRandom.random(R.closed(1.1f, 2.0f), ref rng);
            droplets.Add(new Droplet(position: point + new Double2(0, 1), velocity: new Double2(side, up),
                                     life: life, size: size, floor: point.y - 1, isDrip: false));
        }
    }

    private void drip(Double2 from, double floorY)
    {
        var point = from;
        if (!(droplets.Count < RainSplashes.maxDroplets)) return;
        var position = point + new Double2(SwiftRandom.random(R.closed(-1.5, 1.5), ref rng), 0);
        var velocity = new Double2(0, -SwiftRandom.random(R.closed(10.0, 40.0), ref rng));
        var size = SwiftRandom.random(R.closed(1.6f, 2.4f), ref rng);
        droplets.Add(new Droplet(position: position, velocity: velocity, life: 3, size: size, floor: floorY, isDrip: true));
    }

    /// The edges rain can hit on `surfaces` (the visible runs of each), with drips off the window
    /// corners that are in view. `isWindow` says which surfaces are window tops.
    public static List<Edge> edges(IEnumerable<LandingSurface> from, Func<int, bool> isWindow)
    {
        var edges = new List<Edge>();
        foreach (var surface in from)
        {
            var window = isWindow(surface.id);
            foreach (var run in surface.visible)
            {
                if (run.isEmpty) continue;
                edges.Add(new Edge(minX: surface.minX + (double)run.lowerBound * surface.cellWidth,
                                   maxX: surface.minX + (double)run.upperBound * surface.cellWidth,
                                   y: surface.y,
                                   dripsLeft: window && run.lowerBound == 0,
                                   dripsRight: window && run.upperBound == surface.cellCount));
            }
        }
        return edges;
    }
}

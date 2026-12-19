// Twin of Sources/CozyKit/ChunkSystem.swift
namespace CozyKit;

/// A clump of snow knocked off a pile, falling under gravity. Global coordinates, y up, points.
public struct SnowChunk
{
    public Double2 position;
    public Double2 velocity;
    public float radius;
    /// 0..<1, gives each clump its own lumpy outline.
    public float seed;
    /// Snow it adds to the pile it lands on (square points). Crumbs carry none.
    public float volume;
    /// The surface it came off: it never lands back on it.
    public int? source;
    public double age = 0;

    public SnowChunk(Double2 position, Double2 velocity, float radius, float seed, float volume, int? source)
    {
        this.position = position;
        this.velocity = velocity;
        this.radius = radius;
        this.seed = seed;
        this.volume = volume;
        this.source = source;
    }
}

/// An edge clumps can land on: a window top, the Dock, the bottom of a screen.
public struct LandingSurface
{
    public int id;
    public double minX;
    public double y;
    public double cellWidth;
    public int cellCount;
    public List<HalfOpenRange<int>> visible;

    public LandingSurface(int id, double minX, double y, double cellWidth, int cellCount, List<HalfOpenRange<int>> visible)
    {
        this.id = id;
        this.minX = minX;
        this.y = y;
        this.cellWidth = cellWidth;
        this.cellCount = cellCount;
        this.visible = visible;
    }

    /// The visible cell under `x`, if any.
    public readonly int? cell(double at)
    {
        var i = (int)Math.Floor((at - minX) / cellWidth);
        if (!(i >= 0 && i < cellCount && visible.Any(r => r.contains(i)))) return null;
        return i;
    }
}

public record struct Landing(int surface, int cell, float volume);

/// Falling clumps: gravity, a little air drag, and landing on the highest surface they cross.
public sealed class ChunkSystem
{
    public List<SnowChunk> chunks { get; private set; } = new();
    /// Points per second squared.
    public double gravity = 1500;
    public double maxFallSpeed = 1100;
    /// Fraction of horizontal speed lost per second.
    public double drag = 0.8;
    public static readonly int maxChunks = 3000;
    public static readonly double maxAge = 8;

    public ChunkSystem() { }

    public bool isEmpty => chunks.Count == 0;

    public void add(SnowChunk chunk)
    {
        if (!(chunks.Count < ChunkSystem.maxChunks)) return;
        chunks.Add(chunk);
    }

    /// Advances every clump by `dt` seconds.
    /// - Parameters:
    ///   - surfaceTop: height of the snow on a surface's cell, or nil if a clump cannot stay there
    ///     (no room); the clump then keeps falling.
    ///   - floorY: clumps that fall this far below everything are removed.
    /// - Returns: where clumps landed. Landed clumps are removed.
    public List<Landing> step(double dt, IReadOnlyList<LandingSurface> surfaces,
                              Func<int, int, float?> surfaceTop, double floorY)
    {
        if (!(dt > 0 && chunks.Count > 0)) return new();
        var landings = new List<Landing>();
        var kept = new List<SnowChunk>(chunks.Count);
        foreach (var original in chunks)
        {
            var chunk = original;
            var previous = chunk.position;
            chunk.velocity.y = Math.Max(chunk.velocity.y - gravity * dt, -maxFallSpeed);
            chunk.velocity.x *= Math.Max(0, 1 - drag * dt);
            chunk.position += chunk.velocity * dt;
            chunk.age += dt;

            var landed = false;
            if (chunk.velocity.y < 0)
            {
                var sink = (double)chunk.radius * 0.5; // clumps settle a little into the snow
                (Landing landing, double top)? best = null;
                foreach (var surface in surfaces)
                {
                    if (surface.id == chunk.source) continue;
                    if (surface.cell(at: chunk.position.x) is not { } cell
                        || surfaceTop(surface.id, cell) is not { } height) continue;
                    var top = surface.y + (double)height;
                    if (previous.y - sink >= top - 0.5 && chunk.position.y - sink < top
                        && (best == null || top > best.Value.top))
                    {
                        best = (new Landing(surface: surface.id, cell: cell, volume: chunk.volume), top);
                    }
                }
                if (best is { } b)
                {
                    landings.Add(b.landing);
                    landed = true;
                }
            }
            if (!landed && chunk.position.y > floorY && chunk.age < ChunkSystem.maxAge)
                kept.Add(chunk);
        }
        chunks = kept;
        return landings;
    }
}

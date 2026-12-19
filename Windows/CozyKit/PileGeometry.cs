// Twin of Sources/CozyKit/PileGeometry.swift
using System.Runtime.InteropServices;

namespace CozyKit;

/// One vertex of a settled-snow strip. Layout must match `struct PileVertex` in the shader.
[StructLayout(LayoutKind.Sequential)]
public record struct PileVertex
{
    /// x, y (screen-local points, y up), height above the edge at this vertex, pile height here.
    public Float4 p;

    public PileVertex(float x, float y, float localY, float height)
    {
        p = new Float4(x, y, localY, height);
    }
}

/// Uniforms for the settled-snow pass. Layout must match `struct PileUniforms` (16 bytes).
[StructLayout(LayoutKind.Sequential)]
public record struct PileUniforms
{
    public Float2 viewSize;
    public float opacity;
    public float padding = 0;

    public PileUniforms(Float2 viewSize, float opacity)
    {
        this.viewSize = viewSize;
        this.opacity = opacity;
    }
}

public static class PileGeometry
{
    /// Depth of the soft shadow the snow casts onto the surface below its edge, in points.
    public static readonly float shadowDepth = 1.5f;
    /// Width of the anti-aliased band at the top of the snow, in points.
    public static readonly float feather = 1.0f;

    /// Appends one triangle strip covering `segment` of a pile: two vertices per cell boundary, from
    /// just below the edge (shadow) to just above the snow (feather). Returns the vertex count added.
    public static int appendStrip(IReadOnlyList<float> heights, HalfOpenRange<int> segment, float originX, float baselineY,
                                  float cellWidth, List<PileVertex> into)
    {
        var vertices = into;
        if (segment.isEmpty) return 0;
        var before = vertices.Count;
        for (int boundary = segment.lowerBound; boundary <= segment.upperBound; boundary++)
        {
            float? left = boundary - 1 >= segment.lowerBound ? heights[boundary - 1] : null;
            float? right = boundary < segment.upperBound ? heights[boundary] : null;
            float h = (left, right) switch
            {
                ({ } l, { } r) => (l + r) / 2,
                ({ } l, null) => l,
                (null, { } r) => r,
                _ => 0,
            };
            var x = originX + (float)boundary * cellWidth;
            vertices.Add(new PileVertex(x: x, y: baselineY - shadowDepth, localY: -shadowDepth, height: h));
            vertices.Add(new PileVertex(x: x, y: baselineY + h + feather, localY: h + feather, height: h));
        }
        return vertices.Count - before;
    }
}

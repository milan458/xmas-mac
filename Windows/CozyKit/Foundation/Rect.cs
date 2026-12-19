namespace CozyKit;

/// Swift's `CGSize`.
public record struct Size(double width, double height)
{
    public static Size zero => default;
}

/// Swift's `CGRect`, in global coordinates with y up, as on the Mac. Only what CozyKit uses.
/// Like CGRect, a rect with a negative size is standardised by min/max.
public record struct Rect(double x, double y, double width, double height)
{
    public Rect(Double2 origin, Size size) : this(origin.x, origin.y, size.width, size.height) { }

    public static Rect zero => default;
    /// `CGRect.null`: the empty rect that `union` ignores.
    public static Rect @null => new(double.PositiveInfinity, double.PositiveInfinity, 0, 0);
    public bool isNull => double.IsPositiveInfinity(x) || double.IsPositiveInfinity(y);

    public Double2 origin => new(x, y);
    public Size size => new(width, height);
    public double minX => Math.Min(x, x + width);
    public double maxX => Math.Max(x, x + width);
    public double midX => x + width / 2;
    public double minY => Math.Min(y, y + height);
    public double maxY => Math.Max(y, y + height);
    public double midY => y + height / 2;
    /// `CGRect.isEmpty`: null, or zero width or height.
    public bool isEmpty => isNull || width == 0 || height == 0;

    public Rect standardized => new(minX, minY, Math.Abs(width), Math.Abs(height));

    /// `CGRect.contains(CGPoint)`: min edges in, max edges out.
    public bool contains(Double2 p) => !isNull && p.x >= minX && p.x < maxX && p.y >= minY && p.y < maxY;
    public bool contains(Rect r) => !isNull && !r.isNull && r.minX >= minX && r.maxX <= maxX && r.minY >= minY && r.maxY <= maxY;

    public bool intersects(Rect r) => !intersection(r).isNull;

    public Rect intersection(Rect r)
    {
        if (isNull || r.isNull) return @null;
        double x0 = Math.Max(minX, r.minX), x1 = Math.Min(maxX, r.maxX);
        double y0 = Math.Max(minY, r.minY), y1 = Math.Min(maxY, r.maxY);
        if (x0 > x1 || y0 > y1) return @null;
        // CGRect treats rects that only touch as not intersecting unless one has zero size.
        if ((x0 == x1 || y0 == y1) && !(width == 0 || height == 0 || r.width == 0 || r.height == 0)) return @null;
        return new(x0, y0, x1 - x0, y1 - y0);
    }

    public Rect union(Rect r)
    {
        if (isNull) return r;
        if (r.isNull) return this;
        double x0 = Math.Min(minX, r.minX), y0 = Math.Min(minY, r.minY);
        return new(x0, y0, Math.Max(maxX, r.maxX) - x0, Math.Max(maxY, r.maxY) - y0);
    }

    public Rect insetBy(double dx, double dy)
    {
        var s = standardized;
        var r = new Rect(s.x + dx, s.y + dy, s.width - 2 * dx, s.height - 2 * dy);
        return r.width < 0 || r.height < 0 ? @null : r;
    }

    public Rect offsetBy(double dx, double dy) => new(x + dx, y + dy, width, height);
}

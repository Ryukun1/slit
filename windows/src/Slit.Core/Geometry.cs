namespace Slit.Core;

/// <summary>
/// A point in overlay coordinates: device-independent units from the top-left
/// corner of the monitor a session is on, y growing downwards.
/// </summary>
public readonly record struct PointD(double X, double Y);

public readonly record struct SizeD(double Width, double Height);

/// <summary>An axis-aligned rectangle in overlay coordinates.</summary>
public readonly record struct RectD(double X, double Y, double Width, double Height)
{
    public double MinX => X;
    public double MinY => Y;
    public double MaxX => X + Width;
    public double MaxY => Y + Height;
    public double MidX => X + Width / 2;
    public double MidY => Y + Height / 2;
    public PointD Center => new(MidX, MidY);

    public static RectD FromEdges(double left, double top, double right, double bottom) =>
        new(left, top, right - left, bottom - top);

    /// <summary>True for points inside, including the top and left edges only.</summary>
    public bool Contains(PointD point) =>
        point.X >= MinX && point.X < MaxX && point.Y >= MinY && point.Y < MaxY;

    public RectD Union(RectD other) => FromEdges(
        Math.Min(MinX, other.MinX), Math.Min(MinY, other.MinY),
        Math.Max(MaxX, other.MaxX), Math.Max(MaxY, other.MaxY));

    /// <summary>The shared area, or null when the two do not meet.</summary>
    public RectD? Intersection(RectD other)
    {
        var left = Math.Max(MinX, other.MinX);
        var top = Math.Max(MinY, other.MinY);
        var right = Math.Min(MaxX, other.MaxX);
        var bottom = Math.Min(MaxY, other.MaxY);
        return right < left || bottom < top ? null : FromEdges(left, top, right, bottom);
    }

    /// <summary>Shrinks every side by the given amounts; negative values grow it.</summary>
    public RectD Inset(double dx, double dy) => new(X + dx, Y + dy, Width - dx * 2, Height - dy * 2);

    /// <summary>Distance from a point to the nearest edge; zero inside.</summary>
    public double DistanceTo(PointD point)
    {
        var dx = Math.Max(Math.Max(MinX - point.X, 0), point.X - MaxX);
        var dy = Math.Max(Math.Max(MinY - point.Y, 0), point.Y - MaxY);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>The rectangle enclosing all of <paramref name="rects"/>; empty for none.</summary>
    public static RectD UnionAll(IEnumerable<RectD> rects)
    {
        RectD? result = null;
        foreach (var rect in rects)
        {
            result = result is { } current ? current.Union(rect) : rect;
        }
        return result ?? default;
    }

    /// <summary>Linear blend from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static RectD Lerp(RectD from, RectD to, double progress) => new(
        from.X + (to.X - from.X) * progress,
        from.Y + (to.Y - from.Y) * progress,
        from.Width + (to.Width - from.Width) * progress,
        from.Height + (to.Height - from.Height) * progress);
}

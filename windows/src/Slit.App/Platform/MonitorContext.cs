using System;
using System.Runtime.InteropServices;
using Slit.App.Native;
using Slit.Core;

namespace Slit.App.Platform;

/// <summary>A rectangle in real screen pixels, across all monitors.</summary>
internal readonly record struct RectPx(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;

    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

    /// <summary>The shared area, or null when the two do not overlap.</summary>
    public RectPx? Intersect(RectPx other)
    {
        var left = Math.Max(Left, other.Left);
        var top = Math.Max(Top, other.Top);
        var right = Math.Min(Right, other.Right);
        var bottom = Math.Min(Bottom, other.Bottom);
        return right <= left || bottom <= top ? null : new RectPx(left, top, right - left, bottom - top);
    }
}

/// <summary>
/// The monitor a session is on, and the conversion between real screen pixels
/// and overlay coordinates: device-independent units from that monitor's
/// top-left corner, which is what the overlay window draws in and what all of
/// Slit's layout rules are written in.
/// </summary>
internal sealed record MonitorContext(IntPtr Handle, RectPx Bounds, double Scale)
{
    private const double BaseDpi = 96;

    /// <summary>The monitor under (or nearest to) a screen pixel.</summary>
    public static MonitorContext FromPoint(int x, int y)
    {
        var handle = NativeMethods.MonitorFromPoint(
            new NativeMethods.POINT { X = x, Y = y }, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var info = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(handle, ref info))
        {
            throw new InvalidOperationException($"Windows gave no information for the monitor at {x},{y}.");
        }

        var hasDpi = NativeMethods.GetDpiForMonitor(
            handle, NativeMethods.MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0 && dpiX > 0;
        var bounds = new RectPx(
            info.rcMonitor.Left, info.rcMonitor.Top,
            info.rcMonitor.Right - info.rcMonitor.Left, info.rcMonitor.Bottom - info.rcMonitor.Top);
        return new MonitorContext(handle, bounds, hasDpi ? dpiX / BaseDpi : 1.0);
    }

    public PointD ToLocal(int x, int y) => new((x - Bounds.Left) / Scale, (y - Bounds.Top) / Scale);

    public RectD ToLocal(RectPx rect) => new(
        (rect.Left - Bounds.Left) / Scale, (rect.Top - Bounds.Top) / Scale,
        rect.Width / Scale, rect.Height / Scale);

    /// <summary>An overlay rectangle in real screen pixels (not rounded).</summary>
    public RectD ToScreen(RectD rect) => new(
        rect.X * Scale + Bounds.Left, rect.Y * Scale + Bounds.Top,
        rect.Width * Scale, rect.Height * Scale);
}

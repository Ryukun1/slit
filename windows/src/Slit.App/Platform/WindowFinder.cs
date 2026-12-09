using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Slit.App.Native;

namespace Slit.App.Platform;

/// <summary>Finds the window the pointer is over.</summary>
internal static class WindowFinder
{
    private const int ClassNameCapacity = 256;

    /// <summary>The desktop itself: wallpaper and icons, not a window to read.</summary>
    private static readonly string[] DesktopClasses = ["Progman", "WorkerW"];

    /// <summary>
    /// Frame of the topmost window under a screen pixel, or null over the
    /// desktop. It is the window under the pointer, not the focused one:
    /// Ctrl+click works on background windows too.
    ///
    /// Slit's overlay is never returned: it lets the pointer through, so
    /// Windows does not count it as being under the pointer.
    /// </summary>
    public static RectPx? FrameAt(int x, int y)
    {
        var hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT { X = x, Y = y });
        if (hit == IntPtr.Zero) return null;

        var root = NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT);
        if (root == IntPtr.Zero) return null;

        var className = new StringBuilder(ClassNameCapacity);
        _ = NativeMethods.GetClassName(root, className, className.Capacity);
        if (DesktopClasses.Contains(className.ToString())) return null;

        // The visible frame, without the invisible resize border Windows
        // adds around a window's reported rectangle.
        var hasFrame = NativeMethods.DwmGetWindowAttribute(
            root, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
            out var frame, Marshal.SizeOf<NativeMethods.RECT>()) == 0;
        if (!hasFrame && !NativeMethods.GetWindowRect(root, out frame)) return null;

        var width = frame.Right - frame.Left;
        var height = frame.Bottom - frame.Top;
        return width > 0 && height > 0 ? new RectPx(frame.Left, frame.Top, width, height) : null;
    }
}

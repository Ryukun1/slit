using System;
using System.Runtime.InteropServices;
using Slit.App.Native;

namespace Slit.App.Platform;

/// <summary>Pixels copied off the screen: 4 bytes each, blue-green-red-unused.</summary>
internal sealed record CapturedImage(byte[] Bgra, int Width, int Height);

/// <summary>
/// Copies part of the screen into memory. Nothing is written to disk or sent
/// anywhere; the pixels go to the text recogniser and are then dropped.
///
/// Slit's own overlay never appears in a capture: its window is excluded from
/// screen capture altogether (see <c>OverlayWindow</c>).
/// </summary>
internal static class ScreenCapture
{
    private const int BitsPerPixel = 32;
    private const int BytesPerPixel = 4;

    /// <summary>
    /// Capture <paramref name="region"/> (real screen pixels).
    /// </summary>
    /// <param name="scale">
    /// Enlarges the result. Small text is recognised more reliably when it is
    /// captured larger than it is drawn.
    /// </param>
    /// <returns>The image, or null if the capture failed.</returns>
    public static CapturedImage? Region(RectPx region, double scale = 1)
    {
        if (region.Width <= 1 || region.Height <= 1 || scale <= 0) return null;

        var width = Math.Max(1, (int)Math.Round(region.Width * scale));
        var height = Math.Max(1, (int)Math.Round(region.Height * scale));

        var screen = NativeMethods.GetDC(IntPtr.Zero);
        if (screen == IntPtr.Zero)
        {
            Log.Error("Screen capture failed: no screen device context");
            return null;
        }

        var memory = IntPtr.Zero;
        var bitmap = IntPtr.Zero;
        var previous = IntPtr.Zero;
        try
        {
            memory = NativeMethods.CreateCompatibleDC(screen);
            var info = new NativeMethods.BITMAPINFO
            {
                bmiHeader = new NativeMethods.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
                    biWidth = width,
                    // Negative height: rows run top to bottom.
                    biHeight = -height,
                    biPlanes = 1,
                    biBitCount = BitsPerPixel,
                },
            };
            bitmap = NativeMethods.CreateDIBSection(screen, ref info, 0, out var bits, IntPtr.Zero, 0);
            if (memory == IntPtr.Zero || bitmap == IntPtr.Zero || bits == IntPtr.Zero)
            {
                Log.Error($"Screen capture failed: could not allocate a {width}x{height} bitmap");
                return null;
            }

            previous = NativeMethods.SelectObject(memory, bitmap);
            var isResized = width != region.Width || height != region.Height;
            NativeMethods.SetStretchBltMode(
                memory, isResized ? NativeMethods.HALFTONE : NativeMethods.COLORONCOLOR);
            NativeMethods.SetBrushOrgEx(memory, 0, 0, IntPtr.Zero);

            var copied = NativeMethods.StretchBlt(
                memory, 0, 0, width, height,
                screen, region.Left, region.Top, region.Width, region.Height,
                NativeMethods.SRCCOPY | NativeMethods.CAPTUREBLT);
            if (!copied)
            {
                Log.Error($"Screen capture failed: error {Marshal.GetLastWin32Error()}");
                return null;
            }

            var pixels = new byte[width * height * BytesPerPixel];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            return new CapturedImage(pixels, width, height);
        }
        finally
        {
            if (previous != IntPtr.Zero) NativeMethods.SelectObject(memory, previous);
            if (bitmap != IntPtr.Zero) NativeMethods.DeleteObject(bitmap);
            if (memory != IntPtr.Zero) NativeMethods.DeleteDC(memory);
            _ = NativeMethods.ReleaseDC(IntPtr.Zero, screen);
        }
    }
}

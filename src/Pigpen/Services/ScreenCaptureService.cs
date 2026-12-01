using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Pigpen.Interop;

namespace Pigpen.Services;

/// <summary>A frozen picture of every monitor, taken before the overlay appears.</summary>
/// <param name="Image">The whole virtual screen, in physical pixels.</param>
/// <param name="VirtualBounds">Where the virtual screen sits in desktop coordinates (can start at negative x/y).</param>
/// <param name="Monitors">Each monitor's bounds in physical desktop coordinates.</param>
public sealed record ScreenSnapshot(BitmapSource Image, Int32Rect VirtualBounds, IReadOnlyList<Int32Rect> Monitors)
{
    /// <summary>Crops a rectangle given in physical desktop coordinates.</summary>
    public BitmapSource Crop(Int32Rect desktopRect)
    {
        var local = new Int32Rect(
            desktopRect.X - VirtualBounds.X,
            desktopRect.Y - VirtualBounds.Y,
            desktopRect.Width,
            desktopRect.Height);

        // Clamp to the image so an off-by-one at a screen edge never throws.
        int x = Math.Clamp(local.X, 0, Image.PixelWidth - 1);
        int y = Math.Clamp(local.Y, 0, Image.PixelHeight - 1);
        int w = Math.Clamp(local.Width, 1, Image.PixelWidth - x);
        int h = Math.Clamp(local.Height, 1, Image.PixelHeight - y);

        var cropped = new CroppedBitmap(Image, new Int32Rect(x, y, w, h));
        cropped.Freeze();
        return cropped;
    }
}

internal static class ScreenCaptureService
{
    /// <summary>Captures all monitors at their native resolution with a single BitBlt.</summary>
    public static ScreenSnapshot Capture()
    {
        int x = Native.GetSystemMetrics(Native.SM_XVIRTUALSCREEN);
        int y = Native.GetSystemMetrics(Native.SM_YVIRTUALSCREEN);
        int w = Native.GetSystemMetrics(Native.SM_CXVIRTUALSCREEN);
        int h = Native.GetSystemMetrics(Native.SM_CYVIRTUALSCREEN);

        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
        IntPtr memDc = Native.CreateCompatibleDC(screenDc);
        IntPtr bitmap = Native.CreateCompatibleBitmap(screenDc, w, h);
        try
        {
            IntPtr old = Native.SelectObject(memDc, bitmap);
            Native.BitBlt(memDc, 0, 0, w, h, screenDc, x, y, Native.SRCCOPY);
            Native.SelectObject(memDc, old);

            var source = Imaging.CreateBitmapSourceFromHBitmap(
                bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();

            return new ScreenSnapshot(source, new Int32Rect(x, y, w, h), GetMonitors());
        }
        finally
        {
            Native.DeleteObject(bitmap);
            Native.DeleteDC(memDc);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public static IReadOnlyList<Int32Rect> GetMonitors()
    {
        var monitors = new List<Int32Rect>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr _, ref Native.RECT _, IntPtr _) =>
        {
            var info = new Native.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFO>() };
            if (Native.GetMonitorInfo(hMonitor, ref info))
            {
                var r = info.rcMonitor;
                monitors.Add(new Int32Rect(r.Left, r.Top, r.Width, r.Height));
            }
            return true;
        }, IntPtr.Zero);
        return monitors;
    }

    /// <summary>The work area (screen minus taskbar) of the monitor under the mouse, in physical desktop pixels.</summary>
    public static Int32Rect WorkAreaUnderCursor(out Native.POINT cursor)
    {
        Native.GetCursorPos(out cursor);
        var hMonitor = Native.MonitorFromPoint(cursor, Native.MONITOR_DEFAULTTONEAREST);
        var info = new Native.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFO>() };
        Native.GetMonitorInfo(hMonitor, ref info);
        var r = info.rcWork;
        return new Int32Rect(r.Left, r.Top, r.Width, r.Height);
    }
}

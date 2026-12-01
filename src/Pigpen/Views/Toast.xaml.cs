using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using Pigpen.Interop;
using Pigpen.Services;

namespace Pigpen.Views;

/// <summary>
/// Small pill near the cursor: fades in, holds, fades out. WS_EX_NOACTIVATE and WS_EX_TRANSPARENT
/// mean it never steals focus and clicks go straight through to whatever is underneath.
/// </summary>
public partial class Toast : Window
{
    private static Toast? _current;
    private readonly TimeSpan _hold;

    private Toast(string message, TimeSpan hold)
    {
        InitializeComponent();
        Message.Text = message;
        _hold = hold;
        SourceInitialized += (_, _) => MakeClickThrough();
        Loaded += (_, _) =>
        {
#if DEBUG
            if (_fixedAt is { } p)
            {
                Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, p.X, p.Y, 0, 0,
                    Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                return;
            }
#endif
            PositionNearCursor();
        };
        ContentRendered += (_, _) =>
        {
#if DEBUG
            if (_fixedAt is not null) return;
#endif
            Animate();
        };
    }

#if DEBUG
    private Native.POINT? _fixedAt;

    /// <summary>Debug builds only: a fully visible pill at a fixed physical position, for Store screenshots.</summary>
    internal static Toast ShowForScreenshot(string message, int x, int y)
    {
        var toast = new Toast(message, TimeSpan.Zero) { _fixedAt = new Native.POINT { X = x, Y = y } };
        toast.Opacity = 1;
        toast.Show();
        return toast;
    }
#endif

    /// <summary>Shows a pill; replaces any pill that's still visible.</summary>
    public static void ShowMessage(string message, double holdSeconds = 1.5)
    {
        _current?.Close();
        _current = new Toast(message, TimeSpan.FromSeconds(holdSeconds));
        _current.Closed += (s, _) => { if (ReferenceEquals(_current, s)) _current = null; };
        _current.Show();
    }

    /// <summary>Closes the visible pill, if any. Returns true if one was on screen.</summary>
    public static bool HideCurrent()
    {
        if (_current is null) return false;
        _current.Close();
        _current = null;
        return true;
    }

    private void MakeClickThrough()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var style = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        style |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED;
        Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, new IntPtr(style));
    }

    private void PositionNearCursor()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var work = ScreenCaptureService.WorkAreaUnderCursor(out var cursor);

        // Move onto the cursor's monitor first so the DPI (and therefore our physical size) is right.
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, cursor.X, cursor.Y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        UpdateLayout();

        double scale = Native.GetDpiForWindow(hwnd) / 96.0;
        int width = (int)Math.Ceiling(ActualWidth * scale);
        int height = (int)Math.Ceiling(ActualHeight * scale);
        int offset = (int)(8 * scale);

        // Below-right of the pointer, kept inside the work area.
        int x = cursor.X + offset;
        int y = cursor.Y + offset;
        if (x + width > work.X + work.Width) x = cursor.X - width - offset;
        if (y + height > work.Y + work.Height) y = cursor.Y - height - offset;
        x = Math.Clamp(x, work.X, Math.Max(work.X, work.X + work.Width - width));
        y = Math.Clamp(y, work.Y, Math.Max(work.Y, work.Y + work.Height - height));

        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    private void Animate()
    {
        var fade = new DoubleAnimationUsingKeyFrames();
        var fadeIn = TimeSpan.FromMilliseconds(150);
        var fadeOut = TimeSpan.FromMilliseconds(300);
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(fadeIn)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(fadeIn + _hold)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(fadeIn + _hold + fadeOut)));
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
    }
}

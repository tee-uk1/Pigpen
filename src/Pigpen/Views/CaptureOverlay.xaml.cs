using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Pigpen.Interop;
using Pigpen.Services;

namespace Pigpen.Views;

/// <summary>
/// Freeze-frame selection overlay. One window per monitor, each placed at that monitor's exact
/// physical bounds, so mixed-DPI setups map DIPs to pixels correctly on every screen.
/// </summary>
public partial class CaptureOverlay : Window
{
    private readonly Int32Rect _monitor; // physical desktop pixels
    private Point? _start;
    private Rect _selection = Rect.Empty;

    /// <summary>Raised once: a physical desktop rectangle, or null if cancelled.</summary>
    private event Action<Int32Rect?>? Finished;

    private CaptureOverlay(ScreenSnapshot snapshot, Int32Rect monitor, bool showHint)
    {
        InitializeComponent();
        _monitor = monitor;
        Frozen.Source = snapshot.Crop(monitor);
        Hint.Visibility = showHint ? Visibility.Visible : Visibility.Collapsed;

        SourceInitialized += (_, _) => PlaceOnMonitor();
        Loaded += (_, _) => UpdateDim();
        SizeChanged += (_, _) => UpdateDim();
        KeyDown += OnKeyDown;
        MouseLeftButtonDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseUp;
        MouseRightButtonUp += (_, _) => Finished?.Invoke(null);
    }

#if DEBUG
    /// <summary>Debug builds only: an overlay with a selection already drawn (in DIPs), for Store screenshots.</summary>
    internal static CaptureOverlay ForScreenshot(ScreenSnapshot snapshot, Int32Rect monitor, Rect selection)
    {
        var overlay = new CaptureOverlay(snapshot, monitor, showHint: false);
        overlay.Loaded += (_, _) =>
        {
            overlay._selection = selection;
            overlay.Selection.Visibility = Visibility.Visible;
            overlay.UpdateSelectionVisuals();
        };
        return overlay;
    }
#endif

    /// <summary>
    /// Shows an overlay on every monitor and waits for the user to drag a rectangle.
    /// Returns the selection in physical desktop pixels, or null if cancelled.
    /// </summary>
    public static Task<Int32Rect?> SelectAsync(ScreenSnapshot snapshot)
    {
        var tcs = new TaskCompletionSource<Int32Rect?>();
        var overlays = new List<CaptureOverlay>();
        ScreenCaptureService.WorkAreaUnderCursor(out var cursor);

        void Finish(Int32Rect? result)
        {
            if (tcs.Task.IsCompleted) return;
            foreach (var o in overlays) o.Close();
            tcs.TrySetResult(result);
        }

        void CheckStillActive()
        {
            // If focus went to another app (Alt+Tab, Win key), cancel rather than strand the overlay.
            Application.Current.Dispatcher.BeginInvoke(() =>
            {
                if (!tcs.Task.IsCompleted && !overlays.Any(o => o.IsActive))
                    Finish(null);
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        CaptureOverlay? underCursor = null;
        foreach (var monitor in snapshot.Monitors)
        {
            bool containsCursor = cursor.X >= monitor.X && cursor.X < monitor.X + monitor.Width
                && cursor.Y >= monitor.Y && cursor.Y < monitor.Y + monitor.Height;
            var overlay = new CaptureOverlay(snapshot, monitor, containsCursor);
            overlay.Finished += Finish;
            overlays.Add(overlay);
            if (containsCursor) underCursor = overlay;
        }

        foreach (var o in overlays) o.Show();
        foreach (var o in overlays) o.Deactivated += (_, _) => CheckStillActive();

        var focus = underCursor ?? overlays.FirstOrDefault();
        if (focus is not null)
        {
            focus.Activate();
            Native.SetForegroundWindow(new WindowInteropHelper(focus).Handle);
            focus.Focus();
        }
        else
        {
            Finish(null);
        }

        return tcs.Task;
    }

    private void PlaceOnMonitor()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        // Twice on purpose: the first move may cross a DPI boundary and make WPF rescale the window;
        // the second lands exactly on the monitor's physical bounds at the new DPI.
        for (int i = 0; i < 2; i++)
        {
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, _monitor.X, _monitor.Y, _monitor.Width, _monitor.Height,
                Native.SWP_NOACTIVATE);
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Finished?.Invoke(null);
        }
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _start = e.GetPosition(Root);
        _selection = new Rect(_start.Value, new Size(0, 0));
        Hint.Visibility = Visibility.Collapsed;
        Selection.Visibility = Visibility.Visible;
        CaptureMouse();
        UpdateSelectionVisuals();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_start is null) return;
        var p = ClampToWindow(e.GetPosition(Root));
        _selection = new Rect(_start.Value, p);
        UpdateSelectionVisuals();
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_start is null) return;
        ReleaseMouseCapture();
        var p = ClampToWindow(e.GetPosition(Root));
        _selection = new Rect(_start.Value, p);
        _start = null;
        Finished?.Invoke(ToPhysical(_selection));
    }

    private Point ClampToWindow(Point p) =>
        new(Math.Clamp(p.X, 0, Root.ActualWidth), Math.Clamp(p.Y, 0, Root.ActualHeight));

    /// <summary>DIPs inside this window -> physical desktop pixels, using this monitor's real scale.</summary>
    private Int32Rect ToPhysical(Rect r)
    {
        double sx = Root.ActualWidth > 0 ? _monitor.Width / Root.ActualWidth : 1;
        double sy = Root.ActualHeight > 0 ? _monitor.Height / Root.ActualHeight : 1;
        int left = (int)Math.Floor(r.Left * sx);
        int top = (int)Math.Floor(r.Top * sy);
        int right = (int)Math.Ceiling(r.Right * sx);
        int bottom = (int)Math.Ceiling(r.Bottom * sy);
        return new Int32Rect(_monitor.X + left, _monitor.Y + top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    private void UpdateSelectionVisuals()
    {
        Canvas_SetRect(Selection, _selection);
        UpdateDim();
    }

    private static void Canvas_SetRect(FrameworkElement element, Rect r)
    {
        System.Windows.Controls.Canvas.SetLeft(element, r.X);
        System.Windows.Controls.Canvas.SetTop(element, r.Y);
        element.Width = r.Width;
        element.Height = r.Height;
    }

    private void UpdateDim()
    {
        var full = new RectangleGeometry(new Rect(0, 0, Root.ActualWidth, Root.ActualHeight));
        Dim.Data = _selection.IsEmpty || _selection.Width < 1 || _selection.Height < 1
            ? full
            : new CombinedGeometry(GeometryCombineMode.Exclude, full, new RectangleGeometry(_selection));
    }
}

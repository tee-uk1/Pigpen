#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Pigpen.Interop;
using Pigpen.Services;
using Pigpen.Views;

namespace Pigpen.Debugging;

/// <summary>
/// Debug builds only: renders the Microsoft Store screenshots on the primary monitor, using
/// made-up sample content and a throwaway data folder, then exits. Run:
/// <c>Pigpen.exe --store-screenshots &lt;folder&gt;</c>. Don't touch the mouse or keyboard while it runs.
/// </summary>
internal static class StoreScreenshots
{
    private const string RecipeTitle = "Oat and honey loaf";

    private static readonly string[] RecipeSteps =
    [
        "Warm the milk until it feels like bathwater, then stir in the honey and the yeast. Leave it for ten minutes, until the top turns foamy and the kitchen starts to smell like a bakery.",
        "Mix the flour, oats and salt in a big bowl. Pour in the milk, add the soft butter and bring everything together into a shaggy dough. Knead for eight minutes, until it springs back when you poke it.",
        "Cover the bowl and leave it somewhere cosy for an hour. Shape the dough into a log, drop it into a greased tin and bake at 190°C for thirty-five minutes.",
    ];

    private static readonly Color Ink = Color.FromRgb(0x2E, 0x26, 0x20);
    private static readonly Color Faint = Color.FromRgb(0x8A, 0x7E, 0x72);

    public static async Task RunAsync(App app, string outDir)
    {
        var monitor = ScreenCaptureService.GetMonitors()
            .First(m => m.X <= 0 && m.Y <= 0 && m.X + m.Width > 0 && m.Y + m.Height > 0); // primary contains (0,0)

        app.Settings.Update(s =>
        {
            s.Theme = ThemePreference.Light;
            s.WelcomeShown = true;
            s.HistoryAsked = true;
            s.HistoryEnabled = true;
            s.SoundEnabled = true;
        });
        app.Theme.Apply(ThemePreference.Light);

        var light = Backdrop(app, "Color.Hay", "Color.Straw");
        var dark = Backdrop(app, "Color.StyBrown", "Color.StyBrownSunken");

        var stage = new Stage(monitor);
        stage.Show();

        // 1. The overlay mid-drag over a recipe page.
        var (paper, steps) = BuildRecipePage();
        stage.SetScene(Centered(paper), light);
        await Settle();
        var stepsBounds = Bounds(steps, stage.Root);
        // A little room above and to the sides; barely any below, so the box doesn't clip the next line.
        var selection = new Rect(stepsBounds.X - 18, stepsBounds.Y - 12, stepsBounds.Width + 36, stepsBounds.Height + 4);
        var snapshot = ScreenCaptureService.Capture();
        var overlay = CaptureOverlay.ForScreenshot(snapshot, monitor, selection);
        overlay.Show();
        await Settle();
        Save(monitor, outDir, "1-drag-a-box.png");
        overlay.Close();

        // 2. Real OCR of that same selection, shown pasted into a note with the pill beside it.
        double scale = monitor.Width / stage.Root.ActualWidth;
        var physical = new Int32Rect(
            monitor.X + (int)Math.Floor(selection.X * scale), monitor.Y + (int)Math.Floor(selection.Y * scale),
            (int)Math.Ceiling(selection.Width * scale), (int)Math.Ceiling(selection.Height * scale));
        var text = TextCleanup.Clean(await app.Ocr.RecognizeAsync(snapshot.Crop(physical)));
        int words = TextCleanup.CountWords(text);

        var (paper2, _) = BuildRecipePage();
        var (note, noteText) = BuildNote(text);
        var pair = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        pair.Children.Add(paper2);
        pair.Children.Add(new Border { Width = 64 });
        pair.Children.Add(note);
        stage.SetScene(pair, light);
        await Settle();
        var textBounds = Bounds(noteText, stage.Root);
        var pill = Toast.ShowForScreenshot(L.Format("Pill_CopiedWords", words),
            monitor.X + (int)((textBounds.Left - 12) * scale),
            monitor.Y + (int)((textBounds.Bottom + 8) * scale));
        await Settle();
        Save(monitor, outDir, "2-copied.png");
        pill.Close();

        // 3. History, light mode, with sample entries.
        var now = DateTimeOffset.UtcNow;
        app.History.AddForScreenshot(text, now.AddMinutes(-2));
        app.History.AddForScreenshot("Order PG-48213\nDelivery: Thursday, 10:00 to 12:00", now.AddMinutes(-47));
        app.History.AddForScreenshot("The meeting has moved to Room 4B on the second floor. Bring the printed agenda and a charger.", now.AddDays(-1).AddHours(-3));
        app.History.AddForScreenshot("Tyre pressure: 2.2 bar front, 2.4 bar rear", now.AddDays(-2).AddHours(-1));
        app.History.AddForScreenshot("Water the tomatoes every other evening and pinch out the side shoots once a week.", now.AddDays(-4));
        stage.SetScene(null, light);
        await ShowWindow(new HistoryWindow(app.History, app.Settings) { Width = 640, Height = 780 }, stage, monitor, outDir, "3-history.png");

        // 4. Settings, dark mode.
        app.Settings.Update(s => s.Theme = ThemePreference.Dark);
        app.Theme.Apply(ThemePreference.Dark);
        stage.SetScene(null, dark);
        var settings = new SettingsWindow(app.Settings) { Width = 620, Height = 940 };
        await ShowWindow(settings, stage, monitor, outDir, "4-settings-dark.png", () => settings.ShowStartupOffForScreenshot());

        // 5. Welcome, light mode.
        app.Settings.Update(s => s.Theme = ThemePreference.Light);
        app.Theme.Apply(ThemePreference.Light);
        stage.SetScene(null, light);
        await ShowWindow(new WelcomeWindow(app.Settings), stage, monitor, outDir, "5-welcome.png");

        stage.Close();
    }

    private static async Task ShowWindow(Window window, Stage stage, Int32Rect monitor, string outDir, string name, Action? afterLoad = null)
    {
        window.Owner = stage; // owned windows always sit above their (topmost) owner
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.Show();
        await Settle();
        if (afterLoad is not null)
        {
            afterLoad();
            await Settle(300);
        }
        Save(monitor, outDir, name);
        window.Close();
    }

    private static (Border Page, FrameworkElement Steps) BuildRecipePage()
    {
        var serif = new FontFamily("Georgia");
        TextBlock Para(string text) => new()
        {
            Text = text, FontFamily = serif, FontSize = 21, LineHeight = 33,
            TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Ink), Margin = new Thickness(0, 0, 0, 18),
        };

        var steps = new StackPanel();
        steps.Children.Add(Para(RecipeSteps[0]));
        steps.Children.Add(Para(RecipeSteps[1]));

        var page = new StackPanel();
        page.Children.Add(new TextBlock { Text = "Page 2", FontFamily = serif, FontSize = 14, Foreground = new SolidColorBrush(Faint), Margin = new Thickness(0, 0, 0, 18) });
        page.Children.Add(new TextBlock { Text = RecipeTitle, FontFamily = serif, FontSize = 34, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Ink), Margin = new Thickness(0, 0, 0, 22) });
        page.Children.Add(steps);
        page.Children.Add(Para(RecipeSteps[2]));

        var paper = new Border
        {
            Width = 760,
            Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFD, 0xF8)),
            Padding = new Thickness(60, 52, 60, 40),
            CornerRadius = new CornerRadius(4),
            Child = page,
            Effect = new DropShadowEffect { Color = Ink, Opacity = 0.22, BlurRadius = 32, ShadowDepth = 6, Direction = 270 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        return (paper, steps);
    }

    private static (Border Note, TextBlock Text) BuildNote(string text)
    {
        var font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        var body = new TextBlock
        {
            Text = text, FontFamily = font, FontSize = 17, LineHeight = 27,
            TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Ink),
        };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "My notes", FontFamily = font, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Faint), Margin = new Thickness(0, 0, 0, 16) });
        stack.Children.Add(body);
        var note = new Border
        {
            Width = 700,
            MinHeight = 420,
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xE6, 0xDC, 0xCD)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(36, 28, 36, 28),
            Child = stack,
            Effect = new DropShadowEffect { Color = Ink, Opacity = 0.18, BlurRadius = 28, ShadowDepth = 5, Direction = 270 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        return (note, body);
    }

    private static Grid Centered(UIElement child)
    {
        var grid = new Grid();
        grid.Children.Add(child);
        return grid;
    }

    private static Brush Backdrop(App app, string from, string to) =>
        new LinearGradientBrush((Color)app.FindResource(from), (Color)app.FindResource(to), new Point(0, 0), new Point(1, 1));

    private static Rect Bounds(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    private static async Task Settle(int ms = 900)
    {
        await Task.Delay(ms);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static void Save(Int32Rect monitor, string outDir, string name)
    {
        var image = ScreenCaptureService.Capture().Crop(monitor);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(outDir, name));
        encoder.Save(file);
    }

    /// <summary>A borderless, topmost window covering the whole monitor: the "desk" the shots are taken on.</summary>
    private sealed class Stage : Window
    {
        public Grid Root { get; } = new();

        public Stage(Int32Rect monitor)
        {
            ThemeMode = ThemeMode.None;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            UseLayoutRounding = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 0; Top = 0; Width = 200; Height = 200;
            Content = Root;
            SourceInitialized += (_, _) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                for (int i = 0; i < 2; i++) // twice: the first move can change DPI
                    Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, monitor.X, monitor.Y, monitor.Width, monitor.Height, 0);
            };
        }

        public void SetScene(UIElement? content, Brush background)
        {
            Root.Children.Clear();
            Root.Background = background;
            if (content is not null) Root.Children.Add(content);
        }
    }
}
#endif

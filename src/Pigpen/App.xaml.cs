using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using H.NotifyIcon;
using Pigpen.Services;
using Pigpen.Views;

namespace Pigpen;

/// <summary>
/// Tray app entry point. Single instance: launching Pigpen again (e.g. clicking the pinned taskbar
/// icon) signals the running copy to start a grab, then exits.
/// </summary>
public partial class App : Application
{
    private const string MutexName = @"Local\Pigpen.SingleInstance.5f2c9a";
    private const string GrabSignalName = @"Local\Pigpen.GrabSignal.5f2c9a";

    private Mutex? _singleInstance;
    private EventWaitHandle? _grabSignal;
    private RegisteredWaitHandle? _grabWait;
    private TaskbarIcon? _tray;
    private MenuItem? _pauseItem;
    private DispatcherTimer? _pruneTimer;
    private SettingsWindow? _settingsWindow;
    private HistoryWindow? _historyWindow;

    public static App Instance => (App)Current;

    public SettingsStore Settings { get; } = new();
    public HistoryStore History { get; } = new();
    public ThemeService Theme { get; } = new();
    public SoundService Sound { get; } = new();
    public OcrService Ocr { get; } = new();
    public HotkeyService Hotkeys { get; private set; } = null!;
    public GrabController Grabber { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
#if DEBUG
        // Debug builds only: "Pigpen.exe --store-screenshots <folder>" renders the Store screenshots and exits.
        int shots = Array.IndexOf(e.Args, "--store-screenshots");
        if (shots >= 0)
        {
            var outDir = shots + 1 < e.Args.Length ? e.Args[shots + 1] : System.IO.Path.GetFullPath("store-screenshots");
            System.IO.Directory.CreateDirectory(outDir);
            var dataDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PigpenScreenshots-" + Guid.NewGuid().ToString("N"));
            AppPaths.OverrideFolder = dataDir;
            base.OnStartup(e);
            Settings.Load();
            LoadResources();
            Grabber = new GrabController(Settings, History, Ocr, Sound);
            Hotkeys = new HotkeyService();
            Dispatcher.InvokeAsync(async () =>
            {
                try { await Debugging.StoreScreenshots.RunAsync(this, outDir); }
                catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "error.txt"), ex.ToString()); }
                finally
                {
                    try { System.IO.Directory.Delete(dataDir, recursive: true); } catch (Exception) { }
                    Shutdown();
                }
            });
            return;
        }
#endif
        _singleInstance = new Mutex(initiallyOwned: true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            SignalRunningInstance();
            Shutdown();
            return;
        }

        // The running copy listens for "grab now" from later launches.
        _grabSignal = new EventWaitHandle(false, EventResetMode.AutoReset, GrabSignalName);
        _grabWait = ThreadPool.RegisterWaitForSingleObject(_grabSignal,
            (_, _) => Dispatcher.InvokeAsync(() => _ = Grabber.StartAsync(delayMs: 150)),
            null, Timeout.Infinite, executeOnlyOnce: false);

        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        Settings.Load();
        LoadResources();

        Grabber = new GrabController(Settings, History, Ocr, Sound);
        Hotkeys = new HotkeyService();
        Hotkeys.Pressed += (_, _) => _ = Grabber.StartAsync();
        Hotkeys.SystemThemeMayHaveChanged += (_, _) => Theme.OnSystemSettingChanged();

        CreateTray();
        Settings.Changed += (_, _) => UpdateTrayState();

        History.Prune(Settings.Current.HistoryRetentionDays);
        _pruneTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        _pruneTimer.Tick += (_, _) => History.Prune(Settings.Current.HistoryRetentionDays);
        _pruneTimer.Start();

        bool hotkeyOk = Hotkeys.TryRegister(Settings.Current.ParsedHotkey);
        UpdateTrayState();

        // Warm up the OCR engine so the first grab is fast.
        Dispatcher.InvokeAsync(() => _ = Ocr.IsAvailable, DispatcherPriority.ApplicationIdle);

        // Launching Pigpen only starts it in the tray; a grab needs the hotkey, the tray icon or a second launch.
        // First run: the welcome comes first, and a taken hotkey is dealt with once it closes.
        if (!Settings.Current.WelcomeShown)
        {
            var welcome = new WelcomeWindow(Settings);
            if (!hotkeyOk) welcome.Closed += (_, _) => PromptForNewHotkey();
            welcome.Show();
        }
        else if (!hotkeyOk)
        {
            PromptForNewHotkey();
        }
    }

    /// <summary>The saved hotkey is owned by another app: say so, then open the picker.</summary>
    private void PromptForNewHotkey()
    {
        var taken = Settings.Current.ParsedHotkey;
        Toast.ShowMessage(L.Format("Pill_HotkeyTaken", taken), 3);
        ShowSettings(focusHotkey: true, message: L.Format("Settings_HotkeyTaken", taken));
    }

    private static void SignalRunningInstance()
    {
        // This launch (e.g. a taskbar click) holds the foreground rights; hand them to the running
        // copy so its overlay can take keyboard focus and Esc works.
        Interop.Native.AllowSetForegroundWindow(Interop.Native.ASFW_ANY);

        // The first copy may still be starting up; give it a moment to create the signal.
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if (EventWaitHandle.TryOpenExisting(GrabSignalName, out var signal))
            {
                using (signal) signal.Set();
                return;
            }
            Thread.Sleep(100);
        }
    }

    private void LoadResources()
    {
        // Order matters: Fluent controls first (via ThemeMode), then the brand palette,
        // then the light/dark semantic brushes, then shared styles that build on Fluent.
        Theme.Apply(Settings.Current.Theme);
        var merged = Resources.MergedDictionaries;
        // Just before the light/dark dictionary that Theme.Apply added last.
        merged.Insert(Math.Max(0, merged.Count - 1), new ResourceDictionary { Source = new Uri("/Pigpen;component/Themes/Brand.xaml", UriKind.Relative) });
        merged.Add(new ResourceDictionary { Source = new Uri("/Pigpen;component/Themes/Styles.xaml", UriKind.Relative) });

        // Point Fluent's accent colours at the brand pinks (so checkboxes and focus rings aren't Windows blue).
        // Done in code because WPF can't load x:Static-keyed StaticResource aliases from BAML.
        System.Windows.Media.Color Brand(string key) => (System.Windows.Media.Color)FindResource(key);
        Resources[SystemColors.AccentColorKey] = Brand("Color.DeepPink");
        Resources[SystemColors.AccentColorDark1Key] = Brand("Color.DeepPink");
        Resources[SystemColors.AccentColorDark2Key] = Brand("Color.DeepPinkDark");
        Resources[SystemColors.AccentColorDark3Key] = Brand("Color.DeepPinkDarker");
        Resources[SystemColors.AccentColorLight1Key] = Brand("Color.PinkLight");
        Resources[SystemColors.AccentColorLight2Key] = Brand("Color.SnoutPink");
        Resources[SystemColors.AccentColorLight3Key] = Brand("Color.PinkLightest");
    }

    private void CreateTray()
    {
        var menu = new ContextMenu();

        var grab = new MenuItem { Header = L.Get("Tray_Grab"), FontWeight = FontWeights.SemiBold };
        grab.Click += (_, _) => _ = Grabber.StartAsync(delayMs: 200);

        var history = new MenuItem { Header = L.Get("Tray_History") };
        history.Click += (_, _) => ShowHistory();

        _pauseItem = new MenuItem { Header = L.Get("Tray_PauseHistory"), IsCheckable = true };
        _pauseItem.Click += (_, _) => Settings.Update(s => s.HistoryPaused = _pauseItem.IsChecked);

        var settings = new MenuItem { Header = L.Get("Tray_Settings") };
        settings.Click += (_, _) => ShowSettings();

        var quit = new MenuItem { Header = L.Get("Tray_Quit") };
        quit.Click += (_, _) => Shutdown();

        menu.Items.Add(grab);
        menu.Items.Add(new Separator());
        menu.Items.Add(history);
        menu.Items.Add(_pauseItem);
        menu.Items.Add(settings);
        menu.Items.Add(new Separator());
        menu.Items.Add(quit);

        _tray = new TaskbarIcon
        {
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Pigpen;component/Assets/Pigpen.ico")),
            ContextMenu = menu,
            NoLeftClickDelay = true,
        };
        _tray.TrayLeftMouseUp += (_, _) => _ = Grabber.StartAsync(delayMs: 150);
        _tray.ForceCreate(enablesEfficiencyMode: false);
    }

    private void UpdateTrayState()
    {
        if (_tray is null || _pauseItem is null) return;
        var s = Settings.Current;
        _pauseItem.IsEnabled = s.HistoryEnabled;
        _pauseItem.IsChecked = s.HistoryEnabled && s.HistoryPaused;
        // Only advertise a hotkey that is actually registered.
        _tray.ToolTipText = Hotkeys.Current is { } hotkey
            ? L.Format("Tray_Tooltip", hotkey)
            : L.Get("Tray_TooltipNoHotkey");
    }

    public void ShowSettings(bool focusHotkey = false, string? message = null)
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(Settings);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        BringToFront(_settingsWindow);
        if (focusHotkey) _settingsWindow.FocusHotkey(message);
    }

    public void ShowHistory()
    {
        if (_historyWindow is null)
        {
            _historyWindow = new HistoryWindow(History, Settings);
            _historyWindow.Closed += (_, _) => _historyWindow = null;
            _historyWindow.Show();
        }
        BringToFront(_historyWindow);
    }

    private static void BringToFront(Window window)
    {
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    /// <summary>Called while the hotkey picker has focus, so the current combination reaches it.</summary>
    public void SuspendHotkey() => Hotkeys.Unregister();

    public void ResumeHotkey()
    {
        Hotkeys.TryRegister(Settings.Current.ParsedHotkey);
        UpdateTrayState();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Keep the tray app alive; a single failed action shouldn't take it down.
        System.Diagnostics.Debug.WriteLine(e.Exception);
#if DEBUG
        // Debug builds only: a local crash log to make development easier. Release builds write nothing.
        try { System.IO.File.AppendAllText(System.IO.Path.Combine(AppPaths.DataFolder, "debug.log"), $"{DateTime.Now:O}\n{e.Exception}\n\n"); }
        catch (Exception) { }
#endif
        e.Handled = true;
        try { Toast.ShowMessage(L.Get("Pill_Error")); }
        catch (Exception) { /* resources may not be loaded yet */ }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _pruneTimer?.Stop();
        _grabWait?.Unregister(null);
        _grabSignal?.Dispose();
        Hotkeys?.Dispose();
        _tray?.Dispose();
        Sound.Dispose();
        if (_singleInstance is not null)
        {
            try { _singleInstance.ReleaseMutex(); } catch (ApplicationException) { }
            _singleInstance.Dispose();
        }
        base.OnExit(e);
    }
}

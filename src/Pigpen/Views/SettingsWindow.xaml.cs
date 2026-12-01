using System.Windows;
using System.Windows.Controls;
using Pigpen.Services;

namespace Pigpen.Views;

/// <summary>Settings apply as soon as they change; there is no Save button.</summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsStore _settings;
    private bool _loading = true;

    public SettingsWindow(SettingsStore settings)
    {
        InitializeComponent();
        _settings = settings;

        ThemeCombo.ItemsSource = new[]
        {
            new Choice<ThemePreference>(ThemePreference.System, L.Get("Theme_System")),
            new Choice<ThemePreference>(ThemePreference.Light, L.Get("Theme_Light")),
            new Choice<ThemePreference>(ThemePreference.Dark, L.Get("Theme_Dark")),
        };
        RetentionCombo.ItemsSource = AppSettings.RetentionChoices
            .Select(d => new Choice<int>(d, L.Get($"Retention_{d}")))
            .ToArray();

        HotkeyPicker.HotkeyChosen += OnHotkeyChosen;
        HotkeyPicker.NeedsModifier += (_, _) => HotkeyStatus.Text = L.Get("Settings_HotkeyNeedsModifier");

        var version = typeof(SettingsWindow).Assembly.GetName().Version ?? new Version(1, 0, 0);
        VersionText.Text = L.Format("Settings_Version", version.ToString(3));

        LoadValues();
        Loaded += async (_, _) => await RefreshStartupAsync();
    }

    /// <summary>Puts keyboard focus in the hotkey picker (used when the hotkey was taken at launch).</summary>
    public void FocusHotkey(string? message = null)
    {
        if (message is not null) HotkeyStatus.Text = message;
        Dispatcher.BeginInvoke(() => HotkeyPicker.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void LoadValues()
    {
        _loading = true;
        var s = _settings.Current;
        ThemeCombo.SelectedItem = ((Choice<ThemePreference>[])ThemeCombo.ItemsSource).First(c => c.Value == s.Theme);
        RetentionCombo.SelectedItem = ((Choice<int>[])RetentionCombo.ItemsSource).First(c => c.Value == s.HistoryRetentionDays);
        HotkeyPicker.Hotkey = s.ParsedHotkey;
        SoundCheck.IsChecked = s.SoundEnabled;
        HistoryCheck.IsChecked = s.HistoryEnabled;
        RetentionCombo.IsEnabled = s.HistoryEnabled;
        ClipboardHistoryCheck.IsChecked = s.AllowClipboardHistory;
        _loading = false;
    }

    private void OnHotkeyChosen(object? sender, Hotkey hotkey)
    {
        if (!App.Instance.Hotkeys.IsAvailable(hotkey))
        {
            HotkeyStatus.Text = L.Format("Settings_HotkeyTaken", hotkey);
            return;
        }
        HotkeyPicker.Hotkey = hotkey;
        _settings.Update(s => { s.Hotkey = hotkey.ToString(); });
        HotkeyStatus.Text = L.Format("Settings_HotkeySaved", hotkey);
        // The new hotkey is registered when the picker loses focus (App.ResumeHotkey).
    }

    private void OnSoundChanged(object sender, RoutedEventArgs e)
    {
        _settings.Update(s => s.SoundEnabled = SoundCheck.IsChecked == true);
        if (SoundCheck.IsChecked == true) App.Instance.Sound.PlayOink();
    }

    private void OnPreviewSound(object sender, RoutedEventArgs e) => App.Instance.Sound.PlayOink();

    private void OnHistoryChanged(object sender, RoutedEventArgs e)
    {
        bool enabled = HistoryCheck.IsChecked == true;
        _settings.Update(s =>
        {
            s.HistoryEnabled = enabled;
            s.HistoryAsked = true;
            if (enabled) s.HistoryPaused = false;
        });
        RetentionCombo.IsEnabled = enabled;
    }

    private void OnRetentionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || RetentionCombo.SelectedItem is not Choice<int> choice) return;
        _settings.Update(s => s.HistoryRetentionDays = choice.Value);
        App.Instance.History.Prune(choice.Value);
    }

    private void OnClearHistory(object sender, RoutedEventArgs e)
    {
        if (PromptWindow.Ask(L.Get("History_ClearConfirmTitle"), L.Get("History_ClearConfirm"),
                L.Get("History_ClearAll"), L.Get("Common_Cancel"), this))
        {
            App.Instance.History.Clear();
        }
    }

    private void OnClipboardHistoryChanged(object sender, RoutedEventArgs e) =>
        _settings.Update(s => s.AllowClipboardHistory = ClipboardHistoryCheck.IsChecked == true);

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeCombo.SelectedItem is not Choice<ThemePreference> choice) return;
        _settings.Update(s => s.Theme = choice.Value);
        App.Instance.Theme.Apply(choice.Value);
    }

    private async void OnStartupChanged(object sender, RoutedEventArgs e)
    {
        StartupCheck.IsEnabled = false;
        var state = await StartupService.SetEnabledAsync(StartupCheck.IsChecked == true);
        ShowStartupState(state);
    }

    private async Task RefreshStartupAsync() => ShowStartupState(await StartupService.GetStateAsync());

#if DEBUG
    /// <summary>Debug builds only: show the startup option as it looks in the installed app.</summary>
    internal void ShowStartupOffForScreenshot() => ShowStartupState(StartupState.Off);
#endif

    private void ShowStartupState(StartupState state)
    {
        StartupCheck.IsChecked = state == StartupState.On;
        StartupCheck.IsEnabled = state is StartupState.On or StartupState.Off;
        string? note = state switch
        {
            StartupState.Unavailable => L.Get("Settings_StartupUnavailable"),
            StartupState.DisabledByUser => L.Get("Settings_StartupDisabledByUser"),
            StartupState.DisabledByPolicy => L.Get("Settings_StartupDisabledByPolicy"),
            _ => null,
        };
        StartupStatus.Text = note ?? string.Empty;
        StartupStatus.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private sealed record Choice<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }
}

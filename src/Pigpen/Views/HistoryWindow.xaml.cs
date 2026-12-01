using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Pigpen.Services;

namespace Pigpen.Views;

public partial class HistoryWindow : Window
{
    private readonly HistoryStore _history;
    private readonly SettingsStore _settings;

    public HistoryWindow(HistoryStore history, SettingsStore settings)
    {
        InitializeComponent();
        _history = history;
        _settings = settings;

        _history.Changed += OnStoreChanged;
        _settings.Changed += OnStoreChanged;
        Closed += (_, _) =>
        {
            _history.Changed -= OnStoreChanged;
            _settings.Changed -= OnStoreChanged;
        };

        Refresh();
        Loaded += (_, _) => SearchBox.Focus();
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Refresh);

    private void Refresh()
    {
        var s = _settings.Current;
        string? banner = !s.HistoryEnabled ? L.Get("History_Off")
            : s.HistoryPaused ? L.Get("History_Paused")
            : null;
        BannerText.Text = banner ?? string.Empty;
        Banner.Visibility = banner is null ? Visibility.Collapsed : Visibility.Visible;

        var query = SearchBox.Text.Trim();
        var all = _history.Entries;
        var shown = all
            .Where(e => query.Length == 0 || e.Text.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .Select(e => new Row(e))
            .ToList();

        Items.ItemsSource = shown;
        ClearAllButton.IsEnabled = all.Count > 0;
        EmptyText.Text = all.Count == 0 ? L.Get("History_Empty") : L.Get("History_NoMatches");
        EmptyText.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not Row row) return;
        if (ClipboardService.SetText(row.Entry.Text, _settings.Current.AllowClipboardHistory))
            Toast.ShowMessage(L.Get("Pill_Copied"), 1.0);
        else
            Toast.ShowMessage(L.Get("Pill_CopyFailed"));
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is Row row)
            _history.Delete(row.Entry.Id);
    }

    private void OnClearAll(object sender, RoutedEventArgs e)
    {
        if (PromptWindow.Ask(L.Get("History_ClearConfirmTitle"), L.Get("History_ClearConfirm"),
                L.Get("History_ClearAll"), L.Get("Common_Cancel"), this))
        {
            _history.Clear();
        }
    }

    private void OnOpenSettings(object sender, RoutedEventArgs e) => App.Instance.ShowSettings();

    // Public so WPF data binding can read its properties.
    public sealed class Row(HistoryEntry entry)
    {
        public HistoryEntry Entry { get; } = entry;

        public string Preview { get; } = entry.Text.Length > 400 ? entry.Text[..400] + "…" : entry.Text;

        public string When
        {
            get
            {
                var local = Entry.CreatedUtc.ToLocalTime();
                var culture = CultureInfo.CurrentCulture;
                return local.Date == DateTime.Today
                    ? local.ToString("t", culture)
                    : local.ToString("d MMM", culture) + ", " + local.ToString("t", culture);
            }
        }
    }
}

using System.Windows;
using Pigpen.Services;

namespace Pigpen.Views;

/// <summary>Three skippable screens: what it does, pin/hotkey/oink, history opt-in.</summary>
public partial class WelcomeWindow : Window
{
    private readonly SettingsStore _settings;
    private int _page = 1;
    private bool _finished;

    public WelcomeWindow(SettingsStore settings)
    {
        InitializeComponent();
        _settings = settings;
        HotkeyText.Text = settings.Current.ParsedHotkey.ToString();
        OinkCheck.IsChecked = settings.Current.SoundEnabled;
        HistoryCheck.IsChecked = settings.Current.HistoryEnabled;
        ShowPage(1);

        // Closing the window counts as skipping: never show it again, but leave history un-asked.
        Closed += (_, _) => { if (!_finished) MarkShown(); };
    }

    private void ShowPage(int page)
    {
        _page = page;
        Page1.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
        Page2.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
        Page3.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Visibility = page > 1 ? Visibility.Visible : Visibility.Hidden;
        SkipButton.Visibility = page < 3 ? Visibility.Visible : Visibility.Hidden;
        NextButton.Content = L.Get(page == 3 ? "Welcome_Done" : "Welcome_Next");

        // Resource references (not copies) so the dots follow live theme changes.
        Dot1.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, page == 1 ? "Theme.Accent" : "Theme.Border");
        Dot2.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, page == 2 ? "Theme.Accent" : "Theme.Border");
        Dot3.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, page == 3 ? "Theme.Accent" : "Theme.Border");
    }

    private async void OnTryIt(object sender, RoutedEventArgs e) => await App.Instance.Grabber.StartAsync(askAboutHistory: false);

    private void OnOinkChanged(object sender, RoutedEventArgs e)
    {
        bool on = OinkCheck.IsChecked == true;
        _settings.Update(s => s.SoundEnabled = on);
        if (on) App.Instance.Sound.PlayOink();
    }

    private void OnPreviewOink(object sender, RoutedEventArgs e) => App.Instance.Sound.PlayOink();

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (_page > 1) ShowPage(_page - 1);
    }

    private void OnNext(object sender, RoutedEventArgs e)
    {
        if (_page < 3)
        {
            ShowPage(_page + 1);
            return;
        }

        bool keepHistory = HistoryCheck.IsChecked == true;
        _settings.Update(s =>
        {
            s.WelcomeShown = true;
            s.HistoryAsked = true;
            s.HistoryEnabled = keepHistory;
        });
        _finished = true;
        Close();
    }

    private void OnSkip(object sender, RoutedEventArgs e)
    {
        MarkShown();
        _finished = true;
        Close();
    }

    private void MarkShown() => _settings.Update(s => s.WelcomeShown = true);
}

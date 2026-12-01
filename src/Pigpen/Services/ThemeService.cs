using System.Windows;
using Microsoft.Win32;

namespace Pigpen.Services;

/// <summary>
/// Applies light or dark mode: the Fluent control theme plus Pigpen's own semantic brushes.
/// Follows the Windows app theme by default and reacts live when it changes.
/// </summary>
public sealed class ThemeService
{
    private static readonly Uri LightUri = new("/Pigpen;component/Themes/Light.xaml", UriKind.Relative);
    private static readonly Uri DarkUri = new("/Pigpen;component/Themes/Dark.xaml", UriKind.Relative);

    private ResourceDictionary? _current;
    private ThemePreference _preference;

    public bool IsDark { get; private set; }

    public event EventHandler? ThemeChanged;

    public void Apply(ThemePreference preference)
    {
        bool modeChanged = _current is null || preference != _preference;
        _preference = preference;
        var app = Application.Current;

        if (modeChanged)
        {
            app.ThemeMode = preference switch
            {
                ThemePreference.Light => ThemeMode.Light,
                ThemePreference.Dark => ThemeMode.Dark,
                _ => ThemeMode.System,
            };
        }

        bool dark = preference switch
        {
            ThemePreference.Light => false,
            ThemePreference.Dark => true,
            _ => SystemUsesDarkTheme(),
        };

        // Nothing to do for the frequent WM_SETTINGCHANGE broadcasts that don't change light/dark.
        if (!modeChanged && dark == IsDark)
            return;

        IsDark = dark;
        var next = new ResourceDictionary { Source = dark ? DarkUri : LightUri };
        var merged = app.Resources.MergedDictionaries;
        if (_current is not null)
            merged.Remove(_current);
        merged.Add(next);
        _current = next;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Call when Windows broadcasts a setting change; re-applies only if following the system.</summary>
    public void OnSystemSettingChanged()
    {
        if (_preference == ThemePreference.System)
            Apply(ThemePreference.System);
    }

    private static bool SystemUsesDarkTheme()
    {
        // Reading (never writing) the user's app theme preference.
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }
}

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pigpen.Services;

public enum ThemePreference { System, Light, Dark }

/// <summary>User settings. Stored as plain JSON: nothing in here is sensitive.</summary>
public sealed class AppSettings
{
    public ThemePreference Theme { get; set; } = ThemePreference.System;

    /// <summary>Stored as text, e.g. "Win+Shift+Q".</summary>
    public string Hotkey { get; set; } = Services.Hotkey.Default.ToString();

    /// <summary>Oink on a successful grab. Off by default.</summary>
    public bool SoundEnabled { get; set; }

    /// <summary>History is off until the user opts in.</summary>
    public bool HistoryEnabled { get; set; }

    /// <summary>True once the user has answered the history question (welcome screen 3 or after the first grab).</summary>
    public bool HistoryAsked { get; set; }

    /// <summary>"Pause history" from the tray menu.</summary>
    public bool HistoryPaused { get; set; }

    /// <summary>1, 7 or 30 days; 0 means never auto-delete.</summary>
    public int HistoryRetentionDays { get; set; } = 7;

    /// <summary>When false (default), grabs are kept out of Win+V clipboard history and cloud clipboard sync.</summary>
    public bool AllowClipboardHistory { get; set; }

    public bool WelcomeShown { get; set; }

    [JsonIgnore]
    public Hotkey ParsedHotkey => Services.Hotkey.Parse(Hotkey) ?? Services.Hotkey.Default;

    [JsonIgnore]
    public bool ShouldRecordHistory => HistoryEnabled && !HistoryPaused;

    public static readonly int[] RetentionChoices = [1, 7, 30, 0];
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public AppSettings Current { get; private set; } = new();

    public event EventHandler? Changed;

    public void Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var json = File.ReadAllText(AppPaths.SettingsFile);
                Current = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
        }
        catch (Exception)
        {
            // A damaged settings file shouldn't stop the app from starting; fall back to defaults.
            Current = new AppSettings();
        }

        if (!AppSettings.RetentionChoices.Contains(Current.HistoryRetentionDays))
            Current.HistoryRetentionDays = 7;
    }

    public void Save()
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(Current, JsonOptions);
        AppPaths.WriteAtomically(AppPaths.SettingsFile, bytes);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Applies a change and saves it.</summary>
    public void Update(Action<AppSettings> change)
    {
        change(Current);
        Save();
    }
}

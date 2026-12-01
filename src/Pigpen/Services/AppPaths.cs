using System.IO;
using Pigpen.Interop;

namespace Pigpen.Services;

/// <summary>
/// Where Pigpen keeps its data. Packaged: the app's LocalFolder, so uninstalling removes everything.
/// Unpackaged dev runs fall back to %LOCALAPPDATA%\Pigpen. Never the registry, never next to the exe.
/// </summary>
public static class AppPaths
{
#if DEBUG
    /// <summary>Debug builds only: lets the screenshot generator use a throwaway folder.</summary>
    internal static string? OverrideFolder { get; set; }
#endif

    private static readonly Lazy<string> _dataFolder = new(() =>
    {
        string folder;
#if DEBUG
        if (OverrideFolder is not null)
        {
            Directory.CreateDirectory(OverrideFolder);
            return OverrideFolder;
        }
#endif
        if (Native.IsPackaged())
        {
            folder = Windows.Storage.ApplicationData.Current.LocalFolder.Path;
        }
        else
        {
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pigpen");
        }
        Directory.CreateDirectory(folder);
        return folder;
    });

    public static bool IsPackaged { get; } = Native.IsPackaged();

    public static string DataFolder => _dataFolder.Value;

    public static string SettingsFile => Path.Combine(DataFolder, "settings.json");

    public static string HistoryFile => Path.Combine(DataFolder, "history.dat");

    /// <summary>Writes via a temp file and a rename, so a crash mid-write never corrupts the original.</summary>
    public static void WriteAtomically(string path, byte[] bytes)
    {
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }
}

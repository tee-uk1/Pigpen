using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Pigpen.Services;

public sealed record HistoryEntry(Guid Id, string Text, DateTimeOffset CreatedUtc);

/// <summary>
/// Grab history, encrypted at rest with DPAPI (current user only) in the app's LocalFolder.
/// Only written to when the user has opted in and hasn't paused it.
/// </summary>
public sealed class HistoryStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Pigpen.History.v1");
    private readonly List<HistoryEntry> _entries = [];
    private bool _loaded;

    public event EventHandler? Changed;

    /// <summary>Newest first.</summary>
    public IReadOnlyList<HistoryEntry> Entries
    {
        get
        {
            EnsureLoaded();
            return _entries;
        }
    }

    public void Add(string text, int retentionDays)
    {
        EnsureLoaded();
        _entries.Insert(0, new HistoryEntry(Guid.NewGuid(), text, DateTimeOffset.UtcNow));
        PruneInternal(retentionDays);
        SaveAndNotify();
    }

#if DEBUG
    /// <summary>Debug builds only: sample entries with chosen times, for Store screenshots.</summary>
    internal void AddForScreenshot(string text, DateTimeOffset createdUtc)
    {
        EnsureLoaded();
        _entries.Add(new HistoryEntry(Guid.NewGuid(), text, createdUtc));
        _entries.Sort((a, b) => b.CreatedUtc.CompareTo(a.CreatedUtc));
        SaveAndNotify();
    }
#endif

    public void Delete(Guid id)
    {
        EnsureLoaded();
        if (_entries.RemoveAll(e => e.Id == id) > 0)
            SaveAndNotify();
    }

    public void Clear()
    {
        _entries.Clear();
        _loaded = true;
        try { File.Delete(AppPaths.HistoryFile); } catch (IOException) { }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes entries older than the retention period (0 = keep forever).</summary>
    public void Prune(int retentionDays)
    {
        EnsureLoaded();
        if (PruneInternal(retentionDays))
            SaveAndNotify();
    }

    private bool PruneInternal(int retentionDays)
    {
        if (retentionDays <= 0) return false;
        var cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays);
        return _entries.RemoveAll(e => e.CreatedUtc < cutoff) > 0;
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (!File.Exists(AppPaths.HistoryFile)) return;
            var protectedBytes = File.ReadAllBytes(AppPaths.HistoryFile);
            var json = ProtectedData.Unprotect(protectedBytes, Entropy, DataProtectionScope.CurrentUser);
            var entries = JsonSerializer.Deserialize<List<HistoryEntry>>(json);
            if (entries is not null)
                _entries.AddRange(entries.OrderByDescending(e => e.CreatedUtc));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            // Unreadable (e.g. copied from another user/PC): start fresh rather than crash.
            _entries.Clear();
        }
    }

    private void SaveAndNotify()
    {
        if (_entries.Count == 0)
        {
            try { File.Delete(AppPaths.HistoryFile); } catch (IOException) { }
        }
        else
        {
            var json = JsonSerializer.SerializeToUtf8Bytes(_entries);
            var protectedBytes = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
            AppPaths.WriteAtomically(AppPaths.HistoryFile, protectedBytes);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

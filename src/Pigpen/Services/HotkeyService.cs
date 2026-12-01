using System.Windows.Interop;
using Pigpen.Interop;

namespace Pigpen.Services;

/// <summary>
/// Owns a hidden message-only window. It registers the global hotkey and also relays
/// WM_SETTINGCHANGE so the theme can follow Windows light/dark live.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x5047; // "PG"
    private readonly HwndSource _source;
    private Hotkey? _registered;

    public event EventHandler? Pressed;
    public event EventHandler? SystemThemeMayHaveChanged;

    public HotkeyService()
    {
        var parameters = new HwndSourceParameters("Pigpen.MessageWindow")
        {
            Width = 0,
            Height = 0,
            // A hidden top-level window (not message-only) so it also receives broadcast WM_SETTINGCHANGE.
            WindowStyle = 0,
            ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW,
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    public Hotkey? Current => _registered;

    /// <summary>Registers <paramref name="hotkey"/>, replacing any current one. Returns false if another app owns it.</summary>
    public bool TryRegister(Hotkey hotkey)
    {
        var previous = _registered;
        Unregister();
        if (Native.RegisterHotKey(_source.Handle, HotkeyId, hotkey.NativeModifiers, hotkey.VirtualKey))
        {
            _registered = hotkey;
            return true;
        }

        // Put the previous one back so the user isn't left without a hotkey.
        if (previous is not null && Native.RegisterHotKey(_source.Handle, HotkeyId, previous.NativeModifiers, previous.VirtualKey))
            _registered = previous;
        return false;
    }

    /// <summary>Checks whether a hotkey is free without keeping it.</summary>
    public bool IsAvailable(Hotkey hotkey)
    {
        if (hotkey == _registered) return true;
        const int probeId = HotkeyId + 1;
        if (!Native.RegisterHotKey(_source.Handle, probeId, hotkey.NativeModifiers, hotkey.VirtualKey))
            return false;
        Native.UnregisterHotKey(_source.Handle, probeId);
        return true;
    }

    public void Unregister()
    {
        if (_registered is null) return;
        Native.UnregisterHotKey(_source.Handle, HotkeyId);
        _registered = null;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case Native.WM_HOTKEY when wParam.ToInt32() == HotkeyId:
                handled = true;
                Pressed?.Invoke(this, EventArgs.Empty);
                break;
            case Native.WM_SETTINGCHANGE:
                SystemThemeMayHaveChanged?.Invoke(this, EventArgs.Empty);
                break;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}

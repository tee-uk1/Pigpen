using System.Windows.Input;
using Pigpen.Interop;

namespace Pigpen.Services;

/// <summary>A global hotkey: modifiers plus one key. Serialised as text such as "Win+Shift+Q".</summary>
public sealed record Hotkey(ModifierKeys Modifiers, Key Key)
{
    /// <summary>Default is Win+Shift+Q. Never default to Ctrl+Alt: it acts as AltGr on European keyboards.</summary>
    public static Hotkey Default { get; } = new(ModifierKeys.Windows | ModifierKeys.Shift, Key.Q);

    /// <summary>
    /// Needs Ctrl, Alt or Win. Shift alone would steal ordinary typing (Shift+S = capital S),
    /// so it's only allowed with function keys, which don't produce text.
    /// </summary>
    public bool IsValid =>
        Key != Key.None && !IsModifierKey(Key) &&
        ((Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0
         || (Modifiers == ModifierKeys.Shift && Key is >= Key.F1 and <= Key.F24));

    public uint NativeModifiers
    {
        get
        {
            uint m = Native.MOD_NOREPEAT;
            if (Modifiers.HasFlag(ModifierKeys.Alt)) m |= Native.MOD_ALT;
            if (Modifiers.HasFlag(ModifierKeys.Control)) m |= Native.MOD_CONTROL;
            if (Modifiers.HasFlag(ModifierKeys.Shift)) m |= Native.MOD_SHIFT;
            if (Modifiers.HasFlag(ModifierKeys.Windows)) m |= Native.MOD_WIN;
            return m;
        }
    }

    public uint VirtualKey => (uint)KeyInterop.VirtualKeyFromKey(Key);

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        parts.Add(KeyName(Key));
        return string.Join('+', parts);
    }

    public static Hotkey? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var mods = ModifierKeys.None;
        Key key = Key.None;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "win": mods |= ModifierKeys.Windows; break;
                case "ctrl": mods |= ModifierKeys.Control; break;
                case "alt": mods |= ModifierKeys.Alt; break;
                case "shift": mods |= ModifierKeys.Shift; break;
                default:
                    if (raw.Length == 1 && char.IsDigit(raw[0])) key = Key.D0 + (raw[0] - '0');
                    else if (!Enum.TryParse(raw, true, out key)) return null;
                    break;
            }
        }
        var hotkey = new Hotkey(mods, key);
        return hotkey.IsValid ? hotkey : null;
    }

    public static bool IsModifierKey(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System;

    private static string KeyName(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        _ => key.ToString(),
    };
}

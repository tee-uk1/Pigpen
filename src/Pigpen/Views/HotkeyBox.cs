using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Pigpen.Services;

namespace Pigpen.Views;

/// <summary>
/// Hotkey picker: focus it and press a combination. Esc cancels, Backspace/Delete resets to the default.
/// While focused, the app's global hotkey is suspended so the current combination can be pressed here.
/// </summary>
public sealed class HotkeyBox : TextBox
{
    private Hotkey _hotkey = Hotkey.Default;

    /// <summary>A complete combination was pressed. The owner validates and accepts or rejects it.</summary>
    public event EventHandler<Hotkey>? HotkeyChosen;

    /// <summary>A key was pressed without Ctrl, Alt or Win (see <see cref="Hotkey.IsValid"/>).</summary>
    public event EventHandler? NeedsModifier;

    public HotkeyBox()
    {
        // Implicit styles match the exact type, so a TextBox subclass would otherwise miss the
        // Fluent TextBox style and render as a plain white box (very visible in dark mode).
        SetResourceReference(StyleProperty, typeof(TextBox));
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        IsUndoEnabled = false;
        ContextMenu = null;
        Cursor = Cursors.Hand;
        MinWidth = 200;
        InputMethod.SetIsInputMethodEnabled(this, false);
    }

    public Hotkey Hotkey
    {
        get => _hotkey;
        set
        {
            _hotkey = value;
            if (!IsKeyboardFocused) Text = value.ToString();
        }
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        App.Instance.SuspendHotkey();
        Text = L.Get("Settings_HotkeyPrompt");
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Text = _hotkey.ToString();
        App.Instance.ResumeHotkey();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        var modifiers = Keyboard.Modifiers;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin))
            modifiers |= ModifierKeys.Windows;

        if (modifiers == ModifierKeys.None)
        {
            switch (key)
            {
                case Key.Escape:
                case Key.Tab:
                    MoveFocusAway();
                    return;
                case Key.Back:
                case Key.Delete:
                    HotkeyChosen?.Invoke(this, Hotkey.Default);
                    MoveFocusAway();
                    return;
            }
        }

        if (Hotkey.IsModifierKey(key))
        {
            // Show what's held so far, e.g. "Win+Shift+…"
            var partial = new Hotkey(modifiers, Key.None).ToString();
            Text = partial.EndsWith("None", StringComparison.Ordinal) ? partial[..^4] + "…" : partial;
            return;
        }

        var candidate = new Hotkey(modifiers, key);
        if (!candidate.IsValid)
        {
            // No modifier, or Shift on its own with a typing key: keep listening.
            NeedsModifier?.Invoke(this, EventArgs.Empty);
            return;
        }

        HotkeyChosen?.Invoke(this, candidate);
        MoveFocusAway();
    }

    private void MoveFocusAway()
    {
        var scope = FocusManager.GetFocusScope(this);
        FocusManager.SetFocusedElement(scope, null);
        Keyboard.ClearFocus();
    }
}

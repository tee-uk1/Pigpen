using System.Diagnostics;
using System.Windows;
using Pigpen.Views;

namespace Pigpen.Services;

/// <summary>
/// One grab, start to finish: freeze the screens, let the user drag, OCR, clean up, copy, confirm.
/// </summary>
public sealed class GrabController(SettingsStore settings, HistoryStore history, OcrService ocr, SoundService sound)
{
    /// <summary>Selections smaller than this (physical pixels) are treated as a stray click.</summary>
    private const int MinSelectionSize = 6;

    private bool _busy;
    private bool _askingAboutHistory;

    /// <summary>Starts a grab. Ignored if one is already in progress.</summary>
    /// <param name="askAboutHistory">Ask the history question after the first successful grab if it hasn't been answered.</param>
    /// <param name="delayMs">Lets a tray menu or taskbar flyout disappear before the screen is frozen.</param>
    public async Task StartAsync(bool askAboutHistory = true, int delayMs = 0)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            if (!ocr.IsAvailable)
            {
                ShowOcrMissing();
                return;
            }

            // Never freeze the previous "Copied" pill into this grab: it sits right where the next drag starts.
            if (Toast.HideCurrent())
                delayMs = Math.Max(delayMs, 60); // give the compositor a frame or two to remove it

            if (delayMs > 0)
                await Task.Delay(delayMs);

            var snapshot = ScreenCaptureService.Capture();
            var selection = await CaptureOverlay.SelectAsync(snapshot);
            if (selection is not { } rect)
                return; // cancelled

            if (rect.Width < MinSelectionSize || rect.Height < MinSelectionSize)
            {
                Toast.ShowMessage(L.Get("Pill_TooSmall"));
                return;
            }

            var raw = await ocr.RecognizeAsync(snapshot.Crop(rect));
            var text = TextCleanup.Apply(raw, CopyMode.Clean);
            if (text.Length == 0)
            {
                Toast.ShowMessage(L.Get("Pill_NoText"));
                return;
            }

            if (!ClipboardService.SetText(text, settings.Current.AllowClipboardHistory))
            {
                Toast.ShowMessage(L.Get("Pill_CopyFailed"));
                return;
            }

            if (settings.Current.ShouldRecordHistory)
                history.Add(text, settings.Current.HistoryRetentionDays);

            if (settings.Current.SoundEnabled)
                sound.PlayOink();

            int words = TextCleanup.CountWords(text);
            Toast.ShowMessage(words == 1 ? L.Get("Pill_CopiedOneWord") : L.Format("Pill_CopiedWords", words));

            if (askAboutHistory && !settings.Current.HistoryAsked && !_askingAboutHistory)
                AskAboutHistory(text);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Toast.ShowMessage(L.Get("Pill_Error"));
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Asks the one-time history question. The flag stops repeat grabs from stacking a second prompt.</summary>
    private async void AskAboutHistory(string firstGrab)
    {
        _askingAboutHistory = true;
        try
        {
            await Task.Delay(1200); // let the "Copied" pill be seen first
            if (settings.Current.HistoryAsked) return; // answered in Settings meanwhile

            bool keep = PromptWindow.Ask(L.Get("HistoryPrompt_Title"), L.Get("HistoryPrompt_Body"),
                L.Get("HistoryPrompt_Yes"), L.Get("HistoryPrompt_No"));
            settings.Update(s =>
            {
                s.HistoryAsked = true;
                s.HistoryEnabled = keep;
            });
            if (keep)
                history.Add(firstGrab, settings.Current.HistoryRetentionDays);
        }
        finally
        {
            _askingAboutHistory = false;
        }
    }

    private static void ShowOcrMissing()
    {
        if (PromptWindow.Ask(L.Get("Ocr_Missing_Title"), L.Get("Ocr_Missing_Body"),
                L.Get("Ocr_Missing_Open"), L.Get("Common_Close")))
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:regionlanguage") { UseShellExecute = true });
            }
            catch (Exception)
            {
                // Settings couldn't open; the message already explains where to go.
            }
        }
    }
}

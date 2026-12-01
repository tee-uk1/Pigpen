using System.IO;
using System.Runtime.InteropServices;
using System.Windows;

namespace Pigpen.Services;

/// <summary>Puts text on the clipboard, by default keeping it out of Win+V history and cloud sync.</summary>
public static class ClipboardService
{
    public static bool SetText(string text, bool allowClipboardHistory)
    {
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, text);

        if (!allowClipboardHistory)
        {
            // Documented "private" clipboard formats honoured by Windows clipboard history and cloud clipboard.
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[] { 0 }));
            data.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
            data.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
        }

        // WPF already retries internally while another app holds the clipboard open,
        // so one extra attempt is enough; more would just freeze the UI thread.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(data, copy: true);
                return true;
            }
            catch (ExternalException) // includes COMException (CLIPBRD_E_CANT_OPEN)
            {
            }
        }
        return false;
    }
}

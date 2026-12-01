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

        // Another app can hold the clipboard open for a moment; retry briefly.
        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(data, copy: true);
                return true;
            }
            catch (ExternalException) // includes COMException (CLIPBRD_E_CANT_OPEN)
            {
                Thread.Sleep(30);
            }
        }
        return false;
    }
}

using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Pigpen.Services;

/// <summary>Wraps the built-in Windows OCR engine. v1 is English only.</summary>
public sealed class OcrService
{
    /// <summary>Crops shorter than this (in pixels) are upscaled 2x first: small text OCRs much better that way.</summary>
    private const int UpscaleBelowHeight = 120;

    private OcrEngine? _engine;

    /// <summary>True if an English OCR engine is installed. Cheap after the first call.</summary>
    public bool IsAvailable => GetEngine() is not null;

    private OcrEngine? GetEngine()
    {
        if (_engine is not null) return _engine;

        // Prefer whichever English pack the user has (en-US, en-GB, ...).
        var english = OcrEngine.AvailableRecognizerLanguages
            .FirstOrDefault(l => l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase));

        _engine = english is not null
            ? OcrEngine.TryCreateFromLanguage(english)
            : OcrEngine.TryCreateFromLanguage(new Language("en"));
        return _engine;
    }

    /// <summary>Recognises text in <paramref name="image"/> and lays it out as plain text (before clean-up).</summary>
    public async Task<string> RecognizeAsync(BitmapSource image)
    {
        var engine = GetEngine() ?? throw new InvalidOperationException("No English OCR engine is installed.");

        BitmapSource prepared = Prepare(image, OcrEngine.MaxImageDimension);

        // WPF bitmap -> PNG in memory -> WinRT SoftwareBitmap.
        using var stream = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(prepared));
        encoder.Save(stream);
        stream.Position = 0;

        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream.AsRandomAccessStream());
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(softwareBitmap);

        var lines = result.Lines
            .Select(line =>
            {
                double top = line.Words.Count > 0 ? line.Words.Min(w => w.BoundingRect.Top) : 0;
                double bottom = line.Words.Count > 0 ? line.Words.Max(w => w.BoundingRect.Bottom) : 0;
                return new OcrLine(line.Text, top, bottom);
            })
            .ToList();

        return OcrLayout.BuildText(lines);
    }

    private static BitmapSource Prepare(BitmapSource image, uint maxDimension)
    {
        double scale = 1;
        int longest = Math.Max(image.PixelWidth, image.PixelHeight);

        if (image.PixelHeight < UpscaleBelowHeight && longest * 2 <= maxDimension)
            scale = 2;
        else if (longest > maxDimension)
            scale = (double)maxDimension / longest;

        if (scale == 1)
            return image;

        var scaled = new TransformedBitmap(image, new ScaleTransform(scale, scale));
        scaled.Freeze();
        return scaled;
    }
}

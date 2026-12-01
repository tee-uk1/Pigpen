using System.Text;

namespace Pigpen.Services;

/// <summary>One recognised line of text and its vertical position, in image pixels.</summary>
public readonly record struct OcrLine(string Text, double Top, double Bottom)
{
    public double Height => Bottom - Top;
}

/// <summary>
/// Turns OCR lines back into plain text. OCR engines don't report blank lines, so a paragraph
/// break is inferred from a vertical gap that is noticeably larger than a normal line gap.
/// Pure and unit-tested.
/// </summary>
public static class OcrLayout
{
    /// <summary>A gap bigger than this fraction of the typical line height counts as a paragraph break.</summary>
    public const double ParagraphGapFactor = 0.75;

    public static string BuildText(IReadOnlyList<OcrLine> lines)
    {
        if (lines.Count == 0)
            return string.Empty;

        var heights = lines.Select(l => l.Height).Where(h => h > 0).OrderBy(h => h).ToList();
        double typical = heights.Count > 0 ? heights[heights.Count / 2] : 0;

        var sb = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            if (i > 0)
            {
                double gap = lines[i].Top - lines[i - 1].Bottom;
                sb.Append('\n');
                if (typical > 0 && gap > typical * ParagraphGapFactor)
                    sb.Append('\n');
            }
            sb.Append(lines[i].Text);
        }
        return sb.ToString();
    }
}

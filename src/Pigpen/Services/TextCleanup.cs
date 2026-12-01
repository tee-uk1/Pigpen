using System.Text;
using System.Text.RegularExpressions;

namespace Pigpen.Services;

/// <summary>How grabbed text is shaped before it goes on the clipboard.</summary>
public enum CopyMode
{
    /// <summary>Rejoin broken lines, fix hyphenation, keep paragraphs and bullets.</summary>
    Clean,
    /// <summary>The OCR text as recognised, line by line.</summary>
    Raw,
    /// <summary>Everything on one line, separated by single spaces.</summary>
    SingleLine,
}

/// <summary>
/// Pure text clean-up for OCR output. No UI, no I/O: every rule is unit-tested.
/// </summary>
public static partial class TextCleanup
{
    [GeneratedRegex(@"[ \t ]{2,}")]
    private static partial Regex RepeatedSpaces();

    [GeneratedRegex(@"\s+")]
    private static partial Regex AnyWhitespace();

    // "•", "◦", "▪", "‣", "·", "-", "–", "*" followed by a space, or "1." / "1)" / "a." / "a)" followed by a space.
    [GeneratedRegex(@"^([•◦▪‣·\-–*]|\d{1,3}[.)]|[a-zA-Z][.)])\s")]
    private static partial Regex BulletStart();

    public static string Apply(string? text, CopyMode mode) => mode switch
    {
        CopyMode.Raw => NormaliseNewlines(text ?? string.Empty).Trim('\n'),
        CopyMode.SingleLine => SingleLine(text),
        _ => Clean(text),
    };

    /// <summary>The default clean-up.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var lines = NormaliseNewlines(text).Split('\n').Select(TidyLine).ToList();

        var output = new StringBuilder();
        var current = new StringBuilder();
        bool pendingParagraphBreak = false;

        void FlushCurrent()
        {
            if (current.Length == 0) return;
            if (output.Length > 0)
                output.Append(pendingParagraphBreak ? "\n\n" : "\n");
            output.Append(current);
            current.Clear();
            pendingParagraphBreak = false;
        }

        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                // Blank line: a real paragraph break. Several blank lines collapse to one.
                if (current.Length > 0)
                {
                    FlushCurrent();
                    pendingParagraphBreak = true;
                }
                else if (output.Length > 0)
                {
                    pendingParagraphBreak = true;
                }
                continue;
            }

            if (current.Length == 0)
            {
                current.Append(line);
                continue;
            }

            if (IsBullet(line))
            {
                FlushCurrent();
                current.Append(line);
                continue;
            }

            if (char.IsLower(line[0]))
            {
                char last = current[^1];
                if (last == '-' && current.Length >= 2 && char.IsLetter(current[^2]))
                {
                    // "exam-" + "ple" => "example"
                    current.Length--;
                    current.Append(line);
                    continue;
                }

                if (last is not ('.' or '!' or '?' or ':'))
                {
                    // Broken mid-sentence: rejoin with a space.
                    current.Append(' ').Append(line);
                    continue;
                }
            }

            FlushCurrent();
            current.Append(line);
        }

        FlushCurrent();
        return output.ToString();
    }

    /// <summary>Clean up, then join everything with single spaces.</summary>
    public static string SingleLine(string? text)
    {
        var cleaned = Clean(text);
        return AnyWhitespace().Replace(cleaned, " ").Trim();
    }

    /// <summary>Counts words the way a person would for the "Copied 42 words" pill.</summary>
    public static int CountWords(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? 0
            : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    internal static bool IsBullet(string line) => BulletStart().IsMatch(line) || line == "•";

    private static string TidyLine(string line) => RepeatedSpaces().Replace(line, " ").Trim();

    private static string NormaliseNewlines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');
}

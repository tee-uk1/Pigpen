using Pigpen.Services;

namespace Pigpen.Tests;

public class TextCleanupTests
{
    // Rule: a line ending in "-" followed by a lowercase letter joins without the hyphen.
    [Fact]
    public void Hyphenated_line_end_joins_without_hyphen()
        => Assert.Equal("an example of text", TextCleanup.Clean("an exam-\nple of text"));

    [Fact]
    public void Hyphen_before_uppercase_is_kept_as_a_line_break()
        => Assert.Equal("Pre-\nWar", TextCleanup.Clean("Pre-\nWar"));

    [Fact]
    public void Spaced_dash_is_not_treated_as_hyphenation()
        => Assert.Equal("Total - see below", TextCleanup.Clean("Total -\nsee below"));

    // Rule: a line not ending in . ! ? : followed by a lowercase letter joins with a space.
    [Fact]
    public void Broken_sentence_rejoins_with_space()
        => Assert.Equal("The quick brown fox jumps over the lazy dog.",
            TextCleanup.Clean("The quick brown fox\njumps over the\nlazy dog."));

    [Theory]
    [InlineData("It ended.\nthen more", "It ended.\nthen more")]
    [InlineData("Wow!\nthat", "Wow!\nthat")]
    [InlineData("Really?\nyes", "Really?\nyes")]
    [InlineData("Note:\nkeep this", "Note:\nkeep this")]
    public void Sentence_ending_punctuation_keeps_the_break(string input, string expected)
        => Assert.Equal(expected, TextCleanup.Clean(input));

    [Fact]
    public void Next_line_starting_uppercase_is_not_joined()
        => Assert.Equal("Name\nAddress", TextCleanup.Clean("Name\nAddress"));

    // Rule: a blank line is a paragraph break and is preserved.
    [Fact]
    public void Blank_line_is_preserved_as_paragraph_break()
        => Assert.Equal("First paragraph here.\n\nSecond one starts.",
            TextCleanup.Clean("First paragraph\nhere.\n\nSecond one\nstarts."));

    [Fact]
    public void Multiple_blank_lines_collapse_to_one_paragraph_break()
        => Assert.Equal("One.\n\nTwo.", TextCleanup.Clean("One.\n\n\n\nTwo."));

    [Fact]
    public void Paragraph_break_stops_lowercase_join()
        => Assert.Equal("first part\n\nsecond part", TextCleanup.Clean("first part\n\nsecond part"));

    // Rule: bullet-like lines stay on their own lines.
    [Theory]
    [InlineData("•")]
    [InlineData("-")]
    [InlineData("*")]
    [InlineData("1.")]
    [InlineData("2)")]
    [InlineData("a.")]
    public void Bullets_stay_on_their_own_lines(string bullet)
    {
        var input = $"Shopping list\n{bullet} eggs\n{bullet} milk";
        Assert.Equal($"Shopping list\n{bullet} eggs\n{bullet} milk", TextCleanup.Clean(input));
    }

    [Fact]
    public void Bullet_continuation_line_joins_its_bullet()
        => Assert.Equal("• a long item that wraps\n• next",
            TextCleanup.Clean("• a long item that\nwraps\n• next"));

    [Fact]
    public void Line_after_lowercase_text_is_not_joined_if_it_is_a_bullet()
        => Assert.Equal("items below\n- apples", TextCleanup.Clean("items below\n- apples"));

    // Rule: collapse repeated spaces and trim each line.
    [Fact]
    public void Repeated_spaces_collapse_and_lines_are_trimmed()
        => Assert.Equal("Hello world.\nSecond line.", TextCleanup.Clean("   Hello    world.  \n\tSecond \t line.  "));

    [Fact]
    public void Windows_newlines_are_handled()
        => Assert.Equal("one two", TextCleanup.Clean("one\r\ntwo"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n \n\t")]
    public void Empty_input_gives_empty_output(string? input)
        => Assert.Equal(string.Empty, TextCleanup.Clean(input));

    [Fact]
    public void Leading_and_trailing_blank_lines_are_dropped()
        => Assert.Equal("Text.", TextCleanup.Clean("\n\n  Text.  \n\n"));

    // Rule: single-line mode joins everything with spaces.
    [Fact]
    public void Single_line_mode_joins_everything_with_spaces()
        => Assert.Equal("Title Para one is here. • bullet Para two.",
            TextCleanup.SingleLine("Title\nPara one\nis here.\n\n• bullet\n\nPara two."));

    [Fact]
    public void Single_line_mode_still_fixes_hyphenation()
        => Assert.Equal("an example", TextCleanup.Apply("an exam-\nple", CopyMode.SingleLine));

    [Fact]
    public void Raw_mode_keeps_lines()
        => Assert.Equal("an exam-\nple", TextCleanup.Apply("an exam-\nple\n", CopyMode.Raw));

    [Theory]
    [InlineData("", 0)]
    [InlineData("one", 1)]
    [InlineData("Copied  forty\ntwo words", 4)]
    public void Counts_words(string text, int expected)
        => Assert.Equal(expected, TextCleanup.CountWords(text));
}

public class OcrLayoutTests
{
    [Fact]
    public void Consecutive_lines_are_joined_with_newlines()
    {
        var lines = new[] { new OcrLine("one", 0, 20), new OcrLine("two", 24, 44) };
        Assert.Equal("one\ntwo", OcrLayout.BuildText(lines));
    }

    [Fact]
    public void Large_vertical_gap_becomes_a_blank_line()
    {
        var lines = new[]
        {
            new OcrLine("one", 0, 20),
            new OcrLine("two", 24, 44),
            new OcrLine("three", 80, 100),
        };
        Assert.Equal("one\ntwo\n\nthree", OcrLayout.BuildText(lines));
    }

    [Fact]
    public void No_lines_gives_empty_text()
        => Assert.Equal(string.Empty, OcrLayout.BuildText([]));
}

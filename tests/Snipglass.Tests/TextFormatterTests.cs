using System.Windows;
using Snipglass.Models;
using Snipglass.Services;

namespace Snipglass.Tests;

public class TextFormatterTests
{
    private static OcrLine Line(string text, double top, double bottom, double left = 0, double right = 100) =>
        new(text, [new OcrWord(text, new Rect(left, top, right - left, bottom - top))]);

    [Fact]
    public void AsOnScreen_joins_lines_with_crlf()
    {
        var lines = new[]
        {
            Line("first line", 0, 20),
            Line("second line", 25, 45)
        };
        Assert.Equal("first line\r\nsecond line", TextFormatter.AsOnScreen(lines));
    }

    [Fact]
    public void AsOnScreen_trims_trailing_spaces()
    {
        var lines = new[]
        {
            Line("hello   ", 0, 20),
            Line("world\t", 25, 45)
        };
        Assert.Equal("hello\r\nworld", TextFormatter.AsOnScreen(lines));
    }

    [Fact]
    public void AsOnScreen_removes_leading_and_trailing_empty_lines()
    {
        var lines = new[]
        {
            Line("", 0, 20),
            Line("body", 25, 45),
            Line("   ", 50, 70)
        };
        Assert.Equal("body", TextFormatter.AsOnScreen(lines));
    }

    [Fact]
    public void AsOnScreen_keeps_inner_empty_lines()
    {
        var lines = new[]
        {
            Line("top", 0, 20),
            Line("", 22, 40),
            Line("bottom", 45, 65)
        };
        Assert.Equal("top\r\n\r\nbottom", TextFormatter.AsOnScreen(lines));
    }

    [Fact]
    public void AsOnScreen_empty_input_is_empty()
    {
        Assert.Equal(string.Empty, TextFormatter.AsOnScreen([]));
    }

    [Fact]
    public void MergeLines_joins_lines_in_same_paragraph()
    {
        var lines = new[]
        {
            Line("first line", 0, 20),
            Line("second line", 22, 42),
            Line("third line", 44, 64)
        };
        Assert.Equal("first line second line third line", TextFormatter.MergeLines(lines));
    }

    [Fact]
    public void MergeLines_splits_paragraph_on_large_gap()
    {
        var lines = new[]
        {
            Line("paragraph one", 0, 20),
            Line("still one", 22, 42),
            Line("paragraph two", 100, 120)
        };
        Assert.Equal("paragraph one still one\r\nparagraph two", TextFormatter.MergeLines(lines));
    }

    [Fact]
    public void MergeLines_heals_hyphenation_with_lowercase_next()
    {
        var lines = new[]
        {
            Line("инфор-", 0, 20),
            Line("мация здесь", 22, 42)
        };
        Assert.Equal("информация здесь", TextFormatter.MergeLines(lines));
    }

    [Fact]
    public void MergeLines_keeps_hyphen_when_next_is_uppercase()
    {
        var lines = new[]
        {
            Line("North-", 0, 20),
            Line("East region", 22, 42)
        };
        Assert.Equal("North- East region", TextFormatter.MergeLines(lines));
    }

    [Fact]
    public void MergeLines_empty_input_is_empty()
    {
        Assert.Equal(string.Empty, TextFormatter.MergeLines([]));
    }

    [Fact]
    public void Gap_threshold_uses_median_line_height()
    {
        // Median height 20 -> threshold 15. Gap of 14 joins, gap of 16 splits.
        var lines = new[]
        {
            Line("a", 0, 20),
            Line("b", 34, 54),
            Line("c", 70, 90)
        };
        // b.Top(34)-a.Bottom(20)=14 -> join; c.Top(70)-b.Bottom(54)=16 -> split
        Assert.Equal("a b\r\nc", TextFormatter.MergeLines(lines));
    }

    [Fact]
    public void MergeLines_joins_chinese_and_japanese_without_spaces()
    {
        var zh = new[]
        {
            Line("欢迎使用", 0, 20),
            Line("离线识别", 22, 42)
        };
        Assert.Equal("欢迎使用离线识别", TextFormatter.MergeLines(zh));

        var ja = new[]
        {
            Line("画面のテキストを", 0, 20),
            Line("認識します", 22, 42)
        };
        Assert.Equal("画面のテキストを認識します", TextFormatter.MergeLines(ja));
    }

    [Fact]
    public void MergeLines_keeps_spaces_for_korean_and_mixed_cjk_english()
    {
        var ko = new[]
        {
            Line("화면의 텍스트를", 0, 20),
            Line("인식합니다", 22, 42)
        };
        Assert.Equal("화면의 텍스트를 인식합니다", TextFormatter.MergeLines(ko));

        var mixed = new[]
        {
            Line("欢迎使用", 0, 20),
            Line("Snipglass", 22, 42),
            Line("识别工具", 44, 64)
        };
        Assert.Equal("欢迎使用 Snipglass 识别工具", TextFormatter.MergeLines(mixed));
    }
}

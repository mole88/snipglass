using System.Globalization;
using Snipglass.Resources;
using Snipglass.Services;

namespace Snipglass.Tests;

[Collection("Localization")]
public class ResultStatusTests
{
    [Theory]
    [InlineData(1, "строка")]
    [InlineData(2, "строки")]
    [InlineData(4, "строки")]
    [InlineData(5, "строк")]
    [InlineData(11, "строк")]
    [InlineData(21, "строка")]
    [InlineData(22, "строки")]
    [InlineData(25, "строк")]
    [InlineData(111, "строк")]
    [InlineData(0, "строк")]
    public void Russian_plural_rules(int count, string expected)
    {
        var ru = CultureInfo.GetCultureInfo("ru-RU");
        Assert.Equal(expected, ResultStatus.Plural(count, "строка", "строки", "строк", ru));
    }

    [Theory]
    [InlineData(0, "lines")]
    [InlineData(1, "line")]
    [InlineData(2, "lines")]
    [InlineData(4, "lines")]
    [InlineData(11, "lines")]
    [InlineData(21, "lines")]
    [InlineData(101, "lines")]
    public void English_plural_rules(int count, string expected)
    {
        var en = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal(expected, ResultStatus.Plural(count, "line", "lines", "lines", en));
    }

    [Fact]
    public void Build_combines_lines_and_chars_in_russian()
    {
        var previous = Strings.Culture;
        try
        {
            Strings.Culture = CultureInfo.GetCultureInfo("ru-RU");
            Assert.Equal("2 строки · 56 символов", ResultStatus.Build(2, 56));
            Assert.Equal("1 строка · 1 символ", ResultStatus.Build(1, 1));
        }
        finally
        {
            Strings.Culture = previous;
        }
    }

    [Fact]
    public void Build_combines_lines_and_chars_in_english()
    {
        var previous = Strings.Culture;
        try
        {
            Strings.Culture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal("1 line · 1 char", ResultStatus.Build(1, 1));
            Assert.Equal("2 lines · 56 chars", ResultStatus.Build(2, 56));
            Assert.Equal("0 lines · 21 chars", ResultStatus.Build(0, 21));
        }
        finally
        {
            Strings.Culture = previous;
        }
    }

    [Theory]
    [InlineData(0, "ligne")]
    [InlineData(1, "ligne")]
    [InlineData(2, "lignes")]
    public void French_plural_rules(int count, string expected)
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        Assert.Equal(expected, ResultStatus.Plural(count, "ligne", "lignes", "lignes", fr));
    }

    [Theory]
    [InlineData("de", "2 Zeilen · 56 Zeichen")]
    [InlineData("es", "2 líneas · 56 caracteres")]
    [InlineData("fr", "2 lignes · 56 caractères")]
    [InlineData("pt", "2 linhas · 56 caracteres")]
    [InlineData("zh-Hans", "2 行 · 56 字符")]
    [InlineData("ja", "2 行 · 56 文字")]
    [InlineData("ko", "2 줄 · 56 자")]
    public void Build_formats_localized_status_lines(string cultureTag, string expected)
    {
        var previous = Strings.Culture;
        try
        {
            Strings.Culture = CultureInfo.GetCultureInfo(cultureTag);
            Assert.Equal(expected, ResultStatus.Build(2, 56));
        }
        finally
        {
            Strings.Culture = previous;
        }
    }
}

using Snipglass.Services;

namespace Snipglass.Tests;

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
        Assert.Equal(expected, ResultStatus.Plural(count, "строка", "строки", "строк"));
    }

    [Fact]
    public void Build_combines_lines_and_chars()
    {
        Assert.Equal("2 строки · 56 символов", ResultStatus.Build(2, 56));
    }
}

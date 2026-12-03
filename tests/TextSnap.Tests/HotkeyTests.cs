using System.Windows.Input;
using TextSnap.Models;

namespace TextSnap.Tests;

public class HotkeyTests
{
    [Fact]
    public void Default_is_win_shift_q()
    {
        Assert.Equal("Win+Shift+Q", Hotkey.Default.ToString());
    }

    [Theory]
    [InlineData("Win+Shift+Q", "Win+Shift+Q")]
    [InlineData("win+shift+q", "Win+Shift+Q")]
    [InlineData("Ctrl+Shift+Q", "Ctrl+Shift+Q")]
    [InlineData("Alt+F4", "Alt+F4")]
    [InlineData("Ctrl+Alt+Delete", "Ctrl+Alt+Delete")]
    [InlineData("Win+PrintScreen", "Win+PrintScreen")]
    [InlineData("Ctrl+Shift+1", "Ctrl+Shift+1")]
    [InlineData("Ctrl+Num7", "Ctrl+Num7")]
    public void Parse_roundtrips(string input, string expected)
    {
        Assert.Equal(expected, Hotkey.Parse(input).ToString());
    }

    [Fact]
    public void Modifier_order_is_canonical()
    {
        var hotkey = Hotkey.Parse("Shift+Ctrl+Alt+Win+Q");
        Assert.Equal("Win+Ctrl+Alt+Shift+Q", hotkey.ToString());
    }

    [Fact]
    public void Parse_rejects_empty()
    {
        Assert.Null(Hotkey.TryParse(""));
        Assert.Null(Hotkey.TryParse(null));
        Assert.Null(Hotkey.TryParse("   "));
    }

    [Fact]
    public void Parse_rejects_modifier_only()
    {
        Assert.Null(Hotkey.TryParse("Ctrl+Shift"));
    }

    [Fact]
    public void Parse_rejects_two_keys()
    {
        Assert.Null(Hotkey.TryParse("Ctrl+Q+W"));
    }

    [Fact]
    public void Parse_rejects_garbage()
    {
        Assert.Null(Hotkey.TryParse("Ctrl+NotAKey"));
    }

    [Fact]
    public void Parse_failure_throws()
    {
        Assert.Throws<FormatException>(() => Hotkey.Parse("nonsense"));
    }

    [Theory]
    [InlineData(Key.Q, true)]
    [InlineData(Key.D1, true)]
    [InlineData(Key.F5, false)]
    [InlineData(Key.Snapshot, false)]
    [InlineData(Key.Pause, false)]
    public void Requires_modifier_rules(Key key, bool requires)
    {
        Assert.Equal(requires, HotkeyFormatter.RequiresModifier(key));
    }

    [Fact]
    public void Validation_allows_function_key_without_modifier()
    {
        Assert.True(HotkeyFormatter.IsValid(new Hotkey(HotkeyModifiers.None, Key.F9)));
        Assert.False(HotkeyFormatter.IsValid(new Hotkey(HotkeyModifiers.None, Key.Q)));
        Assert.True(HotkeyFormatter.IsValid(new Hotkey(HotkeyModifiers.Control, Key.Q)));
    }

    [Fact]
    public void Empty_hotkey_formats_to_empty_string()
    {
        Assert.Equal(string.Empty, new Hotkey(HotkeyModifiers.None, Key.None).ToString());
    }
}

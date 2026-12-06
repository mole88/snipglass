using System.Windows.Input;
using Snipglass.Models;

namespace Snipglass.Tests;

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

    private const int VkSpace = 0x20;
    private const int VkEscape = 0x1B;
    private const int VkSnapshot = 0x2C;
    private const int VkD = 0x44;
    private const int VkE = 0x45;
    private const int VkQ = 0x51;
    private const int VkS = 0x53;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;
    private const int VkF9 = 0x78;
    private const int VkLShift = 0xA0;
    private const int VkRShift = 0xA1;
    private const int VkLCtrl = 0xA2;
    private const int VkLAlt = 0xA4;

    [Theory]
    [InlineData(new[] { VkLWin, VkLShift, VkQ }, "Win+Shift+Q")]
    [InlineData(new[] { VkLWin, VkLCtrl, VkS }, "Win+Ctrl+S")]
    [InlineData(new[] { VkLWin, VkLAlt, VkE }, "Win+Alt+E")]
    [InlineData(new[] { VkRWin, VkRShift, VkQ }, "Win+Shift+Q")]
    [InlineData(new[] { VkLCtrl, VkLShift, VkQ }, "Ctrl+Shift+Q")]
    [InlineData(new[] { VkLCtrl, VkLAlt, VkS }, "Ctrl+Alt+S")]
    [InlineData(new[] { VkLAlt, VkLShift, VkD }, "Alt+Shift+D")]
    [InlineData(new[] { VkLWin, VkLCtrl, VkLShift, VkQ }, "Win+Ctrl+Shift+Q")]
    [InlineData(new[] { VkLWin, VkLCtrl, VkLAlt, VkLShift, VkQ }, "Win+Ctrl+Alt+Shift+Q")]
    [InlineData(new[] { VkLWin, VkQ }, "Win+Q")]
    [InlineData(new[] { VkLWin, VkSnapshot }, "Win+PrintScreen")]
    public void Recorder_commits_multi_key_and_win_chords(int[] vkSequence, string expected)
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        for (var i = 0; i < vkSequence.Length - 1; i++)
        {
            var modOutcome = recorder.OnKeyDown(vkSequence[i]);
            Assert.Equal(HotkeyRecordAction.UpdateModifiers, modOutcome.Action);
            Assert.True(modOutcome.Swallow);
        }

        var commit = recorder.OnKeyDown(vkSequence[^1]);
        Assert.Equal(HotkeyRecordAction.Commit, commit.Action);
        Assert.True(commit.Swallow);
        Assert.Equal(expected, commit.Hotkey.ToString());
    }

    [Fact]
    public void Recorder_updates_modifiers_when_changed_mid_chord()
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        Assert.Equal(HotkeyModifiers.Win, recorder.OnKeyDown(VkLWin).Modifiers);
        Assert.Equal(HotkeyModifiers.Win | HotkeyModifiers.Shift, recorder.OnKeyDown(VkLShift).Modifiers);

        var releasedShift = recorder.OnKeyUp(VkLShift);
        Assert.Equal(HotkeyRecordAction.UpdateModifiers, releasedShift.Action);
        Assert.Equal(HotkeyModifiers.Win, releasedShift.Modifiers);
        Assert.True(releasedShift.Swallow);

        Assert.Equal(HotkeyModifiers.Win | HotkeyModifiers.Control, recorder.OnKeyDown(VkLCtrl).Modifiers);

        var commit = recorder.OnKeyDown(VkQ);
        Assert.Equal(HotkeyRecordAction.Commit, commit.Action);
        Assert.Equal("Win+Ctrl+Q", commit.Hotkey.ToString());
    }

    [Fact]
    public void Recorder_keeps_modifier_while_duplicate_side_remains_held()
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        recorder.OnKeyDown(VkLWin);
        recorder.OnKeyDown(VkLShift);
        recorder.OnKeyDown(VkRShift);

        var releaseLeft = recorder.OnKeyUp(VkLShift);
        Assert.Equal(HotkeyRecordAction.UpdateModifiers, releaseLeft.Action);
        Assert.Equal(HotkeyModifiers.Win | HotkeyModifiers.Shift, releaseLeft.Modifiers);

        var commit = recorder.OnKeyDown(VkQ);
        Assert.Equal(HotkeyRecordAction.Commit, commit.Action);
        Assert.Equal("Win+Shift+Q", commit.Hotkey.ToString());
    }

    [Fact]
    public void Recorder_swallows_held_modifier_repeats_and_post_commit_keys()
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        Assert.Equal(HotkeyRecordAction.UpdateModifiers, recorder.OnKeyDown(VkLWin).Action);
        var repeatMod = recorder.OnKeyDown(VkLWin);
        Assert.Equal(HotkeyRecordAction.Ignore, repeatMod.Action);
        Assert.True(repeatMod.Swallow);

        Assert.Equal(HotkeyRecordAction.Commit, recorder.OnKeyDown(VkQ).Action);

        var postRepeatQ = recorder.OnKeyDown(VkQ);
        Assert.Equal(HotkeyRecordAction.Ignore, postRepeatQ.Action);
        Assert.True(postRepeatQ.Swallow);

        var postUpQ = recorder.OnKeyUp(VkQ);
        Assert.Equal(HotkeyRecordAction.Ignore, postUpQ.Action);
        Assert.True(postUpQ.Swallow);

        var postUpWin = recorder.OnKeyUp(VkLWin);
        Assert.Equal(HotkeyRecordAction.Ignore, postUpWin.Action);
        Assert.True(postUpWin.Swallow);

        // Subsequent key-up after already released is not swallowed.
        Assert.False(recorder.OnKeyUp(VkLWin).Swallow);
    }

    [Fact]
    public void Recorder_does_not_swallow_keyup_from_before_recording_started()
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        var spaceUp = recorder.OnKeyUp(VkSpace);
        Assert.Equal(HotkeyRecordAction.Ignore, spaceUp.Action);
        Assert.False(spaceUp.Swallow);
    }

    [Fact]
    public void Recorder_rejects_unmodified_letter_then_stays_active_for_valid_chord()
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        var reject = recorder.OnKeyDown(VkQ);
        Assert.Equal(HotkeyRecordAction.Reject, reject.Action);
        Assert.Equal(Key.Q, reject.RejectedKey);
        Assert.True(reject.Swallow);
        Assert.True(recorder.OnKeyUp(VkQ).Swallow);

        recorder.OnKeyDown(VkLWin);
        recorder.OnKeyDown(VkLShift);
        var commit = recorder.OnKeyDown(VkQ);
        Assert.Equal(HotkeyRecordAction.Commit, commit.Action);
        Assert.Equal("Win+Shift+Q", commit.Hotkey.ToString());
    }

    [Theory]
    [InlineData(VkF9, "F9")]
    [InlineData(VkSnapshot, "PrintScreen")]
    public void Recorder_commits_function_and_printscreen_keys_without_modifiers(int vkCode, string expected)
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        var commit = recorder.OnKeyDown(vkCode);
        Assert.Equal(HotkeyRecordAction.Commit, commit.Action);
        Assert.True(commit.Swallow);
        Assert.Equal(expected, commit.Hotkey.ToString());
    }

    [Fact]
    public void Recorder_cancels_on_escape_and_becomes_inactive()
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        recorder.OnKeyDown(VkLWin);
        var cancel = recorder.OnKeyDown(VkEscape);
        Assert.Equal(HotkeyRecordAction.Cancel, cancel.Action);
        Assert.True(cancel.Swallow);

        var afterCancel = recorder.OnKeyDown(VkQ);
        Assert.Equal(HotkeyRecordAction.Ignore, afterCancel.Action);
        Assert.False(afterCancel.Swallow);
    }

    [Theory]
    [InlineData(0xFF)]
    [InlineData(0xE5)]
    [InlineData(0xE7)]
    public void Recorder_ignores_hardware_and_ime_virtual_keys(int vkCode)
    {
        var recorder = new HotkeyRecorderState();
        recorder.Start();

        var outcome = recorder.OnKeyDown(vkCode);
        Assert.Equal(HotkeyRecordAction.Ignore, outcome.Action);
        Assert.False(outcome.Swallow);
    }
}

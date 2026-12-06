using System.Windows.Input;

namespace Snipglass.Models;

public enum HotkeyRecordAction
{
    Ignore,
    UpdateModifiers,
    Commit,
    Reject,
    Cancel
}

public readonly record struct HotkeyRecordOutcome(
    HotkeyRecordAction Action,
    HotkeyModifiers Modifiers = HotkeyModifiers.None,
    Hotkey Hotkey = default,
    Key RejectedKey = Key.None,
    bool Swallow = false);

/// <summary>Tracks pressed modifier virtual keys while recording a hotkey chord.</summary>
public sealed class HotkeyRecorderState
{
    private readonly HashSet<int> _pressedModifierVks = [];
    private readonly HashSet<int> _swallowedVks = [];
    private bool _active;

    public HotkeyModifiers CurrentModifiers
    {
        get
        {
            var modifiers = HotkeyModifiers.None;
            foreach (var vk in _pressedModifierVks)
            {
                if (TryGetModifier(vk, out var flag))
                {
                    modifiers |= flag;
                }
            }

            return modifiers;
        }
    }

    public void Start()
    {
        _pressedModifierVks.Clear();
        _swallowedVks.Clear();
        _active = true;
    }

    public void Stop()
    {
        _active = false;
        _pressedModifierVks.Clear();
        _swallowedVks.Clear();
    }

    public HotkeyRecordOutcome OnKeyDown(int vkCode)
    {
        if (!_active)
        {
            return new(HotkeyRecordAction.Ignore, Swallow: _swallowedVks.Contains(vkCode));
        }

        // Ignore synthetic / IME / vendor-unmapped virtual keys so they do not interrupt a chord.
        if (vkCode <= 0 || vkCode is 0xE5 or 0xE7 or 0xFF)
        {
            return new(HotkeyRecordAction.Ignore, Swallow: false);
        }

        if (TryGetModifier(vkCode, out _))
        {
            _swallowedVks.Add(vkCode);
            var added = _pressedModifierVks.Add(vkCode);
            return added
                ? new(HotkeyRecordAction.UpdateModifiers, CurrentModifiers, Swallow: true)
                : new(HotkeyRecordAction.Ignore, Swallow: true);
        }

        var key = KeyInterop.KeyFromVirtualKey(vkCode);
        if (key == Key.None)
        {
            return new(HotkeyRecordAction.Ignore, Swallow: false);
        }

        if (key == Key.Escape)
        {
            _swallowedVks.Add(vkCode);
            _active = false;
            return new(HotkeyRecordAction.Cancel, Swallow: true);
        }

        _swallowedVks.Add(vkCode);
        var candidate = new Hotkey(CurrentModifiers, key);
        if (!HotkeyFormatter.IsValid(candidate))
        {
            return new(HotkeyRecordAction.Reject, CurrentModifiers, RejectedKey: key, Swallow: true);
        }

        _active = false;
        return new(HotkeyRecordAction.Commit, CurrentModifiers, Hotkey: candidate, Swallow: true);
    }

    public HotkeyRecordOutcome OnKeyUp(int vkCode)
    {
        var wasSwallowed = _swallowedVks.Remove(vkCode);
        if (!_active)
        {
            return new(HotkeyRecordAction.Ignore, Swallow: wasSwallowed);
        }

        if (TryGetModifier(vkCode, out _))
        {
            var removed = _pressedModifierVks.Remove(vkCode);
            return removed
                ? new(HotkeyRecordAction.UpdateModifiers, CurrentModifiers, Swallow: wasSwallowed)
                : new(HotkeyRecordAction.Ignore, Swallow: wasSwallowed);
        }

        return new(HotkeyRecordAction.Ignore, Swallow: wasSwallowed);
    }

    public static bool TryGetModifier(int vkCode, out HotkeyModifiers modifier)
    {
        modifier = vkCode switch
        {
            0x5B or 0x5C => HotkeyModifiers.Win,
            0x11 or 0xA2 or 0xA3 => HotkeyModifiers.Control,
            0x12 or 0xA4 or 0xA5 => HotkeyModifiers.Alt,
            0x10 or 0xA0 or 0xA1 => HotkeyModifiers.Shift,
            _ => HotkeyModifiers.None
        };
        return modifier != HotkeyModifiers.None;
    }
}

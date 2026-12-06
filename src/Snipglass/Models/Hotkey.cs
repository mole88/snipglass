using System.Windows.Input;

namespace Snipglass.Models;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8
}

public readonly record struct Hotkey(HotkeyModifiers Modifiers, Key Key)
{
    public static Hotkey Default { get; } = new(HotkeyModifiers.Win | HotkeyModifiers.Shift, Key.Q);

    public bool IsEmpty => Key == Key.None && Modifiers == HotkeyModifiers.None;

    public override string ToString() => HotkeyFormatter.Format(this);

    public static Hotkey Parse(string text) => HotkeyFormatter.Parse(text);

    public static Hotkey? TryParse(string? text) => HotkeyFormatter.TryParse(text);
}

public static class HotkeyFormatter
{
    // Order matches the reference strings "Ctrl+Shift+Q" and "Win+Shift+Q" (F1.1, F2.2).
    private static readonly (HotkeyModifiers Flag, string Name)[] ModifierOrder =
    [
        (HotkeyModifiers.Win, "Win"),
        (HotkeyModifiers.Control, "Ctrl"),
        (HotkeyModifiers.Alt, "Alt"),
        (HotkeyModifiers.Shift, "Shift")
    ];

    public static string Format(Hotkey hotkey)
    {
        if (hotkey.IsEmpty)
        {
            return string.Empty;
        }

        var parts = new List<string>(5);
        foreach (var (flag, name) in ModifierOrder)
        {
            if (hotkey.Modifiers.HasFlag(flag))
            {
                parts.Add(name);
            }
        }

        if (hotkey.Key != Key.None)
        {
            parts.Add(FormatKey(hotkey.Key));
        }

        return string.Join("+", parts);
    }

    public static string FormatKey(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num" + (key - Key.NumPad0),
        Key.Snapshot => "PrintScreen",
        _ => key.ToString()
    };

    public static Hotkey Parse(string text)
    {
        if (!TryParse(text, out var hotkey))
        {
            throw new FormatException($"'{text}' is not a valid hotkey.");
        }

        return hotkey;
    }

    public static Hotkey? TryParse(string? text)
    {
        return TryParse(text, out var hotkey) ? hotkey : null;
    }

    private static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        Key key = Key.None;
        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var part in parts)
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= HotkeyModifiers.Control;
                    continue;
                case "alt":
                    modifiers |= HotkeyModifiers.Alt;
                    continue;
                case "shift":
                    modifiers |= HotkeyModifiers.Shift;
                    continue;
                case "win":
                case "windows":
                    modifiers |= HotkeyModifiers.Win;
                    continue;
            }

            if (key != Key.None || !TryParseKey(part, out key))
            {
                return false;
            }
        }

        if (key == Key.None)
        {
            return false;
        }

        hotkey = new Hotkey(modifiers, key);
        return true;
    }

    private static bool TryParseKey(string token, out Key key)
    {
        key = Key.None;

        if (token.Equals("PrintScreen", StringComparison.OrdinalIgnoreCase))
        {
            key = Key.Snapshot;
            return true;
        }

        if (token.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && token.Length == 4 &&
            char.IsDigit(token[3]))
        {
            key = Key.NumPad0 + (token[3] - '0');
            return true;
        }

        if (token.Length == 1)
        {
            var c = char.ToUpperInvariant(token[0]);
            if (c is >= 'A' and <= 'Z')
            {
                key = Key.A + (c - 'A');
                return true;
            }

            if (c is >= '0' and <= '9')
            {
                key = Key.D0 + (c - '0');
                return true;
            }
        }

        return Enum.TryParse(token, ignoreCase: true, out key) && key != Key.None;
    }

    public static bool RequiresModifier(Key key) =>
        key is not (>= Key.F1 and <= Key.F24) && key is not (Key.Snapshot or Key.Pause);

    public static bool IsValid(Hotkey hotkey)
    {
        if (hotkey.Key == Key.None)
        {
            return false;
        }

        return hotkey.Modifiers != HotkeyModifiers.None || !RequiresModifier(hotkey.Key);
    }
}

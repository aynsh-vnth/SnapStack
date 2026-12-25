using System.Windows.Input;

namespace SnapStack.Core;

internal readonly record struct Hotkey(ModifierKeys Modifiers, Key Key)
{
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(Key is >= Key.D0 and <= Key.D9 ? (Key - Key.D0).ToString() : Key.ToString());
        return string.Join("+", parts);
    }

    internal static bool IsAllowed(Key key) => key is >= Key.A and <= Key.Z or
        >= Key.D0 and <= Key.D9 or >= Key.F1 and <= Key.F11 or Key.Space or Key.PrintScreen;

    internal static bool TryParse(string? text, out Hotkey result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 64) return false;
        string[] keys = text.Split('+', StringSplitOptions.TrimEntries);
        if (keys.Length < 2 || keys.Length > 5) return false;
        ModifierKeys modifiers = ModifierKeys.None;
        foreach (var part in keys[..^1])
        {
            var modifier = part.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => ModifierKeys.Control,
                "ALT" => ModifierKeys.Alt,
                "SHIFT" => ModifierKeys.Shift,
                "WIN" => ModifierKeys.Windows,
                _ => ModifierKeys.None
            };
            if (modifier == ModifierKeys.None || (modifiers & modifier) != 0) return false;
            modifiers |= modifier;
        }
        if ((modifiers & ~ModifierKeys.Shift) == ModifierKeys.None) return false;
        var name = keys[^1];
        if (name.Length == 1 && char.IsAsciiDigit(name[0])) name = "D" + name;
        if (name.Length == 0 || !char.IsAsciiLetter(name[0]) || name.Contains(',') ||
            !Enum.TryParse<Key>(name, true, out var key) || !IsAllowed(key)) return false;
        result = new(modifiers, key);
        return true;
    }
}

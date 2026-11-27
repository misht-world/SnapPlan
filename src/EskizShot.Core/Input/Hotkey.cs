using System.Diagnostics.CodeAnalysis;

namespace EskizShot.Core.Input;

/// <summary>Modifier keys of a global hotkey.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>
/// Non-modifier keys allowed in a global hotkey. Platform-neutral: the App maps them to virtual-key codes.
/// </summary>
public enum HotkeyKey
{
    None = 0,
    A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
    D0, D1, D2, D3, D4, D5, D6, D7, D8, D9,
    F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
    F13, F14, F15, F16, F17, F18, F19, F20, F21, F22, F23, F24,
    PrintScreen, Insert, Delete, Home, End, PageUp, PageDown, Pause,
}

/// <summary>
/// A global hotkey such as "Ctrl+Shift+W". Text form: modifiers then key, joined by '+', case-insensitive.
/// A modifier is required, except for PrintScreen and F13–F24 (keys no application uses on their own).
/// </summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, HotkeyKey Key)
{
    public static Hotkey Default { get; } = new(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, HotkeyKey.W);

    private static readonly Dictionary<string, HotkeyModifiers> ModifierNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = HotkeyModifiers.Ctrl,
        ["Control"] = HotkeyModifiers.Ctrl,
        ["Alt"] = HotkeyModifiers.Alt,
        ["Shift"] = HotkeyModifiers.Shift,
        ["Win"] = HotkeyModifiers.Win,
    };

    private static readonly Dictionary<string, HotkeyKey> KeyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PrtSc"] = HotkeyKey.PrintScreen,
        ["PrtScn"] = HotkeyKey.PrintScreen,
        ["Ins"] = HotkeyKey.Insert,
        ["Del"] = HotkeyKey.Delete,
        ["PgUp"] = HotkeyKey.PageUp,
        ["PgDn"] = HotkeyKey.PageDown,
    };

    public static bool TryParse(string? text, [NotNullWhen(true)] out Hotkey? hotkey)
    {
        hotkey = null;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = HotkeyModifiers.None;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (!ModifierNames.TryGetValue(parts[i], out var m) || (modifiers & m) != 0)
                return false;
            modifiers |= m;
        }

        if (!TryParseKey(parts[^1], out var key))
            return false;

        var candidate = new Hotkey(modifiers, key);
        if (!candidate.IsValid)
            return false;

        hotkey = candidate;
        return true;
    }

    public bool IsValid =>
        Key != HotkeyKey.None
        && Enum.IsDefined(Key)
        && (Modifiers != HotkeyModifiers.None || AllowsNoModifier(Key));

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(KeyToString(Key));
        return string.Join('+', parts);
    }

    private static bool TryParseKey(string text, out HotkeyKey key)
    {
        key = HotkeyKey.None;
        if (text.Length == 0)
            return false;
        if (KeyAliases.TryGetValue(text, out key))
            return true;
        if (text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            key = HotkeyKey.D0 + (text[0] - '0');
            return true;
        }
        // Reject numeric strings ("5" handled above, "42" would otherwise parse as an enum value).
        if (char.IsAsciiDigit(text[0]))
            return false;
        return Enum.TryParse(text, ignoreCase: true, out key) && key != HotkeyKey.None && Enum.IsDefined(key);
    }

    private static string KeyToString(HotkeyKey key) =>
        key is >= HotkeyKey.D0 and <= HotkeyKey.D9 ? ((char)('0' + (key - HotkeyKey.D0))).ToString() : key.ToString();

    private static bool AllowsNoModifier(HotkeyKey key) =>
        key is HotkeyKey.PrintScreen or (>= HotkeyKey.F13 and <= HotkeyKey.F24);
}

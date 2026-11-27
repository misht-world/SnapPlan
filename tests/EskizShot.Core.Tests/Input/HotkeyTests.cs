using EskizShot.Core.Input;

namespace EskizShot.Core.Tests.Input;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Shift+W", HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, HotkeyKey.W)]
    [InlineData("ctrl + shift + w", HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, HotkeyKey.W)]
    [InlineData("Shift+Ctrl+W", HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, HotkeyKey.W)]
    [InlineData("Control+Alt+F5", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, HotkeyKey.F5)]
    [InlineData("Win+Shift+S", HotkeyModifiers.Win | HotkeyModifiers.Shift, HotkeyKey.S)]
    [InlineData("Ctrl+1", HotkeyModifiers.Ctrl, HotkeyKey.D1)]
    [InlineData("Alt+PrtSc", HotkeyModifiers.Alt, HotkeyKey.PrintScreen)]
    [InlineData("PrintScreen", HotkeyModifiers.None, HotkeyKey.PrintScreen)]
    [InlineData("F13", HotkeyModifiers.None, HotkeyKey.F13)]
    [InlineData("Ctrl+PgDn", HotkeyModifiers.Ctrl, HotkeyKey.PageDown)]
    public void TryParse_accepts_valid_text(string text, HotkeyModifiers modifiers, HotkeyKey key)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(new Hotkey(modifiers, key), hotkey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("W")]               // no modifier
    [InlineData("F5")]              // ordinary F-key needs a modifier
    [InlineData("Ctrl+Shift")]      // no key
    [InlineData("Ctrl+")]
    [InlineData("+W")]
    [InlineData("Ctrl+Ctrl+W")]     // duplicate modifier
    [InlineData("Ctrl+Foo")]        // unknown key
    [InlineData("Hyper+W")]         // unknown modifier
    [InlineData("Ctrl+42")]         // numeric enum value must not parse
    [InlineData("Ctrl+None")]
    [InlineData("Ctrl+W+Shift")]    // key must be last
    public void TryParse_rejects_invalid_text(string? text)
    {
        Assert.False(Hotkey.TryParse(text, out var hotkey));
        Assert.Null(hotkey);
    }

    [Theory]
    [InlineData("shift+ctrl+w", "Ctrl+Shift+W")]
    [InlineData("Win+Alt+Ctrl+Shift+F24", "Ctrl+Alt+Shift+Win+F24")]
    [InlineData("Ctrl+7", "Ctrl+7")]
    [InlineData("Ctrl+Del", "Ctrl+Delete")]
    public void ToString_is_canonical_and_round_trips(string input, string expected)
    {
        Assert.True(Hotkey.TryParse(input, out var hotkey));
        Assert.Equal(expected, hotkey.Value.ToString());
        Assert.True(Hotkey.TryParse(expected, out var again));
        Assert.Equal(hotkey, again);
    }

    [Fact]
    public void Default_is_Ctrl_Shift_W()
    {
        Assert.Equal("Ctrl+Shift+W", Hotkey.Default.ToString());
        Assert.True(Hotkey.Default.IsValid);
    }
}

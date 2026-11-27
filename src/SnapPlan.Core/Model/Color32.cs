using System.Globalization;

namespace SnapPlan.Core.Model;

/// <summary>An sRGB colour with alpha.</summary>
public readonly record struct Color32(byte A, byte R, byte G, byte B)
{
    public static Color32 FromRgb(byte r, byte g, byte b) => new(255, r, g, b);

    /// <summary>Parses "#RRGGBB" or "#AARRGGBB".</summary>
    public static Color32 FromHex(string hex)
    {
        var s = hex.TrimStart('#');
        uint v = uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return s.Length switch
        {
            6 => new Color32(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v),
            8 => new Color32((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v),
            _ => throw new FormatException($"Expected #RRGGBB or #AARRGGBB, got \"{hex}\"."),
        };
    }

    public Color32 WithAlpha(byte alpha) => this with { A = alpha };

    public override string ToString() => A == 255 ? $"#{R:X2}{G:X2}{B:X2}" : $"#{A:X2}{R:X2}{G:X2}{B:X2}";
}

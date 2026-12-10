using System.Globalization;

namespace FluentPdf;

/// <summary>An RGB color.</summary>
/// <param name="R">Red, 0-255.</param>
/// <param name="G">Green, 0-255.</param>
/// <param name="B">Blue, 0-255.</param>
public readonly record struct Color(byte R, byte G, byte B)
{
    /// <summary>Black (#000000).</summary>
    public static Color Black { get; } = new(0, 0, 0);

    /// <summary>White (#FFFFFF).</summary>
    public static Color White { get; } = new(255, 255, 255);

    /// <summary>Dark gray (#404040), softer than black for secondary text.</summary>
    public static Color DarkGray { get; } = new(64, 64, 64);

    /// <summary>Gray (#808080).</summary>
    public static Color Gray { get; } = new(128, 128, 128);

    /// <summary>Light gray (#D3D3D3), good for borders.</summary>
    public static Color LightGray { get; } = new(211, 211, 211);

    /// <summary>A very light gray (#F3F4F6), good for striped table rows.</summary>
    public static Color WhiteSmoke { get; } = new(243, 244, 246);

    /// <summary>Red (#DC2626).</summary>
    public static Color Red { get; } = new(220, 38, 38);

    /// <summary>Green (#16A34A).</summary>
    public static Color Green { get; } = new(22, 163, 74);

    /// <summary>Blue (#2563EB).</summary>
    public static Color Blue { get; } = new(37, 99, 235);

    /// <summary>
    /// Parses a hex color such as <c>"#1E3A8A"</c>, <c>"1E3A8A"</c> or the short form <c>"#FFF"</c>.
    /// </summary>
    /// <exception cref="FormatException">The text is not a valid hex color.</exception>
    public static Color FromHex(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);

        var digits = hex.StartsWith('#') ? hex[1..] : hex;
        if (digits.Length == 3)
        {
            digits = string.Concat(digits[0], digits[0], digits[1], digits[1], digits[2], digits[2]);
        }

        if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            throw new FormatException($"'{hex}' is not a valid hex color. Use a format like \"#1E3A8A\".");
        }

        return new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    /// <summary>The color as a hex string, e.g. <c>#1E3A8A</c>.</summary>
    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

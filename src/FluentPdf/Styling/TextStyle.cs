using FluentPdf.Fonts;

namespace FluentPdf;

/// <summary>
/// Describes how text looks: font, size, weight, color and alignment.
/// </summary>
/// <remarks>
/// A style is immutable: every method returns a new style and leaves the original untouched.
/// You can therefore keep styles in fields and reuse them safely:
/// <code>
/// var heading = TextStyle.Default.FontSize(18).Bold();
/// content.Text("Invoice", heading);
/// </code>
/// </remarks>
public sealed record TextStyle
{
    /// <summary>Helvetica, 10 points, black, left aligned.</summary>
    public static TextStyle Default { get; } = new();

    internal FontFamily Family { get; private init; } = FontFamily.Helvetica;

    /// <summary>An embedded font that replaces <see cref="Family"/>, or null to use a built-in font.</summary>
    internal PdfFont? EmbeddedFont { get; private init; }

    internal float Size { get; private init; } = 10f;

    internal bool IsBold { get; private init; }

    internal bool IsItalic { get; private init; }

    internal Color TextColor { get; private init; } = Color.Black;

    internal Alignment TextAlignment { get; private init; } = Alignment.Left;

    internal float LineHeightFactor { get; private init; } = 1.2f;

    /// <summary>Uses one of the fonts built into every PDF reader.</summary>
    public TextStyle Font(FontFamily family) => this with { Family = family, EmbeddedFont = null };

    /// <summary>Uses a TrueType font that is embedded in the document.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="font"/> is null.</exception>
    public TextStyle Font(PdfFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        return this with { EmbeddedFont = font };
    }

    /// <summary>Sets the font size in points.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The size is not a positive number.</exception>
    public TextStyle FontSize(float points)
    {
        if (!float.IsFinite(points) || points <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(points), points, "The font size must be a positive number.");
        }

        return this with { Size = points };
    }

    /// <summary>Makes the text bold (or not bold when <paramref name="bold"/> is false).</summary>
    public TextStyle Bold(bool bold = true) => this with { IsBold = bold };

    /// <summary>Makes the text italic (or upright when <paramref name="italic"/> is false).</summary>
    public TextStyle Italic(bool italic = true) => this with { IsItalic = italic };

    /// <summary>Sets the text color.</summary>
    public TextStyle FontColor(Color color) => this with { TextColor = color };

    /// <summary>Sets the text color from a hex string such as <c>"#1E3A8A"</c>.</summary>
    public TextStyle FontColor(string hex) => FontColor(Color.FromHex(hex));

    /// <summary>Sets the horizontal alignment.</summary>
    public TextStyle Align(Alignment alignment) => this with { TextAlignment = alignment };

    /// <summary>Aligns text to the left edge.</summary>
    public TextStyle AlignLeft() => Align(Alignment.Left);

    /// <summary>Centers the text.</summary>
    public TextStyle AlignCenter() => Align(Alignment.Center);

    /// <summary>Aligns text to the right edge.</summary>
    public TextStyle AlignRight() => Align(Alignment.Right);

    /// <summary>
    /// Sets the line height as a multiple of the font size. The default is 1.2.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The factor is not a positive number.</exception>
    public TextStyle LineHeight(float factor)
    {
        if (!float.IsFinite(factor) || factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor), factor, "The line height must be a positive number.");
        }

        return this with { LineHeightFactor = factor };
    }

    /// <summary>The PDF font face that matches this style.</summary>
    internal FontFace ResolveFont() =>
        EmbeddedFont?.GetFace(IsBold, IsItalic) ?? StandardFont.Get(Family, IsBold, IsItalic);

    /// <summary>The height of one line of text in points.</summary>
    internal float LineHeightInPoints => Size * LineHeightFactor;
}

namespace FluentPdf.Fonts;

/// <summary>
/// Glyph widths and vertical metrics of a font, in 1/1000 of an em (the unit used by AFM files).
/// </summary>
internal sealed class FontMetrics
{
    private const int FirstCode = 32;
    private readonly short[] _widths;

    public FontMetrics(int ascender, int descender, short[] widths)
    {
        Ascender = ascender;
        Descender = descender;
        _widths = widths;
    }

    /// <summary>Height above the baseline, in 1/1000 em.</summary>
    public int Ascender { get; }

    /// <summary>Depth below the baseline as a negative number, in 1/1000 em.</summary>
    public int Descender { get; }

    /// <summary>Width of the text in points when set at the given font size.</summary>
    public float MeasureWidth(string text, float fontSize)
    {
        var total = 0;
        foreach (var c in text)
        {
            total += GetWidth(WinAnsiEncoding.Encode(c));
        }

        return total * fontSize / 1000f;
    }

    private int GetWidth(byte code) => code < FirstCode ? 0 : _widths[code - FirstCode];
}

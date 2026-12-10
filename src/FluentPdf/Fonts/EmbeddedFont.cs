using System.Text;
using FluentPdf.Fonts.TrueType;
using FluentPdf.Rendering;

namespace FluentPdf.Fonts;

/// <summary>
/// A TrueType font face that is embedded in the PDF. It can show any character the font has a glyph for.
/// </summary>
internal sealed class EmbeddedFont : FontFace
{
    // Look-alike characters to try when the font lacks the original one. .NET uses several of them
    // when formatting numbers, e.g. U+2212 (minus sign) in sv-SE, U+202F (narrow space) in fr-FR
    // and U+FFE5 (full-width yen sign) in ja-JP.
    private static readonly Dictionary<int, int[]> Substitutes = new()
    {
        ['−'] = ['-'],
        ['‐'] = ['-'],
        ['‑'] = ['-'],
        [' '] = [' ', ' '],
        [' '] = [' ', ' '],
        [' '] = [' '],
        [' '] = [' '],
        [' '] = [' '],
        [' '] = [' '],
        ['\uFFE5'] = ['\u00A5'],
    };

    public EmbeddedFont(TrueTypeFont font)
    {
        Font = font;
    }

    public TrueTypeFont Font { get; }

    public override string Name => Font.PostScriptName;

    public override int Ascender => ToThousandths(Font.Ascender);

    public override int Descender => ToThousandths(Font.Descender);

    public override float MeasureWidth(string text, float fontSize)
    {
        var total = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            total += Font.GetAdvanceWidth(Map(rune).Glyph);
        }

        return total * fontSize / Font.UnitsPerEm;
    }

    /// <summary>The glyph used to show a character (0 when the font has none).</summary>
    public int GetGlyphId(Rune rune) => Map(rune).Glyph;

    /// <summary>
    /// The glyph used to show a character, and the code point that glyph was found for. They differ from
    /// the character when a tab is drawn as a space or a missing character is replaced by a look-alike.
    /// Measuring and drawing both use this method, so text is always drawn exactly as wide as it was measured.
    /// </summary>
    public (int Glyph, int CodePoint) Map(Rune rune)
    {
        var codePoint = rune.Value == '\t' ? ' ' : rune.Value;
        var glyph = Font.GetGlyphId(codePoint);
        if (glyph != 0 || !Substitutes.TryGetValue(codePoint, out var substitutes))
        {
            return (glyph, codePoint);
        }

        foreach (var substitute in substitutes)
        {
            glyph = Font.GetGlyphId(substitute);
            if (glyph != 0)
            {
                return (glyph, substitute);
            }
        }

        return (0, codePoint);
    }

    /// <summary>Converts font units to the 1/1000 em PDF uses for font metrics.</summary>
    public int ToThousandths(int fontUnits) => (int)Math.Round(fontUnits * 1000.0 / Font.UnitsPerEm);

    public override FontResource CreateResource(string resourceName) => new EmbeddedFontResource(resourceName, this);
}

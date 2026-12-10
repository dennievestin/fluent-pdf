using System.Globalization;
using System.Text;
using FluentPdf.Fonts;
using FluentPdf.Fonts.TrueType;
using FluentPdf.Pdf;

namespace FluentPdf.Rendering;

/// <summary>
/// An embedded TrueType font as used by one document. It remembers which glyphs the pages use and,
/// once all pages are drawn, embeds a subset of the font that holds exactly those glyphs.
/// </summary>
/// <remarks>
/// The font is written as a Type 0 (composite) font with the Identity-H encoding: every character
/// in a content stream is a two-byte glyph id. This is how PDF shows text beyond 256 characters.
/// A ToUnicode map turns the glyph ids back into text, so text can be copied and searched.
/// </remarks>
internal sealed class EmbeddedFontResource : FontResource
{
    private const int MaxEntriesPerBlock = 100; // The CMap format allows at most 100 entries per block.

    private readonly EmbeddedFont _font;
    private readonly SortedDictionary<int, int> _codePointByGlyph = new();

    public EmbeddedFontResource(string name, EmbeddedFont font)
        : base(name)
    {
        _font = font;
    }

    public override string Encode(string text)
    {
        var hex = new StringBuilder(2 + text.Length * 4).Append('<');
        foreach (var rune in text.EnumerateRunes())
        {
            var (glyph, codePoint) = _font.Map(rune);
            if (glyph != 0)
            {
                RememberCodePoint(glyph, codePoint);
            }

            hex.Append(glyph.ToString("X4", CultureInfo.InvariantCulture));
        }

        return hex.Append('>').ToString();
    }

    /// <summary>
    /// Remembers which character a glyph shows, for the ToUnicode map. Several characters can share a
    /// glyph (some fonts draw U+00A0 with the space glyph); the lowest code point wins, so the map does
    /// not depend on which text happened to be drawn first.
    /// </summary>
    private void RememberCodePoint(int glyph, int codePoint)
    {
        if (!_codePointByGlyph.TryGetValue(glyph, out var known) || codePoint < known)
        {
            _codePointByGlyph[glyph] = codePoint;
        }
    }

    public override int Write(PdfWriter writer)
    {
        var font = _font.Font;
        var subset = !font.ForbidsSubsetting;
        var fontFile = subset ? TrueTypeSubsetter.Subset(font, _codePointByGlyph.Keys) : font.Data;

        // Fonts that are subset carry a six-letter tag; it is derived from the content so output stays deterministic.
        var baseFont = subset ? $"{SubsetTag(font.PostScriptName, _codePointByGlyph.Keys)}+{font.PostScriptName}" : font.PostScriptName;

        var fontFileId = writer.WriteStream(
            $"/Length1 {fontFile.Length} /Filter /FlateDecode", PdfFormat.Deflate(fontFile));

        var (xMin, yMin, xMax, yMax) = font.BoundingBox;
        var descriptorId = writer.WriteObject(
            $"<< /Type /FontDescriptor /FontName /{baseFont} /Flags {DescriptorFlags(font)} " +
            $"/FontBBox [{_font.ToThousandths(xMin)} {_font.ToThousandths(yMin)} {_font.ToThousandths(xMax)} {_font.ToThousandths(yMax)}] " +
            $"/ItalicAngle {PdfFormat.Number(font.ItalicAngle)} /Ascent {_font.Ascender} /Descent {_font.Descender} " +
            $"/CapHeight {_font.ToThousandths(font.CapHeight)} /StemV {StemV(font.Weight)} " +
            $"/FontFile2 {PdfFormat.Reference(fontFileId)} >>");

        var cidFontId = writer.WriteObject(
            $"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /{baseFont} " +
            "/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> " +
            $"/FontDescriptor {PdfFormat.Reference(descriptorId)} /CIDToGIDMap /Identity " +
            $"/DW {_font.ToThousandths(font.GetAdvanceWidth(0))} /W {WidthArray()} >>");

        var toUnicode = Encoding.ASCII.GetBytes(ToUnicodeMap());
        var toUnicodeId = writer.WriteStream("/Filter /FlateDecode", PdfFormat.Deflate(toUnicode));

        return writer.WriteObject(
            $"<< /Type /Font /Subtype /Type0 /BaseFont /{baseFont} /Encoding /Identity-H " +
            $"/DescendantFonts [{PdfFormat.Reference(cidFontId)}] /ToUnicode {PdfFormat.Reference(toUnicodeId)} >>");
    }

    /// <summary>The widths of the used glyphs, grouped into runs of consecutive ids: <c>[3 [500 600] 10 [250]]</c>.</summary>
    private string WidthArray()
    {
        var result = new StringBuilder("[");
        var previous = -2;

        foreach (var glyph in _codePointByGlyph.Keys)
        {
            if (glyph != previous + 1)
            {
                if (previous >= 0)
                {
                    result.Append("] ");
                }

                result.Append(glyph.ToString(CultureInfo.InvariantCulture)).Append(" [");
            }
            else
            {
                result.Append(' ');
            }

            result.Append(_font.ToThousandths(_font.Font.GetAdvanceWidth(glyph)).ToString(CultureInfo.InvariantCulture));
            previous = glyph;
        }

        if (previous >= 0)
        {
            result.Append(']');
        }

        return result.Append(']').ToString();
    }

    private string ToUnicodeMap()
    {
        var map = new StringBuilder()
            .Append("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n")
            .Append("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n")
            .Append("/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n")
            .Append("1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");

        foreach (var block in _codePointByGlyph.Chunk(MaxEntriesPerBlock))
        {
            map.Append(block.Length.ToString(CultureInfo.InvariantCulture)).Append(" beginbfchar\n");
            foreach (var (glyph, codePoint) in block)
            {
                var text = char.ConvertFromUtf32(codePoint);
                map.Append('<').Append(glyph.ToString("X4", CultureInfo.InvariantCulture)).Append("> <")
                    .Append(Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text))).Append(">\n");
            }

            map.Append("endbfchar\n");
        }

        return map.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n").ToString();
    }

    private static int DescriptorFlags(TrueTypeFont font)
    {
        const int FixedPitch = 1;
        const int Symbolic = 4; // Required for fonts that are not limited to the standard Latin character set.
        const int Italic = 64;
        return Symbolic | (font.IsFixedPitch ? FixedPitch : 0) | (font.IsItalic ? Italic : 0);
    }

    /// <summary>An estimate of the vertical stem width, which PDF requires but TrueType does not store.</summary>
    private static int StemV(int weight) => 10 + 220 * Math.Max(0, weight - 50) / 900;

    private static string SubsetTag(string fontName, IEnumerable<int> glyphs)
    {
        // FNV-1a over the font name and the glyph ids.
        var hash = 2166136261u;
        foreach (var value in fontName.Select(c => (int)c).Concat(glyphs))
        {
            hash = unchecked((hash ^ (uint)value) * 16777619u);
        }

        var tag = new char[6];
        for (var i = 0; i < tag.Length; i++)
        {
            tag[i] = (char)('A' + hash % 26);
            hash /= 26;
        }

        return new string(tag);
    }
}

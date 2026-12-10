using System.Buffers.Binary;
using System.Text;
using FluentPdf.Fonts;
using FluentPdf.Fonts.TrueType;
using FluentPdf.Layout;
using FluentPdf.Tests.Helpers;

namespace FluentPdf.Tests;

public class FontTests
{
    private static readonly string FontPath = Path.Combine(AppContext.BaseDirectory, "assets", "NotoSans-Regular.ttf");
    private static readonly string BoldFontPath = Path.Combine(AppContext.BaseDirectory, "assets", "NotoSans-Bold.ttf");
    private static readonly Lazy<byte[]> FontBytes = new(() => File.ReadAllBytes(FontPath));

    private static TrueTypeFont LoadFont() => TrueTypeFont.Parse(FontBytes.Value);

    [Fact]
    public void Reads_the_font_tables()
    {
        var font = LoadFont();

        Assert.Equal("NotoSans-Regular", font.PostScriptName);
        Assert.Equal(1000, font.UnitsPerEm);
        Assert.Equal(1069, font.Ascender);
        Assert.Equal(-293, font.Descender);
        Assert.NotEqual(0, font.GetGlyphId('A'));
        Assert.NotEqual(0, font.GetGlyphId('Ω'));
        Assert.Equal(0, font.GetGlyphId(0x2192)); // Noto Sans has no arrows: the missing glyph is used.
    }

    [Fact]
    public void Measures_text_with_the_font_advance_widths()
    {
        // The advance widths of H, e, l, l, o in Noto Sans add up to 2426 units of 1000 per em.
        var width = new EmbeddedFont(LoadFont()).MeasureWidth("Hello", 10);

        Assert.Equal(24.26f, width, precision: 3);
    }

    [Fact]
    public void Characters_outside_the_basic_plane_are_measured_once()
    {
        var font = new EmbeddedFont(LoadFont());

        // U+1F600 is one character stored as two UTF-16 code units; it maps to the missing glyph.
        var missingGlyphWidth = font.MeasureWidth("￿", 10);
        Assert.Equal(missingGlyphWidth, font.MeasureWidth("\U0001F600", 10), precision: 3);
    }

    [Fact]
    public void Full_width_yen_sign_falls_back_to_the_yen_sign()
    {
        // ja-JP currency formatting uses U+FFE5, which Noto Sans lacks; it has the ordinary ¥ (U+00A5).
        var font = new EmbeddedFont(LoadFont());
        var yen = font.Font.GetGlyphId(0x00A5);

        Assert.Equal(0, font.Font.GetGlyphId(0xFFE5));
        Assert.NotEqual(0, yen);
        Assert.Equal(yen, font.GetGlyphId(new System.Text.Rune(0xFFE5)));
    }

    [Fact]
    public void Embeds_the_font_as_a_composite_font_with_a_unicode_map()
    {
        var noto = PdfFont.FromFile(FontPath);
        var pdf = new PdfInspector(PdfDocument.Create()
            .DefaultTextStyle(s => s.Font(noto))
            .Content(c => c.Text("Γειά σου, Åsa!"))
            .ToArray());

        Assert.Contains("/Subtype /Type0", pdf.Text, StringComparison.Ordinal);
        Assert.Contains("/Encoding /Identity-H", pdf.Text, StringComparison.Ordinal);
        Assert.Contains("/Subtype /CIDFontType2", pdf.Text, StringComparison.Ordinal);
        Assert.Contains("/CIDToGIDMap /Identity", pdf.Text, StringComparison.Ordinal);
        Assert.Matches(@"/BaseFont /[A-Z]{6}\+NotoSans-Regular", pdf.Text);

        // Text is written as two-byte glyph ids, and the ToUnicode map turns them back into text.
        Assert.Contains("> Tj", pdf.PageContents().Single(), StringComparison.Ordinal);
        var cmap = Assert.Single(pdf.CMaps());
        Assert.Contains("<0393>", cmap, StringComparison.Ordinal); // Γ
        Assert.Contains("<00C5>", cmap, StringComparison.Ordinal); // Å
    }

    [Fact]
    public void Embedded_font_documents_have_a_valid_cross_reference_table()
    {
        var pdf = new PdfInspector(PdfDocument.Create()
            .DefaultTextStyle(s => s.Font(PdfFont.FromFile(FontPath)))
            .Content(c => c.Text("Καλημέρα"))
            .ToArray());

        foreach (var (offset, index) in pdf.CrossReferenceOffsets().Select((offset, index) => (offset, index)))
        {
            Assert.StartsWith($"{index + 1} 0 obj", pdf.Text[(int)offset..], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Embeds_only_the_glyphs_the_document_uses()
    {
        var pdf = new PdfInspector(PdfDocument.Create()
            .DefaultTextStyle(s => s.Font(PdfFont.FromFile(FontPath)))
            .Content(c => c.Text("Hello"))
            .ToArray());

        var embedded = Assert.Single(pdf.FontFiles());
        Assert.True(embedded.Length < FontBytes.Value.Length / 4, $"The subset is {embedded.Length} bytes.");

        var original = LoadFont();
        var glyphLengths = GlyphLengths(embedded);
        Assert.Equal(original.GlyphCount, glyphLengths.Length); // Glyph ids are kept as they are.
        Assert.NotEqual(0, glyphLengths[original.GetGlyphId('H')]);
        Assert.Equal(0, glyphLengths[original.GetGlyphId('Z')]);
        Assert.NotEqual(0, glyphLengths[0]); // The missing-glyph box is always kept.
    }

    [Fact]
    public void Subset_keeps_the_parts_of_composite_glyphs()
    {
        var font = LoadFont();
        var aRing = font.GetGlyphId('å'); // In Noto Sans "å" is built from "a" and a ring accent.

        var glyphs = TrueTypeSubsetter.CollectGlyphs(font, [aRing]);

        Assert.Contains(font.GetGlyphId('a'), glyphs);
        Assert.True(glyphs.Count >= 4, "Expected the missing glyph, å, a and the ring.");
        var glyphLengths = GlyphLengths(TrueTypeSubsetter.Subset(font, [aRing]));
        Assert.All(glyphs, glyph => Assert.NotEqual(0, glyphLengths[glyph]));
    }

    [Fact]
    public void Subset_has_a_valid_checksum()
    {
        var subset = TrueTypeSubsetter.Subset(LoadFont(), [LoadFont().GetGlyphId('A')]);

        // A correct checkSumAdjustment makes the checksum of the whole file this magic number.
        Assert.Equal(0xB1B0AFBA, TrueTypeSubsetter.Checksum(subset));
    }

    [Fact]
    public void Missing_bold_face_falls_back_to_the_regular_face()
    {
        var regularOnly = PdfFont.FromFile(FontPath);
        var family = regularOnly.WithBold(BoldFontPath);

        Assert.Equal("NotoSans-Regular", TextStyle.Default.Font(regularOnly).Bold().ResolveFont().Name);
        Assert.Equal("NotoSans-Bold", TextStyle.Default.Font(family).Bold().ResolveFont().Name);
        Assert.Equal("NotoSans-Bold", TextStyle.Default.Font(family).Bold().Italic().ResolveFont().Name);
        Assert.Equal("NotoSans-Regular", TextStyle.Default.Font(family).Italic().ResolveFont().Name);
    }

    [Fact]
    public void Choosing_a_built_in_font_replaces_an_embedded_font()
    {
        var style = TextStyle.Default.Font(PdfFont.FromFile(FontPath)).Font(FontFamily.Times);

        Assert.Equal("Times-Roman", style.ResolveFont().Name);
    }

    [Fact]
    public void Embedded_font_output_is_deterministic()
    {
        var noto = PdfFont.FromFile(FontPath);
        byte[] Create() => PdfDocument.Create()
            .Metadata(m => m.CreationDate(new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero)))
            .DefaultTextStyle(s => s.Font(noto))
            .Content(c => c.Text("Göteborg – Αθήνα – Hà Nội"))
            .ToArray();

        Assert.Equal(Create(), Create());
    }

    [Fact]
    public void Rejects_data_that_is_not_a_font()
    {
        Assert.Throws<NotSupportedException>(() => PdfFont.FromBytes(Encoding.ASCII.GetBytes("This is not a font file")));
    }

    [Theory]
    [InlineData("OTTO")]
    [InlineData("ttcf")]
    public void Rejects_unsupported_font_formats(string signature)
    {
        var bytes = (byte[])FontBytes.Value.Clone();
        Encoding.ASCII.GetBytes(signature).CopyTo(bytes, 0);

        Assert.Throws<NotSupportedException>(() => PdfFont.FromBytes(bytes));
    }

    [Fact]
    public void Rejects_fonts_whose_license_forbids_embedding()
    {
        var bytes = (byte[])FontBytes.Value.Clone();
        var os2 = FindTable(bytes, "OS/2");
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(os2 + 8), 0x0002); // fsType: restricted license embedding.

        var error = Assert.Throws<NotSupportedException>(() => PdfFont.FromBytes(bytes));
        Assert.Contains("license", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Embeds_the_whole_font_when_its_license_forbids_subsetting()
    {
        var bytes = (byte[])FontBytes.Value.Clone();
        var os2 = FindTable(bytes, "OS/2");
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(os2 + 8), 0x0100); // fsType: no subsetting.

        var pdf = new PdfInspector(PdfDocument.Create()
            .DefaultTextStyle(s => s.Font(PdfFont.FromBytes(bytes)))
            .Content(c => c.Text("Hello"))
            .ToArray());

        Assert.Equal(bytes, Assert.Single(pdf.FontFiles()));
        Assert.Contains("/BaseFont /NotoSans-Regular", pdf.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(20)] // Cut inside the table directory.
    [InlineData(2000)] // Cut inside the tables.
    public void Rejects_a_truncated_font(int length)
    {
        var truncated = FontBytes.Value.AsSpan(0, length).ToArray();

        Assert.Throws<InvalidDataException>(() => PdfFont.FromBytes(truncated));
    }

    [Fact]
    public void Unicode_map_does_not_depend_on_drawing_order()
    {
        // A tab is drawn with the space glyph. Drawn first, it must not make every space copy as a tab.
        var pdf = new PdfInspector(PdfDocument.Create()
            .DefaultTextStyle(s => s.Font(PdfFont.FromFile(FontPath)))
            .Content(c => c.Text("a\tb").Text("c d"))
            .ToArray());

        var spaceGlyph = LoadFont().GetGlyphId(' ');
        Assert.Contains($"<{spaceGlyph:X4}> <0020>", Assert.Single(pdf.CMaps()), StringComparison.Ordinal);
    }

    [Fact]
    public void Long_words_are_never_split_inside_a_character()
    {
        // Each "𝐀" is a surrogate pair; a narrow column forces the word to be broken.
        var word = string.Concat(Enumerable.Repeat("\U0001D400", 20));

        var lines = TextWrapper.Wrap(word, TextStyle.Default.Font(PdfFont.FromFile(FontPath)), maxWidth: 20);

        Assert.True(lines.Count > 1);
        Assert.All(lines, line => Assert.False(char.IsHighSurrogate(line[^1]), "A line ends inside a surrogate pair."));
        Assert.Equal(word, string.Concat(lines));
    }

    /// <summary>
    /// The size of each glyph in a subset, read from its loca table (always long offsets). The subset has
    /// no character map, so it cannot be loaded as a font for text.
    /// </summary>
    private static int[] GlyphLengths(byte[] subset)
    {
        var glyphCount = BinaryPrimitives.ReadUInt16BigEndian(subset.AsSpan(FindTable(subset, "maxp") + 4));
        var loca = FindTable(subset, "loca");
        return Enumerable.Range(0, glyphCount)
            .Select(glyph => (int)(BinaryPrimitives.ReadUInt32BigEndian(subset.AsSpan(loca + (glyph + 1) * 4))
                                   - BinaryPrimitives.ReadUInt32BigEndian(subset.AsSpan(loca + glyph * 4))))
            .ToArray();
    }

    private static int FindTable(byte[] font, string tag)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        for (var i = 0; i < count; i++)
        {
            var record = 12 + i * 16;
            if (Encoding.ASCII.GetString(font, record, 4) == tag)
            {
                return (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(record + 8));
            }
        }

        throw new InvalidOperationException($"The font has no {tag} table.");
    }

    [Fact]
    public void Rejects_a_character_map_with_huge_overlapping_ranges_quickly()
    {
        // Replace the character map with a format 12 table of 1 000 groups that each claim every
        // Unicode code point. Read naively that is over a billion steps.
        const int Groups = 1_000;
        var bytes = (byte[])FontBytes.Value.Clone();
        var cmap = FindTable(bytes, "cmap");
        var span = bytes.AsSpan(cmap);
        BinaryPrimitives.WriteUInt16BigEndian(span, 0); // Version.
        BinaryPrimitives.WriteUInt16BigEndian(span[2..], 1); // One encoding record:
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], 3); // Windows,
        BinaryPrimitives.WriteUInt16BigEndian(span[6..], 10); // full Unicode,
        BinaryPrimitives.WriteUInt32BigEndian(span[8..], 12); // subtable right after it.
        var subtable = span[12..];
        BinaryPrimitives.WriteUInt16BigEndian(subtable, 12); // Format 12.
        BinaryPrimitives.WriteUInt32BigEndian(subtable[4..], 16 + Groups * 12); // Length.
        BinaryPrimitives.WriteUInt32BigEndian(subtable[12..], Groups);
        for (var i = 0; i < Groups; i++)
        {
            var group = subtable[(16 + i * 12)..];
            BinaryPrimitives.WriteUInt32BigEndian(group, 0); // First code point.
            BinaryPrimitives.WriteUInt32BigEndian(group[4..], 0x10FFFF); // Last code point.
            BinaryPrimitives.WriteUInt32BigEndian(group[8..], 1); // First glyph.
        }

        var timer = System.Diagnostics.Stopwatch.StartNew();
        Assert.Throws<InvalidDataException>(() => PdfFont.FromBytes(bytes));
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(5), $"Loading took {timer.Elapsed}.");
    }

    [Fact]
    public void Rejects_a_basic_character_map_with_overlapping_segments_quickly()
    {
        // Replace the character map with a format 4 table of 1 000 segments that each cover the
        // whole Basic Multilingual Plane.
        const int Segments = 1_000;
        var bytes = (byte[])FontBytes.Value.Clone();
        var cmap = FindTable(bytes, "cmap");
        var span = bytes.AsSpan(cmap);
        BinaryPrimitives.WriteUInt16BigEndian(span, 0); // Version.
        BinaryPrimitives.WriteUInt16BigEndian(span[2..], 1); // One encoding record:
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], 3); // Windows,
        BinaryPrimitives.WriteUInt16BigEndian(span[6..], 1); // Unicode BMP,
        BinaryPrimitives.WriteUInt32BigEndian(span[8..], 12); // subtable right after it.
        var subtable = span[12..];
        BinaryPrimitives.WriteUInt16BigEndian(subtable, 4); // Format 4.
        BinaryPrimitives.WriteUInt16BigEndian(subtable[6..], Segments * 2);
        var endCodes = subtable[14..];
        var startCodes = endCodes[(Segments * 2 + 2)..];
        var rest = startCodes[(Segments * 2)..]; // Deltas, then range offsets.
        rest[..(Segments * 4)].Clear();
        for (var i = 0; i < Segments; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(endCodes[(i * 2)..], 0xFFFE);
            BinaryPrimitives.WriteUInt16BigEndian(startCodes[(i * 2)..], 0);
        }

        var timer = System.Diagnostics.Stopwatch.StartNew();
        Assert.Throws<InvalidDataException>(() => PdfFont.FromBytes(bytes));
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(5), $"Loading took {timer.Elapsed}.");
    }
}

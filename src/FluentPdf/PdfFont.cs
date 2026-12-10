using FluentPdf.Fonts;
using FluentPdf.Fonts.TrueType;

namespace FluentPdf;

/// <summary>
/// A TrueType font (.ttf) to embed in documents. Use it for characters the built-in fonts do not
/// have, such as Greek, Cyrillic or Korean, or simply to give a document your own typeface.
/// </summary>
/// <remarks>
/// <para>
/// Only the glyphs a document actually uses are embedded, so even a large font adds little to the file.
/// </para>
/// <para>
/// A font file holds one face, such as regular or bold. Add the other faces of the family with
/// <see cref="WithBold(PdfFont)"/>, <see cref="WithItalic(PdfFont)"/> and <see cref="WithBoldItalic(PdfFont)"/>
/// so that <see cref="TextStyle.Bold"/> and <see cref="TextStyle.Italic"/> pick the right one.
/// When a face is missing, the closest one that was added is used; text is never made bold or
/// slanted artificially.
/// </para>
/// <code>
/// var noto = PdfFont.FromFile("NotoSans-Regular.ttf")
///     .WithBold("NotoSans-Bold.ttf");
///
/// PdfDocument.Create()
///     .DefaultTextStyle(s => s.Font(noto))
///     .Content(c => c.Text("Καλημέρα", s => s.Bold()));
/// </code>
/// <para>
/// A <see cref="PdfFont"/> is immutable and can be shared between documents and threads. The
/// <c>With</c> methods return a new font and leave the original unchanged.
/// </para>
/// </remarks>
public sealed class PdfFont
{
    private readonly EmbeddedFont _regular;
    private readonly EmbeddedFont? _bold;
    private readonly EmbeddedFont? _italic;
    private readonly EmbeddedFont? _boldItalic;

    private PdfFont(EmbeddedFont regular, EmbeddedFont? bold, EmbeddedFont? italic, EmbeddedFont? boldItalic)
    {
        _regular = regular;
        _bold = bold;
        _italic = italic;
        _boldItalic = boldItalic;
    }

    /// <summary>The PostScript name of the regular face, e.g. <c>NotoSans-Regular</c>.</summary>
    public string Name => _regular.Name;

    /// <summary>Loads a TrueType font from a file.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="NotSupportedException">
    /// The file is not a TrueType font, uses PostScript (CFF) outlines, or its license does not allow embedding.
    /// </exception>
    /// <exception cref="InvalidDataException">The font file is damaged.</exception>
    public static PdfFont FromFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return FromBytes(File.ReadAllBytes(path));
    }

    /// <summary>Loads a TrueType font from a stream. The stream is read to its end but not closed.</summary>
    /// <exception cref="NotSupportedException">
    /// The data is not a TrueType font, uses PostScript (CFF) outlines, or its license does not allow embedding.
    /// </exception>
    /// <exception cref="InvalidDataException">The font data is damaged.</exception>
    public static PdfFont FromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return FromBytes(buffer.ToArray());
    }

    /// <summary>Loads a TrueType font from the contents of a .ttf file.</summary>
    /// <exception cref="NotSupportedException">
    /// The data is not a TrueType font, uses PostScript (CFF) outlines, or its license does not allow embedding.
    /// </exception>
    /// <exception cref="InvalidDataException">The font data is damaged.</exception>
    public static PdfFont FromBytes(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return new PdfFont(new EmbeddedFont(TrueTypeFont.Parse(bytes)), null, null, null);
    }

    /// <summary>Returns a copy of this font that uses the given font for bold text.</summary>
    public PdfFont WithBold(PdfFont bold)
    {
        ArgumentNullException.ThrowIfNull(bold);
        return new PdfFont(_regular, bold._regular, _italic, _boldItalic);
    }

    /// <summary>Returns a copy of this font that uses the font file at <paramref name="path"/> for bold text.</summary>
    public PdfFont WithBold(string path) => WithBold(FromFile(path));

    /// <summary>Returns a copy of this font that uses the given font for italic text.</summary>
    public PdfFont WithItalic(PdfFont italic)
    {
        ArgumentNullException.ThrowIfNull(italic);
        return new PdfFont(_regular, _bold, italic._regular, _boldItalic);
    }

    /// <summary>Returns a copy of this font that uses the font file at <paramref name="path"/> for italic text.</summary>
    public PdfFont WithItalic(string path) => WithItalic(FromFile(path));

    /// <summary>Returns a copy of this font that uses the given font for text that is both bold and italic.</summary>
    public PdfFont WithBoldItalic(PdfFont boldItalic)
    {
        ArgumentNullException.ThrowIfNull(boldItalic);
        return new PdfFont(_regular, _bold, _italic, boldItalic._regular);
    }

    /// <summary>Returns a copy of this font that uses the font file at <paramref name="path"/> for bold italic text.</summary>
    public PdfFont WithBoldItalic(string path) => WithBoldItalic(FromFile(path));

    /// <inheritdoc/>
    public override string ToString() => Name;

    /// <summary>The face for a style, falling back to the closest face that was added.</summary>
    internal FontFace GetFace(bool bold, bool italic) => (bold, italic) switch
    {
        (true, true) => _boldItalic ?? _bold ?? _italic ?? _regular,
        (true, false) => _bold ?? _regular,
        (false, true) => _italic ?? _regular,
        _ => _regular,
    };
}

using FluentPdf.Fonts;
using FluentPdf.Pdf;

namespace FluentPdf.Rendering;

/// <summary>
/// A font as used by one document: it has a resource name such as <c>F1</c>, turns text into the
/// string operand of the <c>Tj</c> operator and writes the font's objects once all pages are drawn.
/// </summary>
internal abstract class FontResource
{
    protected FontResource(string name)
    {
        Name = name;
    }

    /// <summary>The resource name the content streams use, e.g. <c>F1</c>.</summary>
    public string Name { get; }

    /// <summary>Encodes text as a PDF string for this font.</summary>
    public abstract string Encode(string text);

    /// <summary>Writes the font dictionary (and anything it needs) and returns its object id.</summary>
    public abstract int Write(PdfWriter writer);
}

/// <summary>A standard font: no embedding, single-byte WinAnsi text.</summary>
internal sealed class StandardFontResource : FontResource
{
    private readonly StandardFont _font;

    public StandardFontResource(string name, StandardFont font)
        : base(name)
    {
        _font = font;
    }

    public override string Encode(string text) => PdfFormat.LiteralString(WinAnsiEncoding.Encode(text));

    public override int Write(PdfWriter writer) => writer.WriteObject(
        $"<< /Type /Font /Subtype /Type1 /BaseFont /{_font.PostScriptName} /Encoding /WinAnsiEncoding >>");
}

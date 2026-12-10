using FluentPdf.Rendering;

namespace FluentPdf.Fonts;

/// <summary>
/// One of the standard Type 1 fonts every PDF reader provides. They need no embedding, which keeps
/// files small, but they only cover the WinAnsi character set.
/// </summary>
internal sealed class StandardFont : FontFace
{
    private static readonly StandardFont[] All =
    {
        new("Helvetica", StandardFontMetrics.Helvetica),
        new("Helvetica-Bold", StandardFontMetrics.HelveticaBold),
        new("Helvetica-Oblique", StandardFontMetrics.HelveticaOblique),
        new("Helvetica-BoldOblique", StandardFontMetrics.HelveticaBoldOblique),
        new("Times-Roman", StandardFontMetrics.TimesRoman),
        new("Times-Bold", StandardFontMetrics.TimesBold),
        new("Times-Italic", StandardFontMetrics.TimesItalic),
        new("Times-BoldItalic", StandardFontMetrics.TimesBoldItalic),
        // Courier is monospaced: the oblique faces share the upright widths.
        new("Courier", StandardFontMetrics.Courier),
        new("Courier-Bold", StandardFontMetrics.CourierBold),
        new("Courier-Oblique", StandardFontMetrics.Courier),
        new("Courier-BoldOblique", StandardFontMetrics.CourierBold),
    };

    private StandardFont(string postScriptName, FontMetrics metrics)
    {
        PostScriptName = postScriptName;
        Metrics = metrics;
    }

    /// <summary>The name written as /BaseFont in the PDF, e.g. "Helvetica-Bold".</summary>
    public string PostScriptName { get; }

    public FontMetrics Metrics { get; }

    public override string Name => PostScriptName;

    public override int Ascender => Metrics.Ascender;

    public override int Descender => Metrics.Descender;

    public override float MeasureWidth(string text, float fontSize) => Metrics.MeasureWidth(text, fontSize);

    public override FontResource CreateResource(string resourceName) => new StandardFontResource(resourceName, this);

    /// <summary>Picks the font face for a family and style.</summary>
    public static StandardFont Get(FontFamily family, bool bold, bool italic)
    {
        var familyOffset = family switch
        {
            FontFamily.Helvetica => 0,
            FontFamily.Times => 4,
            FontFamily.Courier => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(family), family, "Unknown font family."),
        };

        // Within a family the order is: regular, bold, italic, bold italic.
        var styleOffset = (bold ? 1 : 0) + (italic ? 2 : 0);
        return All[familyOffset + styleOffset];
    }
}

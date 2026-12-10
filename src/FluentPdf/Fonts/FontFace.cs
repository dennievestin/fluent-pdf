using FluentPdf.Rendering;

namespace FluentPdf.Fonts;

/// <summary>
/// One concrete font face, such as Helvetica Bold or an embedded TrueType file. It knows how wide
/// text is and how tall the font is; <see cref="CreateResource"/> gives the per-document object
/// that encodes text and writes the font into the PDF.
/// </summary>
internal abstract class FontFace
{
    /// <summary>The PostScript name of the face, e.g. "Helvetica-Bold" or "NotoSans-Regular".</summary>
    public abstract string Name { get; }

    /// <summary>Height above the baseline, in 1/1000 em.</summary>
    public abstract int Ascender { get; }

    /// <summary>Depth below the baseline as a negative number, in 1/1000 em.</summary>
    public abstract int Descender { get; }

    /// <summary>Width of the text in points when set at the given font size.</summary>
    public abstract float MeasureWidth(string text, float fontSize);

    /// <summary>Creates the object that tracks this face's use in one document under the given resource name.</summary>
    public abstract FontResource CreateResource(string resourceName);

    public override string ToString() => Name;
}

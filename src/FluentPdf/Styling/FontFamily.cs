namespace FluentPdf;

/// <summary>
/// The font families built into every PDF reader. Using them needs no font files and keeps documents small.
/// </summary>
public enum FontFamily
{
    /// <summary>A clean sans-serif font (similar to Arial). This is the default.</summary>
    Helvetica,

    /// <summary>A classic serif font (similar to Times New Roman).</summary>
    Times,

    /// <summary>A monospaced font where every character has the same width, handy for codes and numbers.</summary>
    Courier,
}

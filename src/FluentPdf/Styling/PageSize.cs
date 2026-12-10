namespace FluentPdf;

/// <summary>The size of a page in points (1 point = 1/72 inch).</summary>
/// <param name="Width">Page width in points.</param>
/// <param name="Height">Page height in points.</param>
public readonly record struct PageSize(float Width, float Height)
{
    /// <summary>A4, 210 × 297 mm. The default.</summary>
    public static PageSize A4 { get; } = new(595.28f, 841.89f);

    /// <summary>A3, 297 × 420 mm.</summary>
    public static PageSize A3 { get; } = new(841.89f, 1190.55f);

    /// <summary>A5, 148 × 210 mm.</summary>
    public static PageSize A5 { get; } = new(419.53f, 595.28f);

    /// <summary>US Letter, 8.5 × 11 inches.</summary>
    public static PageSize Letter { get; } = new(612f, 792f);

    /// <summary>US Legal, 8.5 × 14 inches.</summary>
    public static PageSize Legal { get; } = new(612f, 1008f);

    /// <summary>Returns the same size turned sideways (width greater than height).</summary>
    public PageSize Landscape() => Width >= Height ? this : new PageSize(Height, Width);

    /// <summary>Returns the same size standing upright (height greater than width).</summary>
    public PageSize Portrait() => Height >= Width ? this : new PageSize(Height, Width);
}

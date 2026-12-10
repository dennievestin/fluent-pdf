namespace FluentPdf;

/// <summary>Empty space between the edges of the page and its content, in points.</summary>
/// <param name="Left">Left margin in points.</param>
/// <param name="Top">Top margin in points.</param>
/// <param name="Right">Right margin in points.</param>
/// <param name="Bottom">Bottom margin in points.</param>
public readonly record struct PageMargins(float Left, float Top, float Right, float Bottom)
{
    /// <summary>The same margin on all four sides.</summary>
    public static PageMargins All(float margin) => new(margin, margin, margin, margin);
}

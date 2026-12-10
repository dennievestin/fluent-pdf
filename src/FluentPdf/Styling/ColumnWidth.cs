namespace FluentPdf;

/// <summary>
/// The width of a column in a <see cref="ColumnsBuilder"/> or a table.
/// Fixed columns get their width first; relative columns share the space that is left.
/// </summary>
/// <example>
/// Two columns where the first is twice as wide as the second:
/// <code>ColumnWidth.Relative(2), ColumnWidth.Relative(1)</code>
/// </example>
public readonly record struct ColumnWidth
{
    private ColumnWidth(float value, bool isFixed)
    {
        if (!float.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "A column width must be a positive number.");
        }

        Value = value;
        IsFixed = isFixed;
    }

    /// <summary>The width in points for fixed columns, or the share for relative columns.</summary>
    public float Value { get; }

    /// <summary>True when the width is a fixed number of points.</summary>
    public bool IsFixed { get; }

    /// <summary>A column that is exactly <paramref name="points"/> wide.</summary>
    public static ColumnWidth Fixed(float points) => new(points, isFixed: true);

    /// <summary>
    /// A column that takes a share of the remaining space. A column with weight 2 is twice as wide
    /// as a column with weight 1.
    /// </summary>
    public static ColumnWidth Relative(float weight = 1) => new(weight, isFixed: false);
}

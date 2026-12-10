namespace FluentPdf;

/// <summary>Width and alignment of a table column.</summary>
/// <example><code>table.Column("Amount", c => c.Width(80).AlignRight());</code></example>
public sealed class TableColumnOptions
{
    internal TableColumnOptions(string? header)
    {
        Header = header;
    }

    internal string? Header { get; }

    internal ColumnWidth ColumnWidth { get; private set; } = ColumnWidth.Relative();

    internal Alignment ColumnAlignment { get; private set; } = Alignment.Left;

    /// <summary>Makes the column exactly <paramref name="points"/> wide.</summary>
    public TableColumnOptions Width(float points)
    {
        ColumnWidth = ColumnWidth.Fixed(points);
        return this;
    }

    /// <summary>
    /// Makes the column take a share of the free width. Columns are relative with weight 1 by default,
    /// so a column with weight 3 is three times as wide as such a column.
    /// </summary>
    public TableColumnOptions RelativeWidth(float weight)
    {
        ColumnWidth = ColumnWidth.Relative(weight);
        return this;
    }

    /// <summary>Aligns the column's header and cells.</summary>
    public TableColumnOptions Align(Alignment alignment)
    {
        ColumnAlignment = alignment;
        return this;
    }

    /// <summary>Aligns the column to the left (the default).</summary>
    public TableColumnOptions AlignLeft() => Align(Alignment.Left);

    /// <summary>Centers the column.</summary>
    public TableColumnOptions AlignCenter() => Align(Alignment.Center);

    /// <summary>Aligns the column to the right. Use this for amounts so the digits line up.</summary>
    public TableColumnOptions AlignRight() => Align(Alignment.Right);
}

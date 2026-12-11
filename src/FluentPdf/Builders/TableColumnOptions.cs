namespace FluentPdf;

/// <summary>Width and alignment of a table column.</summary>
/// <remarks>
/// Without a width setting a column is sized to its content (<see cref="AutoWidth"/>), so most
/// tables need no widths at all: short values stay on one line, long text wraps, and the columns
/// keep comfortable space between them. Use <see cref="Width"/> or <see cref="RelativeWidth"/> to
/// take control.
/// </remarks>
/// <example><code>table.Column("Amount", c => c.Width(80).AlignRight());</code></example>
public sealed class TableColumnOptions
{
    internal TableColumnOptions(string? header)
    {
        Header = header;
    }

    internal string? Header { get; }

    internal ColumnWidth ColumnWidth { get; private set; } = ColumnWidth.Auto;

    internal Alignment ColumnAlignment { get; private set; } = Alignment.Left;

    /// <summary>Makes the column exactly <paramref name="points"/> wide.</summary>
    public TableColumnOptions Width(float points)
    {
        ColumnWidth = ColumnWidth.Fixed(points);
        return this;
    }

    /// <summary>
    /// Sizes the column to its content (the default). The table measures every cell, including the
    /// header and summary rows, once for the whole table, so the column keeps its width on every page.
    /// </summary>
    /// <remarks>
    /// <para>When everything fits on one line, each column gets its widest text, the space between
    /// columns is one and a half times the font size, and the space left over is shared in proportion
    /// so the table still fills the available width.</para>
    /// <para>When it does not fit, long text wraps onto more lines within its row, and the columns are
    /// chosen to make the table as short as possible. Things give way in this order, each only if the
    /// one before is not enough:</para>
    /// <list type="number">
    /// <item>Long text wraps, but a wrapping column stays at least eight times the font size wide (or
    /// as wide as its text), so it never becomes a narrow sliver. Short values such as dates and
    /// amounts keep one line.</item>
    /// <item>The space between columns shrinks, to 0.8 times the font size.</item>
    /// <item>Wrapping columns become narrower, down to their longest word.</item>
    /// <item>The space between columns closes up further, to half the font size, so that no word
    /// has to break.</item>
    /// <item>Only then are words broken, and only in the columns whose longest word (a URL, an IBAN)
    /// cannot fit.</item>
    /// </list>
    /// <para>Fixed columns (<see cref="Width"/>) are placed first. Relative columns
    /// (<see cref="RelativeWidth"/>) share what the content-sized columns leave; when space is short
    /// they are sized like content-sized columns, so that nothing is cramped.</para>
    /// </remarks>
    public TableColumnOptions AutoWidth()
    {
        ColumnWidth = ColumnWidth.Auto;
        return this;
    }

    /// <summary>
    /// Makes the column take a share of the free width: a column with weight 3 is three times as wide
    /// as one with weight 1. Give every column <c>RelativeWidth(1)</c> to share the width equally,
    /// regardless of content.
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

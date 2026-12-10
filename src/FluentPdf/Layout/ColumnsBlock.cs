namespace FluentPdf.Layout;

/// <summary>
/// Invisible columns: blocks placed side by side, each in its own column. The columns start on the
/// same line; when they run past the end of a page, each continues on the next page.
/// </summary>
internal sealed class ColumnsBlock : IBlock
{
    private readonly IReadOnlyList<ColumnWidth> _widths;
    private readonly IReadOnlyList<IBlock> _columns;
    private readonly float _spacing;

    public ColumnsBlock(IReadOnlyList<ColumnWidth> widths, IReadOnlyList<IBlock> columns, float spacing)
    {
        _widths = widths;
        _columns = columns;
        _spacing = spacing;
    }

    public LayoutResult Layout(LayoutArea area)
    {
        var layout = ColumnLayout.Arrange(_widths, area.Width, _spacing);
        var results = new LayoutResult[_columns.Count];

        for (var i = 0; i < _columns.Count; i++)
        {
            results[i] = _columns[i].Layout(area with { Width = layout.Widths[i] });

            // Keep the columns level: if one column cannot start here, move them all to the next page.
            if (results[i].Fragment is null)
            {
                return LayoutResult.NothingFits(this);
            }
        }

        var fragments = results.Select(result => result.Fragment!).ToList();
        var height = fragments.Max(fragment => fragment.Height);
        var combined = new Fragment(
            height,
            (context, left, top) =>
            {
                for (var i = 0; i < fragments.Count; i++)
                {
                    fragments[i].Draw(context, left + layout.Offsets[i], top);
                }
            },
            isBlank: fragments.All(fragment => fragment.IsBlank));

        if (results.All(result => result.IsComplete))
        {
            return LayoutResult.Complete(combined);
        }

        var remainders = results.Select(result => result.Remainder ?? EmptyBlock.Instance).ToList();
        return LayoutResult.Partial(combined, new ColumnsBlock(_widths, remainders, _spacing));
    }
}

/// <summary>Turns column width definitions into actual widths and positions.</summary>
internal static class ColumnLayout
{
    /// <summary>
    /// Fixed columns get their width first. The space that is left, after the spacing between
    /// columns, is shared by the relative columns in proportion to their weights.
    /// </summary>
    /// <exception cref="InvalidOperationException">The fixed widths and spacing are wider than the available width.</exception>
    public static (float[] Widths, float[] Offsets) Arrange(IReadOnlyList<ColumnWidth> columns, float totalWidth, float spacing)
    {
        // Rounding in the caller's numbers should not count as too wide.
        const float Tolerance = 0.01f;

        var fixedWidth = columns.Where(column => column.IsFixed).Sum(column => column.Value);
        var totalWeight = columns.Where(column => !column.IsFixed).Sum(column => Weight(column));
        var totalSpacing = spacing * Math.Max(0, columns.Count - 1);
        if (fixedWidth + totalSpacing > totalWidth + Tolerance)
        {
            throw new InvalidOperationException(
                $"The columns do not fit: their fixed widths ({fixedWidth:0.##} pt) and the spacing between them " +
                $"({totalSpacing:0.##} pt) add up to more than the available width ({totalWidth:0.##} pt). " +
                "Make the fixed columns narrower, or use relative widths that share the space.");
        }

        var spaceForRelative = Math.Max(0f, totalWidth - fixedWidth - totalSpacing);

        var widths = new float[columns.Count];
        var offsets = new float[columns.Count];
        var x = 0f;

        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            widths[i] = column.IsFixed ? column.Value : spaceForRelative * Weight(column) / totalWeight;
            offsets[i] = x;
            x += widths[i] + spacing;
        }

        return (widths, offsets);
    }

    // default(ColumnWidth) has no value; treat it as an ordinary relative column.
    private static float Weight(ColumnWidth column) => column.Value > 0 ? column.Value : 1f;
}

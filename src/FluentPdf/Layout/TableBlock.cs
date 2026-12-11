using FluentPdf.Rendering;

namespace FluentPdf.Layout;

/// <summary>Visual settings of a table, collected by the table builder.</summary>
internal sealed record TableOptions(
    TableBorders Borders,
    Color BorderColor,
    float BorderThickness,
    float CellPaddingHorizontal,
    float CellPaddingVertical,
    bool RepeatHeader,
    float FontSize = 10f);

/// <summary>One table row: a block per cell, plus an optional background color.</summary>
internal sealed record TableRow(IReadOnlyList<IBlock> Cells, Color? Background, bool IsHeader = false);

/// <summary>
/// A table that flows across pages. Rows are kept whole and move to the next page when they do not
/// fit; only a row taller than a whole page is split. The header row is repeated on every page.
/// </summary>
internal sealed class TableBlock : IBlock
{
    // Allows for floating point rounding when comparing heights.
    private const float LayoutTolerance = 0.01f;

    private readonly IReadOnlyList<ColumnWidth> _columns;
    private readonly TableRow? _header;
    private readonly IReadOnlyList<TableRow> _rows;
    private readonly TableOptions _options;
    private readonly bool _isContinuation;

    // Measures the whole table once and is shared with the continuations on later pages, so the
    // columns keep the same width on every page.
    private readonly TableSizing _sizing;

    public TableBlock(
        IReadOnlyList<ColumnWidth> columns,
        TableRow? header,
        IReadOnlyList<TableRow> rows,
        TableOptions options)
        : this(columns, header, rows, options, isContinuation: false, new TableSizing(columns, header, rows, options))
    {
    }

    private TableBlock(
        IReadOnlyList<ColumnWidth> columns,
        TableRow? header,
        IReadOnlyList<TableRow> rows,
        TableOptions options,
        bool isContinuation,
        TableSizing sizing)
    {
        _columns = columns;
        _header = header;
        _rows = rows;
        _options = options;
        _isContinuation = isContinuation;
        _sizing = sizing;
    }

    public LayoutResult Layout(LayoutArea area)
    {
        var columns = _sizing.Arrange(area.Width);
        var placed = new List<(Fragment Fragment, float Offset)>();
        var usedHeight = 0f;

        var showHeader = _header is not null && (!_isContinuation || _options.RepeatHeader);
        if (showHeader)
        {
            var header = LayoutRow(_header!, columns, area.Height, area.IsTopOfPage);
            if (header.Fragment is null || !header.IsComplete)
            {
                if (!area.IsTopOfPage)
                {
                    return LayoutResult.NothingFits(this);
                }

                throw new InvalidOperationException("The table header row is taller than the page and cannot be placed.");
            }

            placed.Add((header.Fragment, 0));
            usedHeight += header.Fragment.Height;
        }

        for (var i = 0; i < _rows.Count; i++)
        {
            var isFirstRowOnPage = i == 0;
            var row = LayoutRow(_rows[i], columns, area.Height - usedHeight, area.IsTopOfPage && isFirstRowOnPage);

            if (row.Fragment is not null && row.IsComplete)
            {
                placed.Add((row.Fragment, usedHeight));
                usedHeight += row.Fragment.Height;
                continue;
            }

            if (!isFirstRowOnPage)
            {
                // Continue with this row on the next page.
                return LayoutResult.Partial(Combine(placed, usedHeight), Continuation(_rows.Skip(i)));
            }

            if (!area.IsTopOfPage)
            {
                // Not even one row fits: move the whole table on rather than leave a lonely header behind.
                return LayoutResult.NothingFits(this);
            }

            // A single row taller than a whole page: place the part that fits and continue it on the next page.
            placed.Add((row.Fragment!, usedHeight));
            usedHeight += row.Fragment!.Height;
            var rest = new List<TableRow> { row.Remainder! };
            rest.AddRange(_rows.Skip(i + 1));
            return LayoutResult.Partial(Combine(placed, usedHeight), Continuation(rest));
        }

        return LayoutResult.Complete(Combine(placed, usedHeight));
    }

    private TableBlock Continuation(IEnumerable<TableRow> rows) =>
        new(_columns, _header, rows.ToList(), _options, isContinuation: true, _sizing);

    private RowResult LayoutRow(TableRow row, ColumnPlacement[] columns, float availableHeight, bool isTopOfPage)
    {
        var paddingY = _options.CellPaddingVertical;
        var cellResults = new LayoutResult[row.Cells.Count];

        for (var i = 0; i < row.Cells.Count; i++)
        {
            var cellArea = new LayoutArea(columns[i].TextWidth, availableHeight - 2 * paddingY, isTopOfPage);
            cellResults[i] = row.Cells[i].Layout(cellArea);

            if (cellResults[i].Fragment is null)
            {
                return new RowResult(null, row);
            }
        }

        var cells = cellResults.Select(result => result.Fragment!).ToArray();
        var height = cells.Max(cell => cell.Height) + 2 * paddingY;
        if (height > availableHeight + LayoutTolerance && !isTopOfPage)
        {
            return new RowResult(null, row); // Only possible for nearly empty rows: the padding alone does not fit.
        }

        var fragment = new Fragment(height, (context, left, top) =>
            DrawRow(context, row, cells, columns, left, top, height));

        if (cellResults.All(result => result.IsComplete))
        {
            return new RowResult(fragment, null);
        }

        var remainingCells = cellResults.Select(result => result.Remainder ?? EmptyBlock.Instance).ToList();
        return new RowResult(fragment, row with { Cells = remainingCells });
    }

    private void DrawRow(
        RenderContext context,
        TableRow row,
        Fragment[] cells,
        ColumnPlacement[] columns,
        float left,
        float top,
        float height)
    {
        var canvas = context.Canvas;
        var tableWidth = columns[^1].CellOffset + columns[^1].CellWidth;

        if (row.Background is { } background)
        {
            canvas.FillRectangle(left, top, tableWidth, height, background);
        }

        for (var i = 0; i < cells.Length; i++)
        {
            cells[i].Draw(context, left + columns[i].CellOffset + columns[i].TextInset, top + _options.CellPaddingVertical);
        }

        DrawBorders(canvas, row, columns, left, top, height, tableWidth);
    }

    private void DrawBorders(
        PdfCanvas canvas,
        TableRow row,
        ColumnPlacement[] columns,
        float left,
        float top,
        float height,
        float tableWidth)
    {
        var thickness = _options.BorderThickness;
        var color = _options.BorderColor;

        switch (_options.Borders)
        {
            case TableBorders.Horizontal:
                // The line under the header is a little heavier to separate it from the data.
                var lineThickness = row.IsHeader ? thickness * 2 : thickness;
                canvas.DrawLine(left, top + height, left + tableWidth, top + height, lineThickness, color);
                break;

            case TableBorders.Grid:
                foreach (var column in columns)
                {
                    canvas.StrokeRectangle(left + column.CellOffset, top, column.CellWidth, height, thickness, color);
                }

                break;
        }
    }

    private static Fragment Combine(List<(Fragment Fragment, float Offset)> placed, float height) =>
        new(height, (context, left, top) =>
        {
            foreach (var (fragment, offset) in placed)
            {
                fragment.Draw(context, left, top + offset);
            }
        });

    private readonly record struct RowResult(Fragment? Fragment, TableRow? Remainder)
    {
        public bool IsComplete => Remainder is null;
    }
}

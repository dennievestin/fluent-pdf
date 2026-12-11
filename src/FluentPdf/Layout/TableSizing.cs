namespace FluentPdf.Layout;

/// <summary>Where a column's cells go and where their text goes inside them.</summary>
/// <param name="CellOffset">Left edge of the cell, from the table's left edge.</param>
/// <param name="CellWidth">Width of the cell: background, borders.</param>
/// <param name="TextInset">Distance from the cell's left edge to its text box.</param>
/// <param name="TextWidth">Width of the text box: text wraps and aligns within it.</param>
internal readonly record struct ColumnPlacement(float CellOffset, float CellWidth, float TextInset, float TextWidth);

/// <summary>
/// Sizes the columns of one table. It measures the cells once and works out the column placement for
/// each available width once; the table and its continuations on later pages share it, so the columns
/// keep their widths on every page.
/// </summary>
/// <remarks>
/// <para>
/// Tables without content-sized (auto) columns are arranged exactly as before: fixed widths first, the
/// rest shared by weight, text inset by the cell padding.
/// </para>
/// <para>
/// With auto columns, every column gets a text box, and the space between the text of neighbouring
/// columns (the gutter) is chosen separately from the text widths. When space runs short, things give
/// way in this order, each step only if the one before is not enough:
/// </para>
/// <list type="number">
/// <item>Long text wraps, but a wrapping column stays at least <see cref="ComfortEm"/> wide (or as
/// wide as its text, if that is less), so it never becomes a sliver.</item>
/// <item>Gutters shrink from <see cref="GutterEm"/> to <see cref="RelaxedGutterEm"/> (at least twice the
/// cell padding).</item>
/// <item>Wrapping columns give up comfort, as little as needed, down to their longest word.</item>
/// <item>Gutters close up further, to <see cref="TightGutterEm"/>, so that no word has to break.</item>
/// <item>Only the columns whose longest word cannot fit break words; their longest words are capped
/// at one common width. Columns whose words fit are never made to break them.</item>
/// </list>
/// <para>
/// Within those limits a search moves width between columns to make the table as short as possible,
/// counting lines exactly as the text will be wrapped. It starts from a balanced arrangement and only
/// accepts changes that make the table shorter, so it can only improve on it.
/// </para>
/// </remarks>
internal sealed class TableSizing
{
    /// <summary>The gutter between columns when there is room for it, in multiples of the font size.</summary>
    public const float GutterEm = 1.5f;

    /// <summary>The gutter that is kept while wrapping columns are still comfortable, in multiples of the font size.</summary>
    public const float RelaxedGutterEm = 0.8f;

    /// <summary>The narrowest gutter, used only to avoid breaking words, in multiples of the font size.</summary>
    public const float TightGutterEm = 0.5f;

    /// <summary>The narrowest a wrapping column is made before gutters shrink, in multiples of the font size.</summary>
    public const float ComfortEm = 8f;

    // Rows beyond this many are sampled for the width search (all rows still decide the measured widths).
    private const int MaxSearchRows = 600;

    // A cell that wraps without making its row taller costs this share of a line: among arrangements of
    // the same height, prefer the one where fewer cells wrap. (Counting wrapped cells rather than lines
    // keeps two long-text columns balanced instead of rewarding one wide and one narrow.)
    private const float WrappedCellWeight = 0.1f;

    // A broken word costs as much as this many extra lines.
    private const float BrokenWordLines = 3f;

    // Measured widths get this much slack, so rounding never wraps text given exactly its own width.
    private const float Slack = 0.01f;

    private readonly IReadOnlyList<ColumnWidth> _columns;
    private readonly TableOptions _options;
    private readonly Lazy<Measured> _measured;
    private readonly Dictionary<float, ColumnPlacement[]> _placements = new();

    public TableSizing(IReadOnlyList<ColumnWidth> columns, TableRow? header, IReadOnlyList<TableRow> rows, TableOptions options)
    {
        _columns = columns;
        _options = options;
        _measured = new Lazy<Measured>(() => Measure(columns.Count, header is null ? rows : rows.Prepend(header).ToList()));
    }

    /// <summary>The placement of every column in a table <paramref name="totalWidth"/> wide.</summary>
    /// <exception cref="InvalidOperationException">The fixed widths are wider than the available width.</exception>
    public ColumnPlacement[] Arrange(float totalWidth)
    {
        lock (_placements)
        {
            if (!_placements.TryGetValue(totalWidth, out var placement))
            {
                placement = _columns.Any(column => column.IsAuto) ? ArrangeAuto(totalWidth) : ArrangeClassic(totalWidth);
                _placements[totalWidth] = placement;
            }

            return placement;
        }
    }

    // ---- Tables without auto columns: unchanged behaviour ----------------------------------------------

    private ColumnPlacement[] ArrangeClassic(float totalWidth)
    {
        var (widths, offsets) = ColumnLayout.Arrange(_columns, totalWidth, spacing: 0);
        var padding = _options.CellPaddingHorizontal;
        return widths.Select((width, i) => new ColumnPlacement(offsets[i], width, padding, Math.Max(1f, width - 2 * padding))).ToArray();
    }

    // ---- Tables with auto columns ------------------------------------------------------------------------

    private ColumnPlacement[] ArrangeAuto(float totalWidth)
    {
        // The fixed columns must fit; this throws the usual message when they do not.
        ColumnLayout.Arrange(_columns.Select(c => c.IsFixed ? c : ColumnWidth.Relative()).ToList(), totalWidth, spacing: 0);

        var measured = _measured.Value;
        var count = _columns.Count;
        var padding = _options.CellPaddingHorizontal;
        var fixedWidth = _columns.Where(c => c.IsFixed).Sum(c => c.Value);
        var flexible = Enumerable.Range(0, count).Where(i => !_columns[i].IsFixed).ToArray();

        // Each flexible column has an inset on both sides: the cell padding at the table's outer edge and
        // next to a fixed column (which brings its own padding), half a gutter between two flexible columns.
        int HalfGutters(int i) => (i > 0 && !_columns[i - 1].IsFixed ? 1 : 0) + (i < count - 1 && !_columns[i + 1].IsFixed ? 1 : 0);
        var halfGutterSides = flexible.Sum(HalfGutters);
        var paddedSides = flexible.Length * 2 - halfGutterSides;
        float TextBudget(float gutter) => totalWidth - fixedWidth - paddedSides * padding - halfGutterSides * gutter / 2;

        var targetGutter = Math.Max(2 * padding, GutterEm * _options.FontSize);
        var relaxedGutter = Math.Min(targetGutter, Math.Max(2 * padding, RelaxedGutterEm * _options.FontSize));
        var tightGutter = Math.Min(relaxedGutter, TightGutterEm * _options.FontSize);
        var comfort = ComfortEm * _options.FontSize;

        var longestWord = flexible.ToDictionary(i => i, i => measured.Min[i]);
        var widestLine = flexible.ToDictionary(i => i, i => measured.Max[i]);
        var comfortable = flexible.ToDictionary(i => i, i => Math.Min(widestLine[i], Math.Max(longestWord[i], comfort)));

        // The widest gutter between `low` and `high` that leaves `text` points for the text boxes.
        float GutterToFit(float text, float low, float high) => halfGutterSides == 0
            ? high
            : Math.Clamp(2 * (totalWidth - fixedWidth - paddedSides * padding - text) / halfGutterSides, low, high);

        // Step through the order in which space gives way, stopping at the first step that fits.
        float gutter;
        Dictionary<int, float> lower;
        if (comfortable.Values.Sum() <= TextBudget(relaxedGutter) + Slack)
        {
            // 1. Wrapping columns keep a comfortable width; gutters shrink from the target if they must.
            lower = comfortable;
            gutter = GutterToFit(lower.Values.Sum(), relaxedGutter, targetGutter);
        }
        else if (longestWord.Values.Sum() <= TextBudget(relaxedGutter) + Slack)
        {
            // 2. Wrapping columns give up comfort, as little as needed and the widest first.
            gutter = relaxedGutter;
            var cap = Search.FindCap(flexible, i => longestWord[i], i => comfortable[i], TextBudget(gutter));
            lower = flexible.ToDictionary(i => i, i => Math.Clamp(cap, longestWord[i], Math.Max(longestWord[i], comfortable[i])));
        }
        else if (longestWord.Values.Sum() <= TextBudget(tightGutter) + Slack)
        {
            // 3. Every word still fits whole if the gutters close up further.
            lower = longestWord;
            gutter = GutterToFit(lower.Values.Sum(), tightGutter, relaxedGutter);
        }
        else
        {
            // 4. Not even the longest words fit: cap them at one common width, so only the columns with
            //    oversized words break them. Those words break anyway, so the gutters may keep some room:
            //    as much as the words are short of fitting, up to the relaxed gutter. The gutters close
            //    up smoothly as the table gets wider, so the text never gets less room on a wider page.
            //    The extra room is never taken from columns whose words still fit at the tight gutter.
            var tightBudget = Math.Max(0f, TextBudget(tightGutter));
            var tightCap = Search.FindCap(flexible, i => 0f, i => longestWord[i], tightBudget);
            var keptWord = flexible.Where(i => longestWord[i] <= tightCap + Slack).Select(i => longestWord[i]).DefaultIfEmpty(0f).Max();
            var spare = Math.Max(0f, tightBudget - flexible.Sum(i => Math.Min(longestWord[i], keptWord)));
            var shortfall = longestWord.Values.Sum() - tightBudget;
            var extra = Math.Min(Math.Min(shortfall, spare), (relaxedGutter - tightGutter) * halfGutterSides / 2);
            gutter = halfGutterSides == 0 ? tightGutter : tightGutter + 2 * extra / halfGutterSides;
            var cap = Search.FindCap(flexible, i => 0f, i => longestWord[i], Math.Max(0f, TextBudget(gutter)));
            lower = flexible.ToDictionary(i => i, i => Math.Min(longestWord[i], cap));
        }

        var budget = Math.Max(0f, TextBudget(gutter));
        var upper = flexible.ToDictionary(i => i, i => Math.Max(lower[i], widestLine[i]));
        var textWidths = SizeText(flexible, lower, upper, budget, measured);

        // Build the placements from left to right.
        var placements = new ColumnPlacement[count];
        var x = 0f;
        for (var i = 0; i < count; i++)
        {
            if (_columns[i].IsFixed)
            {
                var width = _columns[i].Value;
                placements[i] = new ColumnPlacement(x, width, padding, Math.Max(1f, width - 2 * padding));
                x += width;
                continue;
            }

            var left = i > 0 && !_columns[i - 1].IsFixed ? gutter / 2 : padding;
            var right = i < count - 1 && !_columns[i + 1].IsFixed ? gutter / 2 : padding;
            var text = textWidths[i];
            placements[i] = new ColumnPlacement(x, left + text + right, left, Math.Max(1f, text));
            x += left + text + right;
        }

        return placements;
    }

    /// <summary>Shares <paramref name="budget"/> among the flexible columns' text boxes.</summary>
    private Dictionary<int, float> SizeText(int[] flexible, Dictionary<int, float> lower, Dictionary<int, float> upper, float budget, Measured measured)
    {
        var auto = flexible.Where(i => _columns[i].IsAuto).ToArray();
        var relative = flexible.Where(i => !_columns[i].IsAuto).ToArray();
        var widths = flexible.ToDictionary(i => i, i => lower[i]);

        var autoWidest = auto.Sum(i => upper[i]);
        if (autoWidest + relative.Sum(i => lower[i]) <= budget)
        {
            // Everything fits on one line. Auto columns get their widest line; the space left goes to the
            // relative columns by weight or, without any, to the auto columns in proportion to their width.
            foreach (var i in auto)
            {
                widths[i] = upper[i];
            }

            var left = budget - autoWidest;
            if (relative.Length > 0)
            {
                ShareByWeight(relative, lower, left, widths);
            }
            else if (auto.Length > 0)
            {
                var total = auto.Sum(i => upper[i]);
                foreach (var i in auto)
                {
                    widths[i] += total > 0 ? left * upper[i] / total : left / auto.Length;
                }
            }

            return widths;
        }

        // Something has to wrap. When space is this short, relative columns are sized like automatic ones
        // so that nothing is cramped; their weights only share space that is left over.
        return new Search(flexible, lower, upper, budget, measured).Run();
    }

    /// <summary>Shares <paramref name="space"/> by weight, never giving a column less than its lower limit.</summary>
    private void ShareByWeight(int[] columns, Dictionary<int, float> lower, float space, Dictionary<int, float> widths)
    {
        var open = columns.ToList();
        while (open.Count > 0)
        {
            var weight = open.Sum(i => Weight(_columns[i]));
            var below = open.Where(i => space * Weight(_columns[i]) / weight < lower[i]).ToList();
            if (below.Count == 0)
            {
                foreach (var i in open)
                {
                    widths[i] = space * Weight(_columns[i]) / weight;
                }

                return;
            }

            foreach (var i in below)
            {
                widths[i] = lower[i];
                space -= lower[i];
                open.Remove(i);
            }
        }
    }

    private static float Weight(ColumnWidth column) => column.Value > 0 ? column.Value : 1f;

    // ---- Measuring ----------------------------------------------------------------------------------------

    private static Measured Measure(int columns, IReadOnlyList<TableRow> rows)
    {
        var cells = new MeasuredText?[rows.Count][];
        var min = new float[columns];
        var max = new float[columns];
        for (var r = 0; r < rows.Count; r++)
        {
            cells[r] = new MeasuredText?[columns];
            for (var c = 0; c < columns && c < rows[r].Cells.Count; c++)
            {
                if (rows[r].Cells[c] is TextBlock block)
                {
                    var text = block.Prepare();
                    cells[r][c] = text;
                    min[c] = Math.Max(min[c], text.Min);
                    max[c] = Math.Max(max[c], text.Max);
                }
            }
        }

        // At least a point wide, as every text box is, so the width is budgeted for and never taken from a gutter.
        return new Measured(cells, min.Select(w => Math.Max(1f, w + Slack)).ToArray(), max.Select(w => Math.Max(1f, w + Slack)).ToArray());
    }

    /// <summary>The measured cells (null when empty) and, per column, the longest word and widest line.</summary>
    private sealed record Measured(MeasuredText?[][] Cells, float[] Min, float[] Max);

    // ---- The width search -------------------------------------------------------------------------------

    /// <summary>
    /// Finds text widths between the lower and upper limits that add up to the budget and make the table
    /// as short as possible. Cost of a width choice: the sum of the row heights, plus a little for every
    /// wrapped cell line and a lot for every broken word.
    /// </summary>
    private sealed class Search
    {
        private readonly int[] _columns;
        private readonly Dictionary<int, float> _lower;
        private readonly Dictionary<int, float> _upper;
        private readonly float _budget;
        private readonly MeasuredText?[][] _rows;
        private readonly Dictionary<(int Column, int Key), CellHeights> _heights = new();

        public Search(int[] columns, Dictionary<int, float> lower, Dictionary<int, float> upper, float budget, Measured measured)
        {
            _columns = columns;
            _lower = lower;
            _upper = upper;
            _budget = budget;
            _rows = SampleRows(measured.Cells, columns);
        }

        public Dictionary<int, float> Run()
        {
            // Start from two balanced arrangements and keep the better result.
            var capped = Capped();
            var proportional = Proportional();
            var first = Improve(capped);
            var second = Improve(proportional);
            return Cost(second) < Cost(first) - 0.001f ? second : first;
        }

        /// <summary>The widest lines capped at one common width: short columns keep their whole line.</summary>
        private Dictionary<int, float> Capped()
        {
            var cap = FindCap(_columns, i => _lower[i], i => _upper[i], _budget);
            return _columns.ToDictionary(i => i, i => Math.Clamp(cap, _lower[i], _upper[i]));
        }

        /// <summary>Every column gets the same share of what it would still like to grow.</summary>
        private Dictionary<int, float> Proportional()
        {
            var room = _columns.Sum(i => _upper[i] - _lower[i]);
            var spare = _budget - _columns.Sum(i => _lower[i]);
            return _columns.ToDictionary(i => i, i => room > 0 ? _lower[i] + (_upper[i] - _lower[i]) * spare / room : _lower[i]);
        }

        /// <summary>Moves width from one column to another while that makes the table shorter.</summary>
        private Dictionary<int, float> Improve(Dictionary<int, float> start)
        {
            var widths = new Dictionary<int, float>(start);
            var rows = _rows.Length;
            var top = new (float Value, int Column)[rows, 3];

            for (var step = Math.Max(8f, _budget / 16); step >= 0.25f; step /= 2)
            {
                for (var round = 0; round < 400; round++)
                {
                    // The current heights, each row's three tallest cells, and the current cost.
                    var current = _columns.ToDictionary(i => i, i => Heights(i, widths[i]));
                    for (var r = 0; r < rows; r++)
                    {
                        top[r, 0] = top[r, 1] = top[r, 2] = (0f, -1);
                        foreach (var c in _columns)
                        {
                            var value = current[c].Values[r];
                            if (value > top[r, 0].Value) { top[r, 2] = top[r, 1]; top[r, 1] = top[r, 0]; top[r, 0] = (value, c); }
                            else if (value > top[r, 1].Value) { top[r, 2] = top[r, 1]; top[r, 1] = (value, c); }
                            else if (value > top[r, 2].Value) { top[r, 2] = (value, c); }
                        }
                    }

                    var wrappedTotal = current.Values.Sum(h => h.Sum);
                    var cost = WrappedCellWeight * wrappedTotal;
                    for (var r = 0; r < rows; r++)
                    {
                        cost += top[r, 0].Value;
                    }

                    var best = (Cost: cost, From: -1, To: -1, Amount: 0f);
                    foreach (var from in _columns)
                    {
                        foreach (var to in _columns)
                        {
                            var amount = Math.Min(step, Math.Min(widths[from] - _lower[from], _upper[to] - widths[to]));
                            if (from == to || amount < 0.01f)
                            {
                                continue;
                            }

                            var fromHeights = Heights(from, widths[from] - amount);
                            var toHeights = Heights(to, widths[to] + amount);
                            var candidate = WrappedCellWeight * (wrappedTotal - current[from].Sum - current[to].Sum + fromHeights.Sum + toHeights.Sum);
                            for (var r = 0; r < rows && candidate < best.Cost; r++)
                            {
                                var other = top[r, 0].Column != from && top[r, 0].Column != to ? top[r, 0].Value
                                    : top[r, 1].Column != from && top[r, 1].Column != to ? top[r, 1].Value
                                    : top[r, 2].Value;
                                candidate += Math.Max(other, Math.Max(fromHeights.Values[r], toHeights.Values[r]));
                            }

                            if (candidate < best.Cost - 0.001f)
                            {
                                best = (candidate, from, to, amount);
                            }
                        }
                    }

                    if (best.From < 0)
                    {
                        break;
                    }

                    widths[best.From] -= best.Amount;
                    widths[best.To] += best.Amount;
                }
            }

            return widths;
        }

        private float Cost(Dictionary<int, float> widths)
        {
            var columnHeights = _columns.Select(i => Heights(i, widths[i])).ToArray();
            var total = 0f;
            for (var r = 0; r < _rows.Length; r++)
            {
                var row = 0f;
                foreach (var heights in columnHeights)
                {
                    row = Math.Max(row, heights.Values[r]);
                }

                total += row;
            }

            return total + WrappedCellWeight * columnHeights.Sum(h => h.Sum);
        }

        /// <summary>The cost of every sampled cell of one column at one width, and their sum, cached.</summary>
        private CellHeights Heights(int column, float width)
        {
            var key = (column, (int)MathF.Round(width * 100));
            if (_heights.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var heights = new float[_rows.Length];
            var wrapped = 0f;
            for (var r = 0; r < _rows.Length; r++)
            {
                if (_rows[r][column] is { } text && !text.IsEmpty)
                {
                    var (lines, broken) = TextWrapper.CountLines(text, width);
                    heights[r] = (lines + BrokenWordLines * broken) * text.LineHeight;
                    if (lines > text.Words.Length)
                    {
                        wrapped += text.LineHeight;
                    }
                }
            }

            var result = new CellHeights(heights, wrapped);
            _heights[key] = result;
            return result;
        }

        /// <summary>Per sampled row, the cell's height (with broken words counted extra); and the line height summed over the cells that wrap.</summary>
        private sealed record CellHeights(float[] Values, float Sum);

        /// <summary>
        /// All rows of a normal table. For very long tables, the rows with each column's widest cells plus an
        /// even spread of the others, which is plenty to choose widths and keeps the search fast.
        /// </summary>
        private static MeasuredText?[][] SampleRows(MeasuredText?[][] rows, int[] columns)
        {
            if (rows.Length <= MaxSearchRows)
            {
                return rows;
            }

            var chosen = new SortedSet<int> { 0 };
            var perColumn = MaxSearchRows / 2 / Math.Max(1, columns.Length);
            foreach (var c in columns)
            {
                foreach (var r in Enumerable.Range(0, rows.Length).OrderByDescending(r => rows[r][c]?.Max ?? 0).ThenBy(r => r).Take(perColumn))
                {
                    chosen.Add(r);
                }
            }

            var stride = Math.Max(1, rows.Length / (MaxSearchRows - chosen.Count + 1));
            for (var r = 0; r < rows.Length && chosen.Count < MaxSearchRows; r += stride)
            {
                chosen.Add(r);
            }

            return chosen.Select(r => rows[r]).ToArray();
        }

        /// <summary>
        /// Finds the width <c>cap</c> at which <c>Σ clamp(cap, min, max)</c> equals <paramref name="budget"/>.
        /// The sum grows with the cap, so bisection finds it; the result is never wider than the budget allows.
        /// </summary>
        public static float FindCap(int[] columns, Func<int, float> min, Func<int, float> max, float budget)
        {
            float Total(float cap) => columns.Sum(i => Math.Clamp(cap, min(i), Math.Max(min(i), max(i))));

            var low = 0f;
            var high = columns.Length == 0 ? 0f : columns.Max(i => Math.Max(min(i), max(i)));
            if (Total(high) <= budget)
            {
                return high;
            }

            for (var step = 0; step < 60 && high - low > 1e-4f; step++)
            {
                var middle = (low + high) / 2;
                if (Total(middle) > budget)
                {
                    high = middle;
                }
                else
                {
                    low = middle;
                }
            }

            return low;
        }
    }
}

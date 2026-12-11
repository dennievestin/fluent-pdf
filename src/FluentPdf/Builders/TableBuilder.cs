using FluentPdf.Layout;

namespace FluentPdf;

/// <summary>
/// Settings shared by both kinds of table: borders, padding, header look, striped rows and summary rows.
/// </summary>
/// <typeparam name="TSelf">The concrete builder, so that every method can be chained.</typeparam>
public abstract class TableBuilderBase<TSelf>
    where TSelf : TableBuilderBase<TSelf>
{
    private readonly List<string?[]> _summaryRows = new();
    private TableBorders _borders = TableBorders.Horizontal;
    private Color _borderColor = Color.LightGray;
    private float _borderThickness = 0.5f;
    private float _paddingHorizontal = 4f;
    private float _paddingVertical = 4f;
    private Func<TextStyle, TextStyle> _headerStyle = style => style.Bold();
    private Color? _headerBackground;
    private Color? _stripeColor;
    private bool _repeatHeader = true;

    private protected TableBuilderBase(TextStyle defaultStyle)
    {
        DefaultStyle = defaultStyle;
    }

    private protected TextStyle DefaultStyle { get; }

    private protected List<TableColumnOptions> Columns { get; } = new();

    private TSelf Self => (TSelf)this;

    /// <summary>Chooses which lines to draw. The default is <see cref="TableBorders.Horizontal"/>.</summary>
    /// <param name="borders">The lines to draw.</param>
    /// <param name="color">Line color. Light gray when not given.</param>
    /// <param name="thickness">Line thickness in points. 0.5 when not given.</param>
    public TSelf Borders(TableBorders borders, Color? color = null, float? thickness = null)
    {
        if (thickness is { } t)
        {
            Guard.Positive(t, nameof(thickness));
            _borderThickness = t;
        }

        _borders = borders;
        _borderColor = color ?? _borderColor;
        return Self;
    }

    /// <summary>Sets the space between a cell's border and its text, in points. The default is 4.</summary>
    public TSelf CellPadding(float points) => CellPadding(points, points);

    /// <summary>Sets the space between a cell's border and its text, in points.</summary>
    /// <param name="horizontal">Space on the left and right.</param>
    /// <param name="vertical">Space above and below.</param>
    public TSelf CellPadding(float horizontal, float vertical)
    {
        Guard.NotNegative(horizontal);
        Guard.NotNegative(vertical);
        _paddingHorizontal = horizontal;
        _paddingVertical = vertical;
        return Self;
    }

    /// <summary>Changes the header text style. The default makes it bold.</summary>
    /// <param name="style">Changes to the default text style, e.g. <c>s =&gt; s.Bold().FontColor(Color.White)</c>.</param>
    public TSelf HeaderStyle(Func<TextStyle, TextStyle> style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _headerStyle = style;
        return Self;
    }

    /// <summary>Fills the header row with a background color.</summary>
    public TSelf HeaderBackground(Color color)
    {
        _headerBackground = color;
        return Self;
    }

    /// <summary>Gives every other row a background color, which makes long tables easier to read.</summary>
    /// <param name="color">The stripe color. A very light gray when not given.</param>
    public TSelf StripedRows(Color? color = null)
    {
        _stripeColor = color ?? Color.WhiteSmoke;
        return Self;
    }

    /// <summary>
    /// Chooses whether the header row is repeated at the top of each page the table continues on.
    /// The default is true.
    /// </summary>
    public TSelf RepeatHeader(bool repeat = true)
    {
        _repeatHeader = repeat;
        return Self;
    }

    /// <summary>
    /// Adds a bold row after all other rows, e.g. for a total. Give one value per column;
    /// use null or an empty string for columns that should stay empty.
    /// </summary>
    public TSelf SummaryRow(params string?[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        _summaryRows.Add(cells);
        return Self;
    }

    /// <summary>Creates the table from the columns and the data rows given by the concrete builder.</summary>
    private protected IBlock BuildTable(IEnumerable<string?[]> dataRows)
    {
        if (Columns.Count == 0)
        {
            throw new InvalidOperationException("A table needs at least one column. Add columns with .Column(...).");
        }

        var widths = Columns.Select(column => column.ColumnWidth).ToList();
        var header = Columns.Any(column => !string.IsNullOrEmpty(column.Header))
            ? CreateRow(Columns.Select(column => column.Header).ToArray(), _headerStyle, _headerBackground, isHeader: true)
            : null;

        var rows = new List<TableRow>();
        foreach (var cells in dataRows)
        {
            var isStriped = _stripeColor is not null && rows.Count % 2 == 1;
            rows.Add(CreateRow(cells, style => style, isStriped ? _stripeColor : null));
        }

        rows.AddRange(_summaryRows.Select(cells => CreateRow(cells, style => style.Bold(), background: null)));

        var options = new TableOptions(_borders, _borderColor, _borderThickness, _paddingHorizontal, _paddingVertical, _repeatHeader, DefaultStyle.Size);
        return new TableBlock(widths, header, rows, options);
    }

    private TableRow CreateRow(string?[] cells, Func<TextStyle, TextStyle> rowStyle, Color? background, bool isHeader = false)
    {
        if (cells.Length > Columns.Count)
        {
            throw new ArgumentException(
                $"A row has {cells.Length} cells but the table has only {Columns.Count} columns.", nameof(cells));
        }

        var blocks = new IBlock[Columns.Count];
        for (var i = 0; i < Columns.Count; i++)
        {
            var text = i < cells.Length ? cells[i] : null;
            var style = rowStyle(DefaultStyle.Align(Columns[i].ColumnAlignment));
            blocks[i] = string.IsNullOrEmpty(text) ? EmptyBlock.Instance : new TextBlock(text, style);
        }

        return new TableRow(blocks, background, isHeader);
    }
}

/// <summary>
/// Builds a table row by row. For a list of items (invoice lines, transactions), the typed
/// <see cref="TableBuilder{T}"/> is usually more convenient.
/// </summary>
public sealed class TableBuilder : TableBuilderBase<TableBuilder>
{
    private readonly List<string?[]> _rows = new();

    internal TableBuilder(TextStyle defaultStyle)
        : base(defaultStyle)
    {
    }

    /// <summary>Adds a column.</summary>
    /// <param name="header">The header text. When no column has a header, the table has no header row.</param>
    /// <param name="configure">Optional width and alignment, e.g. <c>c =&gt; c.Width(80).AlignRight()</c>.</param>
    public TableBuilder Column(string header, Action<TableColumnOptions>? configure = null)
    {
        var column = new TableColumnOptions(header);
        configure?.Invoke(column);
        Columns.Add(column);
        return this;
    }

    /// <summary>
    /// Adds a row with one value per column. Missing values at the end are left empty.
    /// </summary>
    public TableBuilder Row(params string?[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        _rows.Add(cells);
        return this;
    }

    internal IBlock Build() => BuildTable(_rows);
}

/// <summary>
/// Builds a table with one row per item. Each column says how to turn an item into the text of its cell.
/// </summary>
/// <typeparam name="T">The type of the items, e.g. an invoice line.</typeparam>
public sealed class TableBuilder<T> : TableBuilderBase<TableBuilder<T>>
{
    private readonly IEnumerable<T> _items;
    private readonly List<Func<T, string?>> _values = new();

    internal TableBuilder(IEnumerable<T> items, TextStyle defaultStyle)
        : base(defaultStyle)
    {
        _items = items;
    }

    /// <summary>Adds a column.</summary>
    /// <param name="header">The header text. When no column has a header, the table has no header row.</param>
    /// <param name="value">Gets the cell text for an item, e.g. <c>line =&gt; line.Amount.ToString("N2")</c>.</param>
    /// <param name="configure">Optional width and alignment, e.g. <c>c =&gt; c.Width(80).AlignRight()</c>.</param>
    public TableBuilder<T> Column(string header, Func<T, string?> value, Action<TableColumnOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        var column = new TableColumnOptions(header);
        configure?.Invoke(column);
        Columns.Add(column);
        _values.Add(value);
        return this;
    }

    internal IBlock Build() => BuildTable(_items.Select(item => _values.Select(value => value(item)).ToArray()));
}

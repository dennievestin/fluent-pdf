using FluentPdf.Layout;

namespace FluentPdf;

/// <summary>
/// Defines invisible columns that place content side by side, for example a "from" and a "to" address,
/// or a block of totals pushed to the right edge.
/// </summary>
/// <example>
/// Three equal columns:
/// <code>
/// content.Columns(columns => columns
///     .Column(c => c.Text("Left"))
///     .Column(c => c.Text("Middle"))
///     .Column(c => c.Text("Right")));
/// </code>
/// Totals aligned with the right edge, using an empty column to take up the space on the left:
/// <code>
/// content.Columns(columns => columns
///     .Column(_ => { })
///     .Column(ColumnWidth.Fixed(200), c => c.Text("Total: 120.00", s => s.Bold().AlignRight())));
/// </code>
/// </example>
public sealed class ColumnsBuilder
{
    /// <summary>The space between columns when none is set.</summary>
    public const float DefaultSpacing = 12f;

    private readonly TextStyle _defaultStyle;
    private readonly List<ColumnWidth> _widths = new();
    private readonly List<IBlock> _columns = new();
    private float _spacing = DefaultSpacing;

    internal ColumnsBuilder(TextStyle defaultStyle)
    {
        _defaultStyle = defaultStyle;
    }

    /// <summary>Sets the space between columns in points. The default is 12.</summary>
    public ColumnsBuilder Spacing(float points)
    {
        Guard.NotNegative(points);
        _spacing = points;
        return this;
    }

    /// <summary>Adds a column that shares the free width equally with the other relative columns.</summary>
    public ColumnsBuilder Column(Action<ContentBuilder> content) => Column(ColumnWidth.Relative(), content);

    /// <summary>Adds a column with the given width.</summary>
    /// <param name="width">A fixed width in points (<see cref="ColumnWidth.Fixed"/>) or a share (<see cref="ColumnWidth.Relative"/>).</param>
    /// <param name="content">The content of the column.</param>
    public ColumnsBuilder Column(ColumnWidth width, Action<ContentBuilder> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var builder = new ContentBuilder(_defaultStyle, noPageBreaksIn: "a column");
        content(builder);
        _widths.Add(width);
        _columns.Add(builder.Build());
        return this;
    }

    internal IBlock Build() =>
        _columns.Count == 0 ? EmptyBlock.Instance : new ColumnsBlock(_widths.ToList(), _columns.ToList(), _spacing);
}

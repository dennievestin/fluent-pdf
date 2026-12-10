using FluentPdf.Layout;

namespace FluentPdf;

/// <summary>
/// Adds content that flows from top to bottom: text, tables, columns, images and more.
/// Content that does not fit on a page continues on the next one.
/// </summary>
/// <example>
/// <code>
/// document.Content(content => content
///     .Text("Invoice", style => style.FontSize(20).Bold())
///     .Spacing(10)
///     .Text("Thank you for your business!"));
/// </code>
/// </example>
public sealed class ContentBuilder
{
    /// <summary>The page number format used when none is given.</summary>
    public const string DefaultPageNumberFormat = "Page {page} of {pages}";

    private readonly List<IBlock> _blocks = new();
    private readonly TextStyle _defaultStyle;

    // Where this content goes when page breaks are not allowed there, e.g. "a column"; null in the main content.
    private readonly string? _noPageBreaksIn;

    internal ContentBuilder(TextStyle defaultStyle, string? noPageBreaksIn = null)
    {
        _defaultStyle = defaultStyle;
        _noPageBreaksIn = noPageBreaksIn;
    }

    /// <summary>Adds a paragraph in the document's default style. Long text wraps onto new lines.</summary>
    /// <param name="text">The text. Line breaks (<c>\n</c>) start a new line. Null is treated as empty.</param>
    public ContentBuilder Text(string? text) => Text(text, _defaultStyle);

    /// <summary>Adds a paragraph, adjusting the document's default style.</summary>
    /// <param name="text">The text. Line breaks (<c>\n</c>) start a new line. Null is treated as empty.</param>
    /// <param name="style">Changes to the default style, e.g. <c>s =&gt; s.Bold().FontSize(14)</c>.</param>
    public ContentBuilder Text(string? text, Func<TextStyle, TextStyle> style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return Text(text, style(_defaultStyle));
    }

    /// <summary>Adds a paragraph in the given style.</summary>
    /// <param name="text">The text. Line breaks (<c>\n</c>) start a new line. Null is treated as empty.</param>
    /// <param name="style">The style to use, e.g. one kept in a field and reused.</param>
    public ContentBuilder Text(string? text, TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return Add(new TextBlock(text ?? string.Empty, style));
    }

    /// <summary>Adds empty vertical space.</summary>
    /// <param name="points">The height of the space in points.</param>
    public ContentBuilder Spacing(float points)
    {
        Guard.NotNegative(points);
        return Add(new SpacerBlock(points));
    }

    /// <summary>Adds a horizontal line across the full width, e.g. to separate sections.</summary>
    /// <param name="thickness">Line thickness in points.</param>
    /// <param name="color">Line color. Light gray when not given.</param>
    public ContentBuilder Line(float thickness = 0.5f, Color? color = null)
    {
        Guard.Positive(thickness);
        return Add(new LineBlock(thickness, color ?? Color.LightGray));
    }

    /// <summary>
    /// Adds an image. With no size given it is shown at its natural size (96 pixels per inch), shrunk if it
    /// is wider than the page. With a width and/or height it is scaled, keeping its proportions, to fit.
    /// </summary>
    /// <param name="image">The image to show.</param>
    /// <param name="width">Largest width in points.</param>
    /// <param name="height">Largest height in points.</param>
    /// <param name="alignment">Horizontal position of the image.</param>
    public ContentBuilder Image(PdfImage image, float? width = null, float? height = null, Alignment alignment = Alignment.Left)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (width is { } w)
        {
            Guard.Positive(w, nameof(width));
        }

        if (height is { } h)
        {
            Guard.Positive(h, nameof(height));
        }

        return Add(new ImageBlock(image, width, height, alignment));
    }

    /// <summary>Adds an image loaded from a PNG or JPEG file.</summary>
    /// <param name="path">Path to the image file.</param>
    /// <param name="width">Largest width in points.</param>
    /// <param name="height">Largest height in points.</param>
    /// <param name="alignment">Horizontal position of the image.</param>
    public ContentBuilder Image(string path, float? width = null, float? height = null, Alignment alignment = Alignment.Left) =>
        Image(PdfImage.FromFile(path), width, height, alignment);

    /// <summary>
    /// Places content side by side in invisible columns. Columns share the width equally unless
    /// you give them other widths.
    /// </summary>
    /// <example>
    /// <code>
    /// content.Columns(columns => columns
    ///     .Column(left => left.Text("From:").Text("Redwood Bank"))
    ///     .Column(right => right.Text("To:").Text("Customer Ltd.")));
    /// </code>
    /// </example>
    public ContentBuilder Columns(Action<ColumnsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new ColumnsBuilder(_defaultStyle);
        configure(builder);
        return Add(builder.Build());
    }

    /// <summary>
    /// Adds a table whose rows you add one by one. Tables continue across pages and repeat their header.
    /// </summary>
    /// <example>
    /// <code>
    /// content.Table(table => table
    ///     .Column("Item")
    ///     .Column("Price", column => column.Width(80).AlignRight())
    ///     .Row("Coffee", "3.50")
    ///     .Row("Cake", "4.00"));
    /// </code>
    /// </example>
    public ContentBuilder Table(Action<TableBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new TableBuilder(_defaultStyle);
        configure(builder);
        return Add(builder.Build());
    }

    /// <summary>
    /// Adds a table with one row per item, e.g. invoice lines or transactions.
    /// Tables continue across pages and repeat their header.
    /// </summary>
    /// <example>
    /// <code>
    /// content.Table(invoice.Lines, table => table
    ///     .Column("Description", line => line.Description)
    ///     .Column("Amount", line => line.Amount.ToString("N2"), column => column.Width(80).AlignRight()));
    /// </code>
    /// </example>
    public ContentBuilder Table<T>(IEnumerable<T> items, Action<TableBuilder<T>> configure)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new TableBuilder<T>(items, _defaultStyle);
        configure(builder);
        return Add(builder.Build());
    }

    /// <summary>
    /// Adds the page number. <c>{page}</c> is replaced by the current page number and
    /// <c>{pages}</c> by the total number of pages.
    /// </summary>
    /// <param name="format">The text to show, e.g. <c>"Page {page} of {pages}"</c>.</param>
    /// <param name="style">Changes to the default style.</param>
    public ContentBuilder PageNumber(string format = DefaultPageNumberFormat, Func<TextStyle, TextStyle>? style = null)
    {
        ArgumentNullException.ThrowIfNull(format);
        var resolved = style is null ? _defaultStyle : style(_defaultStyle);
        return Add(new PageNumberBlock(format, resolved));
    }

    /// <summary>Starts a new page: the content added after this goes on the next page.</summary>
    /// <exception cref="InvalidOperationException">Used in a column, the header or the footer, where a page break has no meaning.</exception>
    public ContentBuilder PageBreak()
    {
        if (_noPageBreaksIn is not null)
        {
            throw new InvalidOperationException(
                $"PageBreak() cannot be used in {_noPageBreaksIn}. Page breaks only work in the document's " +
                "main content, not in columns, the header or the footer.");
        }

        return Add(PageBreakBlock.Instance);
    }

    internal IBlock Build() => new StackBlock(_blocks.ToList());

    private ContentBuilder Add(IBlock block)
    {
        _blocks.Add(block);
        return this;
    }
}

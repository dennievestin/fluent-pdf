using FluentPdf.Layout;
using FluentPdf.Rendering;

namespace FluentPdf;

/// <summary>
/// The starting point: describe a document with a chain of method calls, then save it.
/// </summary>
/// <example>
/// <code>
/// PdfDocument.Create()
///     .Header(header => header.Logo("logo.png"))
///     .Content(content => content
///         .Text("Hello world!", style => style.FontSize(20).Bold()))
///     .Footer(footer => footer.PageNumber())
///     .Save("hello.pdf");
/// </code>
/// </example>
/// <remarks>
/// The callbacks you pass to <see cref="Header"/>, <see cref="Footer"/> and <see cref="Content"/> run
/// when the document is saved, so the order of the calls in the chain does not matter.
/// </remarks>
public sealed class PdfDocument
{
    private readonly List<Action<ContentBuilder>> _content = new();
    private readonly MetadataBuilder _metadata = new();
    private PageSize _pageSize = PageSize.A4;
    private PageMargins _margins = PageMargins.All(Unit.Mm(15));
    private TextStyle _defaultTextStyle = TextStyle.Default;
    private Action<HeaderBuilder>? _header;
    private Action<FooterBuilder>? _footer;

    private PdfDocument()
    {
    }

    /// <summary>Starts a new document: A4, 15 mm margins, Helvetica 10 pt.</summary>
    public static PdfDocument Create() => new();

    /// <summary>Sets the page size, e.g. <c>PageSize.Letter</c> or <c>PageSize.A4.Landscape()</c>.</summary>
    public PdfDocument Size(PageSize size)
    {
        Guard.Positive(size.Width, nameof(size));
        Guard.Positive(size.Height, nameof(size));
        _pageSize = size;
        return this;
    }

    /// <summary>Sets the same margin on all sides, in points. Use <see cref="Unit"/> for millimeters.</summary>
    public PdfDocument Margins(float all) => Margins(all, all, all, all);

    /// <summary>Sets the margins in points.</summary>
    /// <param name="horizontal">Left and right margin.</param>
    /// <param name="vertical">Top and bottom margin.</param>
    public PdfDocument Margins(float horizontal, float vertical) => Margins(horizontal, vertical, horizontal, vertical);

    /// <summary>Sets each margin in points.</summary>
    public PdfDocument Margins(float left, float top, float right, float bottom) =>
        Margins(new PageMargins(left, top, right, bottom));

    /// <summary>Sets the margins, e.g. <c>PageMargins.All(Unit.Mm(20))</c>.</summary>
    public PdfDocument Margins(PageMargins margins)
    {
        var (left, top, right, bottom) = margins;
        Guard.NotNegative(left);
        Guard.NotNegative(top);
        Guard.NotNegative(right);
        Guard.NotNegative(bottom);
        _margins = margins;
        return this;
    }

    /// <summary>
    /// Changes the text style that all text starts from, e.g. <c>s =&gt; s.Font(FontFamily.Times).FontSize(11)</c>.
    /// </summary>
    public PdfDocument DefaultTextStyle(Func<TextStyle, TextStyle> style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _defaultTextStyle = style(_defaultTextStyle);
        return this;
    }

    /// <summary>Sets document properties such as the title and author.</summary>
    public PdfDocument Metadata(Action<MetadataBuilder> metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        metadata(_metadata);
        return this;
    }

    /// <summary>Defines the header shown at the top of every page. Calling it again replaces the header.</summary>
    public PdfDocument Header(Action<HeaderBuilder> header)
    {
        ArgumentNullException.ThrowIfNull(header);
        _header = header;
        return this;
    }

    /// <summary>Defines the footer shown at the bottom of every page. Calling it again replaces the footer.</summary>
    public PdfDocument Footer(Action<FooterBuilder> footer)
    {
        ArgumentNullException.ThrowIfNull(footer);
        _footer = footer;
        return this;
    }

    /// <summary>Adds the main content. Calling it again adds more content after what is already there.</summary>
    public PdfDocument Content(Action<ContentBuilder> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _content.Add(content);
        return this;
    }

    /// <summary>Generates the PDF and writes it to a file, replacing the file if it exists.</summary>
    /// <remarks>
    /// The whole document is generated before the file is opened, so if generation fails
    /// (for example because an image is missing) an existing file is left untouched.
    /// </remarks>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        File.WriteAllBytes(path, ToArray());
    }

    /// <summary>Generates the PDF and writes it to a stream. The stream is not closed.</summary>
    public void Save(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var document = BuildDefinition();
        var layout = Paginator.Paginate(document);
        DocumentRenderer.Render(document, layout, _metadata, stream);
    }

    /// <summary>Generates the PDF and returns its bytes, e.g. to send from a web API.</summary>
    public byte[] ToArray()
    {
        using var stream = new MemoryStream();
        Save(stream);
        return stream.ToArray();
    }

    private DocumentDefinition BuildDefinition()
    {
        var body = new ContentBuilder(_defaultTextStyle);
        foreach (var content in _content)
        {
            content(body);
        }

        HeaderBuilder? header = null;
        if (_header is not null)
        {
            header = new HeaderBuilder(_defaultTextStyle);
            _header(header);
        }

        FooterBuilder? footer = null;
        if (_footer is not null)
        {
            footer = new FooterBuilder(_defaultTextStyle);
            _footer(footer);
        }

        return new DocumentDefinition(
            _pageSize,
            _margins,
            body.Build(),
            header?.Build(),
            header?.SpacingBelow ?? 0,
            footer?.Build(),
            footer?.SpacingAbove ?? 0);
    }
}

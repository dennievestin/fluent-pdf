using FluentPdf.Layout;

namespace FluentPdf;

/// <summary>
/// The header repeated at the top of every page: a logo in the top left corner and any content
/// beside it, such as the company name or the document title.
/// </summary>
/// <example>
/// <code>
/// document.Header(header => header
///     .Logo("logo.png", maxWidth: 120, maxHeight: 40)
///     .Content(c => c.Text("INVOICE", s => s.FontSize(20).Bold().AlignRight())));
/// </code>
/// </example>
public sealed class HeaderBuilder
{
    /// <summary>The space between the header and the page content when none is set.</summary>
    public const float DefaultSpacing = 16f;

    private const float LogoGap = 12f;

    private readonly ContentBuilder _content;
    private PdfImage? _logo;
    private float _logoMaxWidth;
    private float _logoMaxHeight;

    internal HeaderBuilder(TextStyle defaultStyle)
    {
        _content = new ContentBuilder(defaultStyle, noPageBreaksIn: "the header");
    }

    internal float SpacingBelow { get; private set; } = DefaultSpacing;

    /// <summary>
    /// Shows a logo in the top left corner of every page, scaled to fit inside
    /// <paramref name="maxWidth"/> × <paramref name="maxHeight"/> points while keeping its proportions.
    /// </summary>
    public HeaderBuilder Logo(PdfImage image, float maxWidth = 150, float maxHeight = 50)
    {
        ArgumentNullException.ThrowIfNull(image);
        Guard.Positive(maxWidth);
        Guard.Positive(maxHeight);
        _logo = image;
        _logoMaxWidth = maxWidth;
        _logoMaxHeight = maxHeight;
        return this;
    }

    /// <summary>Shows a logo from a PNG or JPEG file in the top left corner of every page.</summary>
    public HeaderBuilder Logo(string path, float maxWidth = 150, float maxHeight = 50) =>
        Logo(PdfImage.FromFile(path), maxWidth, maxHeight);

    /// <summary>Adds content to the header. With a logo, the content is placed to the right of it.</summary>
    public HeaderBuilder Content(Action<ContentBuilder> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        content(_content);
        return this;
    }

    /// <summary>Sets the space between the header and the page content, in points. The default is 16.</summary>
    public HeaderBuilder Spacing(float points)
    {
        Guard.NotNegative(points);
        SpacingBelow = points;
        return this;
    }

    internal IBlock Build()
    {
        if (_logo is null)
        {
            return _content.Build();
        }

        // Size the logo column to the logo itself so the content can start right next to it.
        var scale = Math.Min(_logoMaxWidth / _logo.Width, _logoMaxHeight / _logo.Height);
        var logoWidth = _logo.Width * scale;
        var logo = new ImageBlock(_logo, logoWidth, _logo.Height * scale, Alignment.Left);

        return new ColumnsBlock(
            new[] { ColumnWidth.Fixed(logoWidth), ColumnWidth.Relative() },
            new[] { logo, _content.Build() },
            LogoGap);
    }
}

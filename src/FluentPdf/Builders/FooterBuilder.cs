using FluentPdf.Layout;

namespace FluentPdf;

/// <summary>The footer repeated at the bottom of every page, typically holding the page number.</summary>
/// <example>
/// <code>
/// document.Footer(footer => footer
///     .Content(c => c.Line())
///     .PageNumber("Page {page} of {pages}"));
/// </code>
/// </example>
public sealed class FooterBuilder
{
    /// <summary>The space between the page content and the footer when none is set.</summary>
    public const float DefaultSpacing = 12f;

    private readonly ContentBuilder _content;

    internal FooterBuilder(TextStyle defaultStyle)
    {
        _content = new ContentBuilder(defaultStyle, noPageBreaksIn: "the footer");
    }

    internal float SpacingAbove { get; private set; } = DefaultSpacing;

    /// <summary>Adds content to the footer.</summary>
    public FooterBuilder Content(Action<ContentBuilder> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        content(_content);
        return this;
    }

    /// <summary>
    /// Adds the page number, centered unless the style says otherwise. <c>{page}</c> is replaced by the
    /// current page number and <c>{pages}</c> by the total number of pages.
    /// </summary>
    /// <param name="format">The text to show, e.g. <c>"Page {page} of {pages}"</c> or <c>"{page}"</c>.</param>
    /// <param name="style">Changes to the style, e.g. <c>s =&gt; s.AlignRight().FontSize(8)</c>.</param>
    public FooterBuilder PageNumber(string format = ContentBuilder.DefaultPageNumberFormat, Func<TextStyle, TextStyle>? style = null)
    {
        _content.PageNumber(format, s => style is null ? s.AlignCenter() : style(s.AlignCenter()));
        return this;
    }

    /// <summary>Sets the space between the page content and the footer, in points. The default is 12.</summary>
    public FooterBuilder Spacing(float points)
    {
        Guard.NotNegative(points);
        SpacingAbove = points;
        return this;
    }

    internal IBlock Build() => _content.Build();
}

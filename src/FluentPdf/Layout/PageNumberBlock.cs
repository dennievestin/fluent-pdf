using System.Globalization;

namespace FluentPdf.Layout;

/// <summary>
/// A single line showing the page number, e.g. "Page 2 of 5". The text is filled in when the page is
/// drawn, after pagination, which is the only time the total number of pages is known.
/// </summary>
internal sealed class PageNumberBlock : IBlock
{
    public const string PagePlaceholder = "{page}";
    public const string TotalPagesPlaceholder = "{pages}";

    private readonly string _format;
    private readonly TextStyle _style;

    public PageNumberBlock(string format, TextStyle style)
    {
        _format = format;
        _style = style;
    }

    public LayoutResult Layout(LayoutArea area)
    {
        var lineHeight = _style.LineHeightInPoints;
        if (lineHeight > area.Height && !area.IsTopOfPage)
        {
            return LayoutResult.NothingFits(this);
        }

        var width = area.Width;
        var style = _style;
        var format = _format;
        var font = style.ResolveFont();

        return LayoutResult.Complete(new Fragment(lineHeight, (context, left, top) =>
        {
            var text = Format(format, context.PageNumber, context.TotalPages);
            var x = left + TextBlock.AlignmentOffset(width, font.MeasureWidth(text, style.Size), style.TextAlignment);
            context.Canvas.DrawText(text, x, TextBlock.Baseline(top, font, style), style);
        }));
    }

    internal static string Format(string format, int page, int totalPages) => format
        .Replace(PagePlaceholder, page.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
        .Replace(TotalPagesPlaceholder, totalPages.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
}

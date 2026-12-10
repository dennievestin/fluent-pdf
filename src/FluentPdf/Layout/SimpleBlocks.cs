namespace FluentPdf.Layout;

/// <summary>Content that is already fully laid out: an empty column, or a finished part of a split.</summary>
internal sealed class EmptyBlock : IBlock
{
    public static readonly EmptyBlock Instance = new();

    private EmptyBlock()
    {
    }

    public LayoutResult Layout(LayoutArea area) => LayoutResult.Complete(Fragment.Empty);
}

/// <summary>Vertical white space.</summary>
internal sealed class SpacerBlock : IBlock
{
    private readonly float _height;

    public SpacerBlock(float height)
    {
        _height = height;
    }

    // Space that does not fit is simply dropped: carrying it over would only push content down on the next page.
    public LayoutResult Layout(LayoutArea area) =>
        LayoutResult.Complete(new Fragment(Math.Min(_height, area.Height), static (_, _, _) => { }, isBlank: true));
}

/// <summary>
/// Forces the content that follows onto a new page. Handled by <see cref="StackBlock"/>, and only allowed
/// in the document's main content (see <see cref="ContentBuilder.PageBreak"/>).
/// </summary>
internal sealed class PageBreakBlock : IBlock
{
    public static readonly PageBreakBlock Instance = new();

    private PageBreakBlock()
    {
    }

    public LayoutResult Layout(LayoutArea area) => LayoutResult.Complete(Fragment.Empty);
}

/// <summary>A horizontal line across the full available width.</summary>
internal sealed class LineBlock : IBlock
{
    private readonly float _thickness;
    private readonly Color _color;

    public LineBlock(float thickness, Color color)
    {
        _thickness = thickness;
        _color = color;
    }

    public LayoutResult Layout(LayoutArea area)
    {
        if (_thickness > area.Height && !area.IsTopOfPage)
        {
            return LayoutResult.NothingFits(this);
        }

        var width = area.Width;
        var thickness = _thickness;
        var color = _color;
        return LayoutResult.Complete(new Fragment(thickness, (context, left, top) =>
        {
            var middle = top + thickness / 2f;
            context.Canvas.DrawLine(left, middle, left + width, middle, thickness, color);
        }));
    }
}

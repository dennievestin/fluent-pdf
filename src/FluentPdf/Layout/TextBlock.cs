using FluentPdf.Fonts;

namespace FluentPdf.Layout;

/// <summary>
/// A paragraph of text in one style. It wraps to the available width and can continue on the next
/// page line by line.
/// </summary>
internal sealed class TextBlock : IBlock
{
    private readonly string _text;
    private readonly TextStyle _style;

    // Set when this block is the remainder of a paragraph that was split across pages.
    private readonly IReadOnlyList<string>? _remainingLines;

    public TextBlock(string text, TextStyle style)
    {
        _text = text;
        _style = style;
    }

    private TextBlock(IReadOnlyList<string> remainingLines, TextStyle style)
        : this(string.Empty, style)
    {
        _remainingLines = remainingLines;
    }

    /// <summary>The paragraph split into measured words, for sizing table columns to their content.</summary>
    public MeasuredText Prepare() =>
        TextWrapper.Prepare(_remainingLines is null ? _text : string.Join('\n', _remainingLines), _style);

    public LayoutResult Layout(LayoutArea area)
    {
        var lines = _remainingLines ?? TextWrapper.Wrap(_text, _style, area.Width);
        var lineHeight = _style.LineHeightInPoints;

        var linesThatFit = (int)Math.Floor((area.Height + 0.01f) / lineHeight);
        if (linesThatFit <= 0)
        {
            if (!area.IsTopOfPage)
            {
                return LayoutResult.NothingFits(this);
            }

            linesThatFit = 1; // Never leave a fresh page empty, even if the line is taller than the page.
        }

        if (linesThatFit >= lines.Count)
        {
            return LayoutResult.Complete(CreateFragment(lines, area.Width));
        }

        var placed = lines.Take(linesThatFit).ToList();
        var rest = lines.Skip(linesThatFit).ToList();
        return LayoutResult.Partial(CreateFragment(placed, area.Width), new TextBlock(rest, _style));
    }

    private Fragment CreateFragment(IReadOnlyList<string> lines, float width)
    {
        var style = _style;
        var font = style.ResolveFont();
        var lineHeight = style.LineHeightInPoints;

        return new Fragment(
            lines.Count * lineHeight,
            (context, left, top) =>
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Length == 0)
                {
                    continue;
                }

                var lineTop = top + i * lineHeight;
                var x = left + AlignmentOffset(width, font.MeasureWidth(lines[i], style.Size), style.TextAlignment);
                context.Canvas.DrawText(lines[i], x, Baseline(lineTop, font, style), style);
            }
        },
            isBlank: lines.All(string.IsNullOrWhiteSpace));
    }

    /// <summary>The baseline that centers the font's ascender-to-descender box in the line.</summary>
    internal static float Baseline(float lineTop, FontFace font, TextStyle style)
    {
        var ascent = font.Ascender * style.Size / 1000f;
        var glyphHeight = (font.Ascender - font.Descender) * style.Size / 1000f;
        return lineTop + (style.LineHeightInPoints - glyphHeight) / 2f + ascent;
    }

    internal static float AlignmentOffset(float availableWidth, float contentWidth, Alignment alignment) => alignment switch
    {
        Alignment.Center => (availableWidth - contentWidth) / 2f,
        Alignment.Right => availableWidth - contentWidth,
        _ => 0f,
    };
}

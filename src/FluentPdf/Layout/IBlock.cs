using FluentPdf.Rendering;

namespace FluentPdf.Layout;

/// <summary>
/// A piece of content that can be laid out on pages: a paragraph, an image, a table and so on.
/// </summary>
/// <remarks>
/// <para>
/// Layout follows one simple contract: <em>place what fits, return the rest</em>.
/// A block is given an area and returns a <see cref="LayoutResult"/> with the part that fits
/// (a <see cref="Fragment"/>) and, if it did not fit entirely, a new block holding the remainder.
/// The paginator then lays out the remainder on the next page.
/// </para>
/// <para>
/// Blocks are immutable, and laying one out has no side effects, so a parent can try a child
/// and throw the result away.
/// </para>
/// <para>
/// When <see cref="LayoutArea.IsTopOfPage"/> is true, a block must place at least part of itself.
/// Moving to a fresh page would not give it more room, so refusing would loop forever.
/// </para>
/// </remarks>
internal interface IBlock
{
    LayoutResult Layout(LayoutArea area);
}

/// <summary>The space a block may use.</summary>
/// <param name="Width">Available width in points.</param>
/// <param name="Height">Available height in points.</param>
/// <param name="IsTopOfPage">True when nothing has been placed above on this page.</param>
internal readonly record struct LayoutArea(float Width, float Height, bool IsTopOfPage);

/// <summary>Draws a laid-out fragment with its top-left corner at (<c>left</c>, <c>top</c>).</summary>
internal delegate void DrawAction(RenderContext context, float left, float top);

/// <summary>A laid-out piece of content with a known height, ready to be drawn.</summary>
internal sealed class Fragment
{
    public static readonly Fragment Empty = new(0, static (_, _, _) => { }, isBlank: true);

    private readonly DrawAction _draw;

    public Fragment(float height, DrawAction draw, bool isBlank = false)
    {
        Height = height;
        _draw = draw;
        IsBlank = isBlank;
    }

    public float Height { get; }

    /// <summary>
    /// True when the fragment draws nothing, such as spacing or empty text. A page that holds only blank
    /// fragments still counts as empty, so the next block is not moved on and leaves a blank page behind.
    /// </summary>
    public bool IsBlank { get; }

    public void Draw(RenderContext context, float left, float top) => _draw(context, left, top);
}

/// <summary>The outcome of laying out a block.</summary>
internal readonly record struct LayoutResult
{
    private LayoutResult(Fragment? fragment, IBlock? remainder)
    {
        Fragment = fragment;
        Remainder = remainder;
    }

    /// <summary>The part that was placed, or null when nothing fit.</summary>
    public Fragment? Fragment { get; }

    /// <summary>What still has to be placed on the following pages, or null when the block is finished.</summary>
    public IBlock? Remainder { get; }

    public bool IsComplete => Remainder is null;

    /// <summary>The whole block fit.</summary>
    public static LayoutResult Complete(Fragment fragment) => new(fragment, null);

    /// <summary>Part of the block fit; <paramref name="remainder"/> continues on the next page.</summary>
    public static LayoutResult Partial(Fragment fragment, IBlock remainder) => new(fragment, remainder);

    /// <summary>Nothing fit; try the whole block again on the next page.</summary>
    public static LayoutResult NothingFits(IBlock block) => new(null, block);
}

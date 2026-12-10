namespace FluentPdf.Layout;

/// <summary>Blocks placed one below the other. This is the main flow of a document.</summary>
internal sealed class StackBlock : IBlock
{
    private readonly IReadOnlyList<IBlock> _children;

    public StackBlock(IReadOnlyList<IBlock> children)
    {
        _children = children;
    }

    public LayoutResult Layout(LayoutArea area)
    {
        var placed = new List<(Fragment Fragment, float Offset)>();
        var usedHeight = 0f;

        for (var i = 0; i < _children.Count; i++)
        {
            var child = _children[i];

            if (child is PageBreakBlock)
            {
                var afterBreak = Rest(i + 1);
                return afterBreak.Count == 0
                    ? LayoutResult.Complete(Combine(placed, usedHeight))
                    : LayoutResult.Partial(Combine(placed, usedHeight), new StackBlock(afterBreak));
            }

            var childArea = area with
            {
                Height = area.Height - usedHeight,
                IsTopOfPage = area.IsTopOfPage && placed.Count == 0,
            };
            var result = child.Layout(childArea);

            if (result.Fragment is null && area.IsTopOfPage && placed.Count > 0 && placed.All(item => item.Fragment.IsBlank))
            {
                // Only blank content (spacing, empty text) is above, so moving the block on would leave this
                // page blank. Drop the blank content instead and give the block the whole page, as the next
                // page would.
                placed.Clear();
                usedHeight = 0;
                result = child.Layout(area);
            }

            if (result.Fragment is null)
            {
                return placed.Count == 0
                    ? LayoutResult.NothingFits(this)
                    : LayoutResult.Partial(Combine(placed, usedHeight), new StackBlock(Rest(i)));
            }

            placed.Add((result.Fragment, usedHeight));
            usedHeight += result.Fragment.Height;

            if (result.Remainder is not null)
            {
                var rest = new List<IBlock> { result.Remainder };
                rest.AddRange(Rest(i + 1));
                return LayoutResult.Partial(Combine(placed, usedHeight), new StackBlock(rest));
            }
        }

        return LayoutResult.Complete(Combine(placed, usedHeight));
    }

    private List<IBlock> Rest(int fromIndex) => _children.Skip(fromIndex).ToList();

    private static Fragment Combine(List<(Fragment Fragment, float Offset)> placed, float height) =>
        new(
            height,
            (context, left, top) =>
            {
                foreach (var (fragment, offset) in placed)
                {
                    fragment.Draw(context, left, top + offset);
                }
            },
            isBlank: placed.All(item => item.Fragment.IsBlank));
}

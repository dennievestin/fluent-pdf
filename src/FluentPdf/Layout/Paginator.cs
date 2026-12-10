namespace FluentPdf.Layout;

/// <summary>Everything needed to produce a document, collected from the builders.</summary>
internal sealed record DocumentDefinition(
    PageSize PageSize,
    PageMargins Margins,
    IBlock Body,
    IBlock? Header,
    float HeaderSpacing,
    IBlock? Footer,
    float FooterSpacing);

/// <summary>The document split into pages, with every element's position known.</summary>
/// <param name="Header">The header, drawn at the top of each page, or null.</param>
/// <param name="Footer">The footer, drawn at the bottom of each page, or null.</param>
/// <param name="BodyTop">Distance from the top of the page to the body.</param>
/// <param name="FooterTop">Distance from the top of the page to the footer.</param>
/// <param name="Pages">The body content of each page.</param>
internal sealed record DocumentLayout(
    Fragment? Header,
    Fragment? Footer,
    float BodyTop,
    float FooterTop,
    IReadOnlyList<Fragment> Pages);

/// <summary>
/// Splits the document body into pages. This happens before anything is drawn, so the total
/// number of pages is known when "Page X of Y" is written.
/// </summary>
internal static class Paginator
{
    // A safety net: well-behaved blocks always make progress, but a bug must not hang the caller.
    private const int MaxPages = 100_000;

    public static DocumentLayout Paginate(DocumentDefinition document)
    {
        var page = document.PageSize;
        var margins = document.Margins;
        var width = page.Width - margins.Left - margins.Right;
        if (width <= 0)
        {
            throw new InvalidOperationException("The left and right margins are wider than the page.");
        }

        var header = LayoutRepeatedPart(document.Header, width, page.Height / 2, "header");
        var footer = LayoutRepeatedPart(document.Footer, width, page.Height / 2, "footer");

        var bodyTop = margins.Top + (header is null ? 0 : header.Height + document.HeaderSpacing);
        var footerTop = page.Height - margins.Bottom - (footer?.Height ?? 0);
        var bodyBottom = footer is null ? footerTop : footerTop - document.FooterSpacing;
        var bodyHeight = bodyBottom - bodyTop;
        if (bodyHeight <= 0)
        {
            throw new InvalidOperationException(
                "There is no room left for content: the margins, header and footer fill the whole page.");
        }

        var pages = new List<Fragment>();
        IBlock? remaining = document.Body;
        while (remaining is not null)
        {
            var result = remaining.Layout(new LayoutArea(width, bodyHeight, IsTopOfPage: true));
            if (result.Fragment is null)
            {
                throw new InvalidOperationException("Content could not be placed even on an empty page.");
            }

            pages.Add(result.Fragment);
            remaining = result.Remainder;

            if (pages.Count > MaxPages)
            {
                throw new InvalidOperationException($"The document grew beyond {MaxPages} pages; layout stopped.");
            }
        }

        return new DocumentLayout(header, footer, bodyTop, footerTop, pages);
    }

    private static Fragment? LayoutRepeatedPart(IBlock? block, float width, float maxHeight, string name)
    {
        // Far taller than any page, so the part is measured at its natural height and is never squeezed.
        const float Unlimited = 1_000_000f;

        if (block is null)
        {
            return null;
        }

        var result = block.Layout(new LayoutArea(width, Unlimited, IsTopOfPage: true));
        if (result.Fragment is null || !result.IsComplete || result.Fragment.Height > maxHeight)
        {
            throw new InvalidOperationException($"The {name} is too tall: it may use at most half of the page height.");
        }

        return result.Fragment;
    }
}

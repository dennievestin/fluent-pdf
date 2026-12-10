namespace FluentPdf.Rendering;

/// <summary>What a laid-out element needs to know when it is drawn onto a page.</summary>
/// <param name="Canvas">The page being drawn.</param>
/// <param name="PageNumber">The number of the page being drawn, starting at 1.</param>
/// <param name="TotalPages">The number of pages in the document.</param>
internal sealed record RenderContext(PdfCanvas Canvas, int PageNumber, int TotalPages);

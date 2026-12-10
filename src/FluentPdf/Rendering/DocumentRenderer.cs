using FluentPdf.Layout;
using FluentPdf.Pdf;

namespace FluentPdf.Rendering;

/// <summary>Writes a laid-out document as a PDF file.</summary>
internal static class DocumentRenderer
{
    private const string Producer = "FluentPdf";

    public static void Render(DocumentDefinition document, DocumentLayout layout, MetadataBuilder metadata, Stream output)
    {
        var writer = new PdfWriter(output);
        var resources = new ResourceRegistry();

        // These objects are referenced by the pages, so their ids are needed before they are written.
        var catalogId = writer.ReserveObjectId();
        var pagesId = writer.ReserveObjectId();
        var resourcesId = writer.ReserveObjectId();

        var pageIds = new List<int>();
        for (var i = 0; i < layout.Pages.Count; i++)
        {
            var content = DrawPage(document, layout, resources, pageNumber: i + 1);
            var contentId = writer.WriteStream("/Filter /FlateDecode", PdfFormat.Deflate(content));
            pageIds.Add(writer.WriteObject(
                $"<< /Type /Page /Parent {PdfFormat.Reference(pagesId)} " +
                $"/MediaBox [0 0 {PdfFormat.Number(document.PageSize.Width)} {PdfFormat.Number(document.PageSize.Height)}] " +
                $"/Resources {PdfFormat.Reference(resourcesId)} /Contents {PdfFormat.Reference(contentId)} >>"));
        }

        writer.WriteObject(
            $"<< /Type /Pages /Kids {PdfFormat.ReferenceArray(pageIds)} /Count {pageIds.Count} >>",
            pagesId);
        resources.Write(writer, resourcesId);
        var infoId = writer.WriteObject(InfoDictionary(metadata));
        writer.WriteObject($"<< /Type /Catalog /Pages {PdfFormat.Reference(pagesId)} >>", catalogId);
        writer.Finish(catalogId, infoId);
    }

    private static byte[] DrawPage(DocumentDefinition document, DocumentLayout layout, ResourceRegistry resources, int pageNumber)
    {
        var canvas = new PdfCanvas(document.PageSize.Height, resources);
        var context = new RenderContext(canvas, pageNumber, layout.Pages.Count);
        var left = document.Margins.Left;

        layout.Header?.Draw(context, left, document.Margins.Top);
        layout.Pages[pageNumber - 1].Draw(context, left, layout.BodyTop);
        layout.Footer?.Draw(context, left, layout.FooterTop);

        return canvas.ToBytes();
    }

    private static string InfoDictionary(MetadataBuilder metadata)
    {
        var entries = new List<string> { "/Producer " + PdfFormat.TextString(Producer) };
        AddText(entries, "Title", metadata.DocumentTitle);
        AddText(entries, "Author", metadata.DocumentAuthor);
        AddText(entries, "Subject", metadata.DocumentSubject);
        AddText(entries, "Keywords", metadata.DocumentKeywords);
        AddText(entries, "Creator", metadata.DocumentCreator);
        entries.Add("/CreationDate " + PdfFormat.Date(metadata.DocumentCreationDate ?? DateTimeOffset.Now));
        return "<< " + string.Join(" ", entries) + " >>";
    }

    private static void AddText(List<string> entries, string key, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            entries.Add($"/{key} {PdfFormat.TextString(value)}");
        }
    }
}

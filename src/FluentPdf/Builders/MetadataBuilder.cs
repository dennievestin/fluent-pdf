namespace FluentPdf;

/// <summary>
/// Document properties shown by PDF readers (for example under File › Properties) and used by search tools.
/// </summary>
public sealed class MetadataBuilder
{
    internal MetadataBuilder()
    {
    }

    internal string? DocumentTitle { get; private set; }

    internal string? DocumentAuthor { get; private set; }

    internal string? DocumentSubject { get; private set; }

    internal string? DocumentKeywords { get; private set; }

    internal string? DocumentCreator { get; private set; }

    internal DateTimeOffset? DocumentCreationDate { get; private set; }

    /// <summary>The document title. Many readers show it in the window title.</summary>
    public MetadataBuilder Title(string title)
    {
        DocumentTitle = title;
        return this;
    }

    /// <summary>The person or organization that wrote the document.</summary>
    public MetadataBuilder Author(string author)
    {
        DocumentAuthor = author;
        return this;
    }

    /// <summary>What the document is about.</summary>
    public MetadataBuilder Subject(string subject)
    {
        DocumentSubject = subject;
        return this;
    }

    /// <summary>Keywords for search, e.g. <c>"invoice, 2026, Redwood Bank"</c>.</summary>
    public MetadataBuilder Keywords(string keywords)
    {
        DocumentKeywords = keywords;
        return this;
    }

    /// <summary>The application that created the content, e.g. <c>"Redwood Billing"</c>.</summary>
    public MetadataBuilder Creator(string creator)
    {
        DocumentCreator = creator;
        return this;
    }

    /// <summary>
    /// The creation date. Defaults to the time the PDF is generated; set it to get byte-for-byte
    /// identical files from identical input.
    /// </summary>
    public MetadataBuilder CreationDate(DateTimeOffset date)
    {
        DocumentCreationDate = date;
        return this;
    }
}

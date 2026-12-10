namespace FluentPdf;

/// <summary>Which lines are drawn in a table.</summary>
public enum TableBorders
{
    /// <summary>No lines at all.</summary>
    None,

    /// <summary>A line under the header and between rows. The default, and the usual look for invoices.</summary>
    Horizontal,

    /// <summary>A full grid around every cell.</summary>
    Grid,
}

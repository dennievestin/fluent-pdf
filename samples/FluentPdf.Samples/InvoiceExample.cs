using System.Globalization;

namespace FluentPdf.Samples;

/// <summary>An invoice whose line items run over more than one page.</summary>
public static class InvoiceExample
{
    private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");

    public static PdfDocument Create(string logoPath)
    {
        var invoice = SampleData.CreateInvoice();
        var primary = Color.FromHex("#184D32");
        var label = TextStyle.Default.FontSize(8).FontColor(Color.Gray);

        return PdfDocument.Create()
            .Size(PageSize.A4)
            .Margins(Unit.Mm(18))
            .Metadata(m => m.Title($"Invoice {invoice.Number}").Author("Redwood Bank"))
            .Header(header => header
                .Logo(logoPath, maxWidth: 130, maxHeight: 44)
                .Content(c => c
                    .Text("INVOICE", s => s.FontSize(22).Bold().FontColor(primary).AlignRight())
                    .Text($"No. {invoice.Number}", s => s.AlignRight())))
            .Footer(footer => footer
                .Content(c => c
                    .Line()
                    .Spacing(4)
                    .Columns(columns => columns
                        .Column(col => col.Text("Redwood Bank · 1 Main Street · 111 22 Stockholm", s => s.FontSize(8)))
                        .Column(col => col.PageNumber("Page {page} of {pages}", s => s.FontSize(8).AlignRight())))))
            .Content(content => content
                // Invisible columns spread the address and invoice details evenly across the page.
                .Columns(columns => columns
                    .Column(c => c
                        .Text("FROM", label)
                        .Text("Redwood Bank", s => s.Bold())
                        .Text("1 Main Street\n111 22 Stockholm\nSweden"))
                    .Column(c => c
                        .Text("BILL TO", label)
                        .Text(invoice.Customer, s => s.Bold())
                        .Text(invoice.CustomerAddress))
                    .Column(c => c
                        .Text("INVOICE DATE", label)
                        .Text(invoice.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                        .Spacing(4)
                        .Text("DUE DATE", label)
                        .Text(invoice.DueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))))
                .Spacing(24)
                .Table(invoice.Lines, table => table
                    .Column("#", line => line.Position.ToString(CultureInfo.InvariantCulture), c => c.Width(24))
                    .Column("Description", line => line.Description, c => c.RelativeWidth(3))
                    .Column("Qty", line => line.Quantity.ToString(Swedish), c => c.Width(40).AlignRight())
                    .Column("Unit price", line => Money(line.UnitPrice), c => c.Width(80).AlignRight())
                    .Column("Amount", line => Money(line.Amount), c => c.Width(90).AlignRight())
                    .HeaderBackground(primary)
                    .HeaderStyle(s => s.Bold().FontColor(Color.White))
                    .StripedRows())
                .Spacing(12)
                // An empty relative column pushes the totals to the right edge.
                .Columns(columns => columns
                    .Column(_ => { })
                    .Column(ColumnWidth.Fixed(220), totals => totals
                        .Table(table => table
                            .Column(string.Empty)
                            .Column(string.Empty, c => c.AlignRight())
                            .Borders(TableBorders.None)
                            .Row("Subtotal", Money(invoice.Subtotal))
                            .Row("VAT 25 %", Money(invoice.Vat))
                            .SummaryRow("Total due", Money(invoice.Total)))))
                .Spacing(24)
                .Text("Payment terms", s => s.Bold())
                .Text($"Please pay within 30 days to account 123-4567, quoting invoice number {invoice.Number}. " +
                      "Thank you for your business — we look forward to working with you again!"));
    }

    private static string Money(decimal amount) => amount.ToString("N2", Swedish) + " kr";
}

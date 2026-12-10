using System.Globalization;

namespace FluentPdf.Samples;

/// <summary>A long list of account transactions in landscape, spanning several pages.</summary>
public static class TransactionReportExample
{
    // Swedish formatting writes negative amounts with a real minus sign (U+2212), e.g. "−604,84".
    private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");

    public static PdfDocument Create(string logoPath)
    {
        var transactions = SampleData.CreateTransactions(count: 180);

        return PdfDocument.Create()
            .Size(PageSize.A4.Landscape())
            .Margins(Unit.Mm(12))
            .DefaultTextStyle(s => s.FontSize(9))
            .Metadata(m => m.Title("Account transactions"))
            .Header(header => header
                .Logo(logoPath, maxWidth: 120, maxHeight: 40)
                .Content(c => c
                    .Text("Account transactions", s => s.FontSize(16).Bold().AlignRight())
                    .Text("Account 1234-56789 · January – March 2026", s => s.FontColor(Color.Gray).AlignRight())))
            .Footer(footer => footer.PageNumber("{page} / {pages}", s => s.FontSize(8).FontColor(Color.Gray)))
            .Content(content => content
                .Table(transactions, table => table
                    .Column("Date", t => t.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), c => c.Width(70))
                    .Column("Reference", t => t.Reference, c => c.Width(80).AlignLeft())
                    .Column("Description", t => t.Description, c => c.RelativeWidth(1))
                    .Column("Category", t => t.Category, c => c.Width(100).AlignCenter())
                    .Column("Amount", t => t.Amount.ToString("N2", Swedish), c => c.Width(80).AlignRight())
                    .Column("Balance", t => t.Balance.ToString("N2", Swedish), c => c.Width(80).AlignRight())
                    .Borders(TableBorders.Grid)
                    .HeaderBackground(Color.LightGray)
                    .SummaryRow(null, null, "Closing balance", null, null,
                        transactions[^1].Balance.ToString("N2", Swedish))));
    }
}

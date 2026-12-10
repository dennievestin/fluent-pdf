using System.Globalization;

namespace FluentPdf.Samples;

/// <summary>
/// An international price list set in an embedded TrueType font (Noto Sans), with prices in local
/// currencies. The built-in PDF fonts lack symbols such as ₺, ₹ and ₫; an embedded font has them.
/// </summary>
public static class PriceListExample
{
    public static PdfDocument Create(string logoPath, string fontFolder)
    {
        // One family, four faces: Bold() and Italic() pick the matching file.
        var noto = PdfFont.FromFile(Path.Combine(fontFolder, "NotoSans-Regular.ttf"))
            .WithBold(Path.Combine(fontFolder, "NotoSans-Bold.ttf"))
            .WithItalic(Path.Combine(fontFolder, "NotoSans-Italic.ttf"))
            .WithBoldItalic(Path.Combine(fontFolder, "NotoSans-BoldItalic.ttf"));

        var primary = Color.FromHex("#184D32");
        var label = TextStyle.Default.Font(noto).FontSize(8).FontColor(Color.Gray);

        return PdfDocument.Create()
            .Size(PageSize.A4)
            .Margins(Unit.Mm(18))
            .DefaultTextStyle(s => s.Font(noto))
            .Metadata(m => m.Title("International price list").Author("Redwood Bank"))
            .Header(header => header
                .Logo(logoPath, maxWidth: 130, maxHeight: 44)
                .Content(c => c
                    .Text("Price list", s => s.FontSize(22).Bold().FontColor(primary).AlignRight())
                    .Text("Card terminals and accessories · 2027", s => s.Italic().AlignRight())))
            .Footer(footer => footer.PageNumber("Page {page} of {pages}", s => s.FontSize(8).FontColor(Color.Gray)))
            .Content(content => content
                .Columns(columns => columns
                    .Column(c => c
                        .Text("VALID FROM", label)
                        .Text("1 January 2027", s => s.Bold())
                        .Text("Until further notice"))
                    .Column(c => c
                        .Text("PRICES", label)
                        .Text("In local currency", s => s.Bold())
                        .Text("Including VAT"))
                    .Column(c => c
                        .Text("CONTACT", label)
                        .Text("Merchant services", s => s.Bold())
                        .Text("merchants@redwood.example")))
                .Spacing(20)
                .Table(Products, table => table
                    .Column("Product", p => p.Name, c => c.RelativeWidth(2))
                    .Column("Market", p => p.Market, c => c.Width(105))
                    .Column("Price", p => FormatPrice(p), c => c.Width(110).AlignRight())
                    .HeaderBackground(primary)
                    .HeaderStyle(s => s.Bold().FontColor(Color.White))
                    .StripedRows())
                .Spacing(16)
                .Text("Currency symbols such as € £ ¥ ₺ ₹ ₫ come from the embedded Noto Sans font; " +
                      "the fonts built into PDF readers do not have all of them.",
                    s => s.FontSize(9).Italic().FontColor(Color.DarkGray)));
    }

    private static string FormatPrice(Product product) =>
        product.Price.ToString("C", CultureInfo.GetCultureInfo(product.Culture));

    private sealed record Product(string Name, string Market, decimal Price, string Culture);

    private static readonly Product[] Products =
    [
        new("Card terminal, countertop", "Sweden", 2_495.00m, "sv-SE"),
        new("Card terminal, countertop", "Germany", 229.00m, "de-DE"),
        new("Card terminal, countertop", "United Kingdom", 199.00m, "en-GB"),
        new("Card terminal, portable", "Finland", 279.00m, "fi-FI"),
        new("Card terminal, portable", "Turkey", 9_499.00m, "tr-TR"),
        new("Card terminal, portable", "India", 18_999.00m, "en-IN"),
        new("Receipt printer", "Poland", 899.00m, "pl-PL"),
        new("Receipt printer", "Japan", 32_800m, "ja-JP"),
        new("Charging dock", "Vietnam", 1_290_000m, "vi-VN"),
        new("Charging dock", "Greece", 49.90m, "el-GR"),
    ];
}

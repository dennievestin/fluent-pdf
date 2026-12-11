# FluentPdf

**Create PDF documents in C# with a fluent API that reads like a description of the page.**

Invoices, bank statements, transaction reports and price lists, with tables that flow across pages, page numbers and your logo.

[![License: MIT](https://img.shields.io/badge/license-MIT-184D32.svg)](https://github.com/dennievestin/fluent-pdf/blob/main/LICENSE)
[![.NET 8 | 10](https://img.shields.io/badge/.NET-8.0%20%7C%2010.0-512BD4.svg)](https://dotnet.microsoft.com/)
[![Dependencies: none](https://img.shields.io/badge/dependencies-none-2E7D32.svg)](https://github.com/dennievestin/fluent-pdf)

[![A bank statement and an invoice created with FluentPdf](https://raw.githubusercontent.com/dennievestin/fluent-pdf/main/docs/images/hero.png)](https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/invoice.pdf)

The full guide, the examples and the source code are on [GitHub](https://github.com/dennievestin/fluent-pdf).

## Features

- **Fluent API.** Describe the document from top to bottom; no coordinates, no drawing code.
- **Tables that span pages.** Columns size themselves to their content, the header repeats on every page, rows never split in half, and summary rows close the table.
- **Invisible columns.** Place addresses, dates and totals side by side, spread evenly or with fixed widths.
- **Header and footer on every page,** with your logo in the top left corner and "Page 2 of 5" page numbers.
- **Any language your font covers.** The built-in fonts handle Western European text (å, ä, ö, é, ü, €). Embed a TrueType font for Greek, Cyrillic, Vietnamese, Korean and more; only the glyphs you use are stored.
- **PNG and JPEG images,** including transparent PNG logos.
- **No dependencies.** Pure .NET 8 and .NET 10. No native libraries, no `System.Drawing`, so it runs on Windows, Linux, macOS and in containers.
- **Free for everyone.** MIT licence, including commercial use.

## Quick start

```bash
dotnet add package FluentPdf --prerelease
```

```csharp
using FluentPdf;

var label = TextStyle.Default.FontSize(8).FontColor(Color.Gray);   // styles are reusable values

PdfDocument.Create()
    .Header(header => header
        .Logo("logo.png")                                          // top left, on every page
        .Content(c => c.Text("INVOICE", s => s.FontSize(20).Bold().AlignRight())))
    .Content(content => content
        .Columns(columns => columns                                // invisible columns
            .Column(c => c.Text("FROM", label).Text("Redwood Bank"))
            .Column(c => c.Text("BILL TO", label).Text("Northbridge Logistics")))
        .Table(order.Lines, table => table                         // continues across pages
            .Column("Item", line => line.Name)                     // columns fit their content
            .Column("Amount", line => line.Amount.ToString("N2"), c => c.AlignRight())
            .StripedRows()
            .SummaryRow("Total", order.Total.ToString("N2"))))
    .Footer(footer => footer.PageNumber("Page {page} of {pages}"))
    .Save("invoice.pdf");                                          // or .Save(stream) or .ToArray()
```

## Examples

Each example links to the PDF; the code that makes it is in [samples/FluentPdf.Samples](https://github.com/dennievestin/fluent-pdf/tree/main/samples/FluentPdf.Samples).

| Example | What it shows |
| --- | --- |
| [Invoice](https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/invoice.pdf) | Logo header, invisible address columns, a line-item table that continues on page 2 with its header repeated, and totals pushed to the right. |
| [International price list](https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/price-list.pdf) | An embedded TrueType font (Noto Sans) with regular, bold and italic faces, and prices in local currencies with symbols such as ₺, ₹ and ₫. |
| [Bank statement](https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/bank-statement.pdf) | A landscape statement with account details, eight columns, striped rows, a closing balance row and "Page 1 of 3". |
| [Transaction report](https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/transactions.pdf) | 180 transactions in a bordered grid table over nine pages, with a JPEG logo and the header repeated on every page. |

## Documentation

The [guide on GitHub](https://github.com/dennievestin/fluent-pdf#guide) covers the document settings, text styles, fonts, invisible columns, tables, the header and footer, and images. [ARCHITECTURE.md](https://github.com/dennievestin/fluent-pdf/blob/main/ARCHITECTURE.md) explains how layout and pagination work. Every public member also has XML documentation, so IntelliSense describes each method as you type.

## Limitations

This is a preview that focuses on a clean API and correct output.

- **Built-in fonts** cover Western European languages. Use an embedded TrueType font for other characters.
- **Embedded fonts** must be TrueType (`.ttf`). There is no kerning, ligatures or shaping, so right-to-left and shaped scripts such as Arabic and Hebrew do not display correctly.
- **Text formatting.** Each paragraph has a single style. No justified text or hyphenation.
- **Images.** Interlaced PNGs are not supported, and very large images are rejected.
- **Table cells** contain text only.

See the [full list of limitations](https://github.com/dennievestin/fluent-pdf#limitations).

## License

[MIT](https://github.com/dennievestin/fluent-pdf/blob/main/LICENSE). The font width tables are derived from Adobe's Core 14 AFM files; see [THIRD-PARTY-NOTICES.md](https://github.com/dennievestin/fluent-pdf/blob/main/THIRD-PARTY-NOTICES.md).

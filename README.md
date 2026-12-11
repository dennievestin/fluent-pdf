<div align="center">

# FluentPdf

**Create PDF documents in C# with a fluent API that reads like a description of the page.**

Invoices, bank statements, transaction reports and price lists, with tables that flow across pages, page numbers and your logo.

[![License: MIT](https://img.shields.io/badge/license-MIT-184D32.svg)](https://github.com/dennievestin/fluent-pdf/blob/main/LICENSE)
[![.NET 8 | 10](https://img.shields.io/badge/.NET-8.0%20%7C%2010.0-512BD4.svg)](https://dotnet.microsoft.com/)
[![Dependencies: none](https://img.shields.io/badge/dependencies-none-2E7D32.svg)](#features)

[Examples](#examples) · [Quick start](#quick-start) · [Guide](#guide) · [Limitations](#limitations) · [Architecture](https://github.com/dennievestin/fluent-pdf/blob/main/ARCHITECTURE.md)

<a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/invoice.pdf"><img src="https://raw.githubusercontent.com/dennievestin/fluent-pdf/main/docs/images/hero.png" alt="A bank statement and an invoice created with FluentPdf" width="820"></a>

</div>

## Features

- **Fluent API.** Describe the document from top to bottom; no coordinates, no drawing code.
- **Tables that span pages.** Columns size themselves to their content, the header repeats on every page, rows never split in half, and summary rows close the table.
- **Invisible columns.** Place addresses, dates and totals side by side, spread evenly or with fixed widths.
- **Header and footer on every page,** with your logo in the top left corner and "Page 2 of 5" page numbers.
- **Any language your font covers.** The built-in fonts handle Western European text (å, ä, ö, é, ü, €). Embed a TrueType font for Greek, Cyrillic, Vietnamese, Korean and more; only the glyphs you use are stored.
- **PNG and JPEG images,** including transparent PNG logos.
- **No dependencies.** Pure .NET 8 and .NET 10. No native libraries, no `System.Drawing`, so it runs on Windows, Linux, macOS and in containers.
- **Free for everyone.** MIT licence, including commercial use.

## Examples

Every example is in [`samples/FluentPdf.Samples`](https://github.com/dennievestin/fluent-pdf/blob/main/samples/FluentPdf.Samples). Click an image to open the PDF.

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/invoice.pdf"><img src="https://raw.githubusercontent.com/dennievestin/fluent-pdf/main/docs/images/invoice.png" alt="Invoice"></a>
      <h3><a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/invoice.pdf">Invoice</a></h3>
      Logo header, invisible address columns, a line-item table that continues on page 2 with its header repeated, and totals pushed to the right.
      <br><sub><a href="https://github.com/dennievestin/fluent-pdf/blob/main/samples/FluentPdf.Samples/InvoiceExample.cs">InvoiceExample.cs</a> · 2 pages</sub>
    </td>
    <td width="50%" valign="top">
      <a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/price-list.pdf"><img src="https://raw.githubusercontent.com/dennievestin/fluent-pdf/main/docs/images/price-list.png" alt="International price list"></a>
      <h3><a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/price-list.pdf">International price list</a></h3>
      Set in an embedded TrueType font (Noto Sans) with regular, bold and italic faces, with prices in eight local currencies, including symbols such as ₺, ₹ and ₫ that the built-in fonts lack.
      <br><sub><a href="https://github.com/dennievestin/fluent-pdf/blob/main/samples/FluentPdf.Samples/PriceListExample.cs">PriceListExample.cs</a> · 1 page</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/bank-statement.pdf"><img src="https://raw.githubusercontent.com/dennievestin/fluent-pdf/main/docs/images/bank-statement.png" alt="Bank statement"></a>
      <h3><a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/bank-statement.pdf">Bank statement</a></h3>
      A landscape statement with account details on the first page, eight columns, striped rows, a closing balance row and "Page 1 of 3".
      <br><sub><a href="https://github.com/dennievestin/fluent-pdf/blob/main/samples/FluentPdf.Samples/BankStatementExample.cs">BankStatementExample.cs</a> · 3 pages</sub>
    </td>
    <td width="50%" valign="top">
      <a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/transactions.pdf"><img src="https://raw.githubusercontent.com/dennievestin/fluent-pdf/main/docs/images/transactions.png" alt="Transaction report"></a>
      <h3><a href="https://github.com/dennievestin/fluent-pdf/blob/main/docs/examples/transactions.pdf">Transaction report</a></h3>
      180 transactions in a bordered grid table over nine pages, with a JPEG logo and the header repeated on every page.
      <br><sub><a href="https://github.com/dennievestin/fluent-pdf/blob/main/samples/FluentPdf.Samples/TransactionReportExample.cs">TransactionReportExample.cs</a> · 9 pages</sub>
    </td>
  </tr>
</table>

## Quick start

Add the package to your project (it is a preview, hence `--prerelease`):

```bash
dotnet add package FluentPdf --prerelease
```

Then describe your document:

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

To create all the example documents yourself:

```bash
dotnet run --project samples/FluentPdf.Samples
```

## Guide

### The document

`PdfDocument.Create()` starts a document. A new document is A4 with 15 mm margins and uses Helvetica at 10 pt. Chain the settings you need, then save:

```csharp
PdfDocument.Create()
    .Size(PageSize.A4.Landscape())          // A3, A4, A5, Letter, Legal, or new PageSize(w, h)
    .Margins(Unit.Mm(20))                   // also Margins(horizontal, vertical) and Margins(l, t, r, b)
    .DefaultTextStyle(s => s.Font(FontFamily.Times).FontSize(11))
    .Metadata(m => m.Title("Invoice 2026-0142").Author("Redwood Bank"))
    .Header(...)
    .Content(...)
    .Footer(...)
    .Save("file.pdf");                       // or .Save(stream), or .ToArray() for a web API
```

All sizes are in **points** (1/72 inch). `Unit.Mm()`, `Unit.Cm()` and `Unit.Inch()` convert from other units.

### Content

The content flows from top to bottom. Anything that does not fit on a page continues on the next one.

| Method | What it adds |
| --- | --- |
| `Text("...")` | A paragraph that wraps automatically. `\n` starts a new line. |
| `Text("...", s => s.Bold())` | A paragraph in an adjusted style. |
| `Spacing(12)` | Vertical white space. |
| `Line()` | A horizontal divider. |
| `Image("photo.jpg", width: 200)` | A PNG or JPEG image, scaled to fit while keeping its proportions. |
| `Columns(...)` | Invisible columns that place content side by side. Fixed widths must fit on the page. |
| `Table(...)` | A table that continues across pages. |
| `PageNumber("{page} / {pages}")` | The current page and the total number of pages. |
| `PageBreak()` | Starts a new page. Only in the main content, not in columns, the header or the footer. |

### Text styles

Styles are immutable. Each call returns a new style, so you can keep styles in fields and reuse them:

```csharp
var label = TextStyle.Default.FontSize(8).FontColor(Color.Gray);

content
    .Text("BILL TO", label)
    .Text("Northbridge Logistics Ltd", s => s.Bold())
    .Text("Total: 1 250,00 kr", s => s.FontSize(14).Bold().AlignRight().FontColor("#184D32"));
```

The style methods are `Font`, `FontSize`, `Bold`, `Italic`, `FontColor`, `AlignLeft`, `AlignCenter`, `AlignRight` and `LineHeight`.

### Fonts

Without any setup you can use the three fonts built into every PDF reader: `FontFamily.Helvetica` (the default), `FontFamily.Times` and `FontFamily.Courier`. They need no embedding, which keeps files small, but they only cover Western European languages (å, ä, ö, é, ü, ß, € and so on).

For any other text, or simply your own typeface, load a TrueType font (`.ttf`) and embed it:

```csharp
var noto = PdfFont.FromFile("NotoSans-Regular.ttf")
    .WithBold("NotoSans-Bold.ttf")             // optional: used by .Bold()
    .WithItalic("NotoSans-Italic.ttf")         // optional: used by .Italic()
    .WithBoldItalic("NotoSans-BoldItalic.ttf"); // optional: used by .Bold().Italic()

PdfDocument.Create()
    .DefaultTextStyle(s => s.Font(noto))       // all text, or per text with s => s.Font(noto)
    .Content(c => c
        .Text("Chào mừng!", s => s.Bold())
        .Text("Καλώς ήρθατε!"));
```

- Only the glyphs the document uses are embedded (subsetting), so a 430 KB font such as Noto Sans adds about 12–15 KB in the price list example.
- Text stays searchable and can be copied, because the PDF also stores which character each glyph shows.
- When a face is missing, the closest added face is used: without `WithBold`, bold text uses the regular face. Text is never made bold or slanted artificially.
- A character the font has no glyph for is drawn as the font's "missing glyph" box, so pick a font that covers your languages. [Noto Sans](https://notofonts.github.io/) is a good free choice.
- A style you pass ready-made, such as `content.Text("…", label)`, replaces the default style rather than adding to it. Build such styles from a style that already has the font, for example `TextStyle.Default.Font(noto).FontSize(8)`, or the text falls back to Helvetica.
- Load a font once and reuse it: a `PdfFont` is immutable and can be shared between documents and threads.
- `PdfFont.FromStream` and `PdfFont.FromBytes` load fonts from embedded resources or a database.
- The font must allow embedding. Fonts whose license forbids it are rejected with a clear message.

### Invisible columns

Columns place blocks of content next to each other without drawing any lines. By default they share the width equally:

```csharp
content.Columns(columns => columns
    .Column(c => c.Text("FROM", label).Text("Redwood Bank"))
    .Column(c => c.Text("BILL TO", label).Text("Customer Ltd."))
    .Column(c => c.Text("DATE", label).Text("2026-12-09")));
```

You can give a column a fixed width (`ColumnWidth.Fixed(200)`) or a relative share (`ColumnWidth.Relative(2)`). Change the gap between columns with `.Spacing(points)`. An empty column is an easy way to push content to the right:

```csharp
content.Columns(columns => columns
    .Column(_ => { })
    .Column(ColumnWidth.Fixed(200), c => c.Text("Total: 120.00", s => s.Bold().AlignRight())));
```

### Tables

**Typed tables** create one row per item, which suits invoice lines and transactions:

```csharp
content.Table(transactions, table => table
    .Column("Date", t => t.Date.ToString("yyyy-MM-dd"))
    .Column("Description", t => t.Description)
    .Column("Amount", t => t.Amount.ToString("N2"), c => c.AlignRight())
    .HeaderBackground(Color.LightGray)
    .StripedRows()
    .SummaryRow(null, "Total", total.ToString("N2")));
```

**Free-form tables** are built row by row:

```csharp
content.Table(table => table
    .Column("Item")
    .Column("Price", c => c.AlignRight())
    .Row("Coffee", "3.50")
    .Row("Cake", "4.00"));
```

Column widths:

- **Without a width setting, a column fits its content.** The table measures every cell once, including the header and summary rows, and keeps the widths on every page.
- When everything fits on one line, each column gets its widest text with 1.5 em between columns, and the space left over is shared in proportion so the table still fills the width.
- When it does not fit, long text wraps onto more lines within its row and the widths are chosen to make the table as short as possible. Short values such as dates and amounts keep one line, and a wrapping column never becomes narrower than 8 em unless the page forces it.
- When space is really short, the space between columns shrinks (to 0.8 em, then 0.5 em) before any word is broken, and words are only broken in a column whose longest word, such as a URL or an IBAN, cannot fit at all.
- `Width(points)` fixes a column's width, and fixed columns are placed first. `RelativeWidth(weight)` columns share what the content-sized columns leave. Give every column `RelativeWidth(1)` for equal widths regardless of content.

How tables split across pages:

- Rows are never split between pages, unless a single row is taller than a whole page.
- The header row is repeated on every page. Turn this off with `.RepeatHeader(false)`.
- A table never leaves only its header at the bottom of a page.

Table settings:

- `Borders(TableBorders.Horizontal | Grid | None, color, thickness)`
- `CellPadding(...)`
- `HeaderStyle(...)`
- `HeaderBackground(...)`
- `StripedRows(...)`
- `SummaryRow(...)`

Column settings:

- `AutoWidth()` (the default)
- `Width(points)`
- `RelativeWidth(weight)`
- `AlignLeft()`, `AlignCenter()` and `AlignRight()`

### Header, logo and footer

The header and footer repeat on every page. The logo goes in the top left corner, scaled to fit inside `maxWidth` × `maxHeight`. Header content is placed to the right of the logo:

```csharp
document
    .Header(header => header
        .Logo("logo.png", maxWidth: 130, maxHeight: 44)
        .Content(c => c.Text("INVOICE", s => s.FontSize(22).Bold().AlignRight()))
        .Spacing(16))                                    // space between the header and the content
    .Footer(footer => footer
        .Content(c => c.Line())
        .PageNumber("Page {page} of {pages}", s => s.FontSize(8)));
```

### Images

Images can be PNG (including transparency) or JPEG. Load an image once with `PdfImage.FromFile`, `FromStream` or `FromBytes` and reuse it. It is stored in the PDF only once, however many pages it appears on.

## Limitations

This is an MVP that focuses on a clean API and correct output.

- **Built-in fonts.** Helvetica, Times and Courier cover the WinAnsi character set (Western European languages). Other characters are shown as `?`; use an embedded font for them. The look-alike characters .NET uses when formatting numbers are converted automatically, for example the minus sign `−` in `sv-SE` and the narrow space in `fr-FR`.
- **Embedded fonts.** Only TrueType fonts (`.ttf` with TrueType outlines) are supported, not OpenType fonts with PostScript outlines (most `.otf` files) or font collections (`.ttc`). Text is drawn glyph by glyph: there is no kerning, no ligatures and no shaping, so scripts that need shaping or run right to left (such as Arabic, Hebrew and the Indic scripts) do not display correctly. Latin, Greek, Cyrillic, Vietnamese and Korean text works. Chinese and Japanese need a TrueType font that has the characters, and many such fonts ship as `.otf` or `.ttc` files, which are not supported yet. Lines break at spaces, and text without spaces is broken between any two characters. Colour emoji fonts are not supported.
- **Text formatting.** Each paragraph has a single style. There are no mixed styles within one paragraph, and no justified text or hyphenation.
- **Images.** Interlaced PNGs are not supported, so save them without interlacing. PNGs may be at most 20 000 pixels wide or high and 40 million pixels in all, and JPEGs must give their size in the header. Damaged or oversized images and fonts are rejected with an `InvalidDataException` or `NotSupportedException` instead of using unbounded memory or time.
- **Table cells** contain text only.

## Project layout

```
src/FluentPdf/
  PdfDocument.cs, PdfImage.cs,  Entry points
  PdfFont.cs
  Builders/                     The fluent API: content, columns, tables, header, footer
  Styling/                      TextStyle, Color, PageSize, ColumnWidth, Unit, ...
  Layout/                       Measuring, line wrapping and pagination
  Rendering/                    Drawing laid-out pages into PDF content streams
  Pdf/                          Low-level PDF file writing (objects, xref, encoding)
  Fonts/                        Standard font metrics, WinAnsi encoding, TrueType reading and subsetting
  Images/                       PNG decoding and JPEG reading
tests/FluentPdf.Tests/          xUnit tests
samples/FluentPdf.Samples/      Invoice, transaction report, bank statement and price list (embedded font) examples
docs/                           Example PDFs and README screenshots
tools/                          Font metric generator (produces StandardFontMetrics.g.cs)
```

See [ARCHITECTURE.md](https://github.com/dennievestin/fluent-pdf/blob/main/ARCHITECTURE.md) for how layout and pagination work.

## Contributing

Contributions are welcome. Build and test with:

```bash
dotnet build
dotnet test
```

The build treats warnings as errors, and every public member is documented. Keep it that way.

If your change affects how documents look, regenerate the example PDFs in `docs/examples`:

```bash
dotnet run --project samples/FluentPdf.Samples -- docs/examples
```

### Releasing

Releases are published to NuGet by the [Release workflow](https://github.com/dennievestin/fluent-pdf/blob/main/.github/workflows/release.yml). Set `<Version>` in `src/FluentPdf/FluentPdf.csproj`, commit, and push a tag with the same version:

```bash
git tag v0.1.0-preview.5
git push origin v0.1.0-preview.5
```

The workflow builds, runs the tests on .NET 8 and 10, checks the package, publishes it to nuget.org and creates a GitHub release. It stops if the tag and the version differ. Running the workflow by hand from the Actions tab does everything except publishing, so the package can be checked first.

## License

[MIT](https://github.com/dennievestin/fluent-pdf/blob/main/LICENSE). The font width tables are derived from Adobe's Core 14 AFM files, which may be used and distributed for any purpose provided Adobe's notice is kept. The samples include the Noto Sans fonts, which are licensed under the SIL Open Font License; they are not part of the library package. See [THIRD-PARTY-NOTICES.md](https://github.com/dennievestin/fluent-pdf/blob/main/THIRD-PARTY-NOTICES.md).

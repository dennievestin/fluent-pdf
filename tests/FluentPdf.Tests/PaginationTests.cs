using FluentPdf.Tests.Helpers;

namespace FluentPdf.Tests;

public class PaginationTests
{
    [Fact]
    public void Empty_document_has_one_page()
    {
        var pdf = new PdfInspector(PdfDocument.Create().ToArray());

        Assert.Equal(1, pdf.PageCount);
    }

    [Fact]
    public void Long_table_continues_on_new_pages_and_repeats_its_header()
    {
        var rows = Enumerable.Range(1, 150).Select(i => $"Row {i}").ToList();

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Table(rows, t => t
                .Column("Description", row => row)
                .Column("Amount", _ => "10.00", col => col.Width(60).AlignRight())))
            .ToArray());

        var pages = pdf.PageTexts();
        Assert.True(pages.Count > 1, "Expected the table to need more than one page.");
        Assert.All(pages, page => Assert.Equal("Description", page[0]));
    }

    [Fact]
    public void Table_rows_are_never_split_or_lost_between_pages()
    {
        var rows = Enumerable.Range(1, 150).Select(i => $"Row {i}").ToList();

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Table(rows, t => t.Column("Description", row => row)))
            .ToArray());

        var drawnRows = pdf.PageTexts().SelectMany(page => page).Where(text => text.StartsWith("Row ", StringComparison.Ordinal));
        Assert.Equal(rows, drawnRows);
    }

    [Fact]
    public void Multi_line_table_rows_stay_together_on_one_page()
    {
        var rows = Enumerable.Range(1, 120).ToList();

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Table(rows, t => t.Column("Text", i => $"First {i}\nSecond {i}")))
            .ToArray());

        var pages = pdf.PageTexts();
        Assert.True(pages.Count > 1);
        foreach (var i in rows)
        {
            var page = pages.Single(texts => texts.Contains($"First {i}"));
            Assert.Contains($"Second {i}", page);
        }
    }

    [Fact]
    public void Table_header_is_not_left_alone_at_the_bottom_of_a_page()
    {
        // On A4 with the default margins this leaves room for the header row, but not for a data row too.
        // The line makes the page visibly used; spacing alone would count as an empty page.
        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c
                .Spacing(719)
                .Line(1)
                .Table(t => t.Column("Header").Row("Data")))
            .ToArray());

        var pages = pdf.PageTexts();
        Assert.Equal(2, pages.Count);
        Assert.Empty(pages[0]);
        Assert.Equal(new[] { "Header", "Data" }, pages[1]);
    }

    [Fact]
    public void Footer_shows_page_number_and_total_pages()
    {
        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Text("First").PageBreak().Text("Second").PageBreak().Text("Third"))
            .Footer(f => f.PageNumber())
            .ToArray());

        var pages = pdf.PageTexts();
        Assert.Equal(3, pages.Count);
        Assert.Contains("Page 1 of 3", pages[0]);
        Assert.Contains("Page 3 of 3", pages[2]);
    }

    [Fact]
    public void Header_is_drawn_on_every_page()
    {
        var pdf = new PdfInspector(PdfDocument.Create()
            .Header(h => h.Content(c => c.Text("Redwood Bank")))
            .Content(c => c.Text("One").PageBreak().Text("Two"))
            .ToArray());

        Assert.All(pdf.PageTexts(), page => Assert.Equal("Redwood Bank", page[0]));
    }

    [Fact]
    public void Long_paragraph_continues_on_the_next_page()
    {
        var text = string.Join("\n", Enumerable.Range(1, 200).Select(i => $"Line {i}"));

        var pdf = new PdfInspector(PdfDocument.Create().Content(c => c.Text(text)).ToArray());

        var lines = pdf.PageTexts().SelectMany(page => page).ToList();
        Assert.True(pdf.PageCount > 1);
        Assert.Equal(200, lines.Count);
        Assert.Equal("Line 200", lines[^1]);
    }

    [Fact]
    public void Table_row_taller_than_a_page_is_split_instead_of_looping_forever()
    {
        var hugeCell = string.Join("\n", Enumerable.Range(1, 300).Select(i => $"Line {i}"));

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Table(t => t.Column("Text").Row(hugeCell).Row("After")))
            .ToArray());

        var texts = pdf.PageTexts().SelectMany(page => page).ToList();
        Assert.True(pdf.PageCount > 1);
        Assert.Contains("Line 300", texts);
        Assert.Equal("After", texts[^1]);
    }

    [Fact]
    public void Columns_place_content_side_by_side()
    {
        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Columns(cols => cols
                .Column(left => left.Text("Left"))
                .Column(right => right.Text("Right"))))
            .ToArray());

        var content = pdf.PageContents()[0];

        // Both texts are drawn on the same baseline (same y) but at different x positions.
        var positions = System.Text.RegularExpressions.Regex.Matches(content, @"(?<x>[\d.]+) (?<y>[\d.]+) Td")
            .Select(m => (X: m.Groups["x"].Value, Y: m.Groups["y"].Value))
            .ToList();
        Assert.Equal(2, positions.Count);
        Assert.Equal(positions[0].Y, positions[1].Y);
        Assert.NotEqual(positions[0].X, positions[1].X);
    }

    [Fact]
    public void Header_taller_than_half_a_page_gives_a_clear_error()
    {
        var document = PdfDocument.Create()
            .Header(h => h.Content(c => c.Spacing(500).Text("Too tall")));

        var error = Assert.Throws<InvalidOperationException>(() => document.ToArray());
        Assert.Contains("header", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("spacing")]
    [InlineData("empty text")]
    [InlineData("empty columns")]
    public void Invisible_content_at_the_top_does_not_leave_a_blank_first_page(string before)
    {
        // An image taller than the page: it is shrunk to fit on the first page instead of being moved on.
        var tallImage = PdfImage.FromBytes(PngBuilder.Create(1, 100, colorType: 0, bitDepth: 8,
            Enumerable.Range(0, 100).Select(_ => new byte[1]).ToArray()));

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c =>
            {
                _ = before switch
                {
                    "spacing" => c.Spacing(10),
                    "empty text" => c.Text(""),
                    _ => c.Columns(_ => { }),
                };
                c.Image(tallImage, width: 20);
            })
            .ToArray());

        Assert.Equal(1, pdf.PageCount);
    }

    [Fact]
    public void Spacing_above_an_image_that_needs_a_whole_page_does_not_leave_a_blank_page()
    {
        // 750 pt high: fits the 757 pt of an empty A4 page, but not below 10 pt of spacing.
        var image = PdfImage.FromBytes(PngBuilder.Create(1, 100, colorType: 0, bitDepth: 8,
            Enumerable.Range(0, 100).Select(_ => new byte[1]).ToArray()));

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Text("Cover").PageBreak().Spacing(10).Image(image, width: 7.5f))
            .ToArray());

        Assert.Equal(2, pdf.PageCount);
    }

    [Fact]
    public void Deliberate_empty_pages_are_kept()
    {
        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Text("First").PageBreak().PageBreak().Text("Third"))
            .ToArray());

        Assert.Equal(3, pdf.PageCount);
    }

    [Fact]
    public void Text_above_a_tall_image_still_moves_the_image_to_the_next_page()
    {
        var tallImage = PdfImage.FromBytes(PngBuilder.Create(1, 100, colorType: 0, bitDepth: 8,
            Enumerable.Range(0, 100).Select(_ => new byte[1]).ToArray()));

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Text("Introduction").Image(tallImage, width: 20))
            .ToArray());

        Assert.Equal(2, pdf.PageCount);
    }

    [Fact]
    public void Page_break_in_a_column_gives_a_clear_error()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PdfDocument.Create()
            .Content(c => c.Columns(cols => cols.Column(x => x.Text("A").PageBreak())))
            .ToArray());
        Assert.Contains("column", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Page_break_in_the_header_or_footer_gives_a_clear_error()
    {
        var header = Assert.Throws<InvalidOperationException>(() => PdfDocument.Create()
            .Header(h => h.Content(c => c.Text("H").PageBreak()))
            .ToArray());
        var footer = Assert.Throws<InvalidOperationException>(() => PdfDocument.Create()
            .Footer(f => f.Content(c => c.PageBreak()))
            .ToArray());

        Assert.Contains("PageBreak() cannot be used in the header", header.Message, StringComparison.Ordinal);
        Assert.Contains("PageBreak() cannot be used in the footer", footer.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Table_columns_wider_than_the_page_give_a_clear_error()
    {
        var error = Assert.Throws<InvalidOperationException>(() => PdfDocument.Create()
            .Content(c => c.Table(t => t
                .Column("A", o => o.Width(400))
                .Column("B", o => o.Width(400))
                .Row("x", "y")))
            .ToArray());
        Assert.Contains("do not fit", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Fixed_columns_wider_than_the_page_give_a_clear_error()
    {
        Assert.Throws<InvalidOperationException>(() => PdfDocument.Create()
            .Content(c => c.Columns(cols => cols
                .Column(ColumnWidth.Fixed(300), x => x.Text("A"))
                .Column(ColumnWidth.Fixed(300), x => x.Text("B"))))
            .ToArray());
    }

    [Fact]
    public void Fixed_columns_that_exactly_fill_the_width_are_allowed()
    {
        // A4 is 595.28 pt wide, so 50 pt margins leave 495.28 pt: exactly two columns of 247.64 pt.
        var pdf = new PdfInspector(PdfDocument.Create()
            .Margins(50)
            .Content(c => c.Columns(cols => cols
                .Spacing(0)
                .Column(ColumnWidth.Fixed(247.64f), x => x.Text("A"))
                .Column(ColumnWidth.Fixed(247.64f), x => x.Text("B"))))
            .ToArray());

        Assert.Equal(1, pdf.PageCount);
    }
}

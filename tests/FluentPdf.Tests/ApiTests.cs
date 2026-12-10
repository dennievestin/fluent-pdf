using FluentPdf.Layout;

namespace FluentPdf.Tests;

public class ApiTests
{
    [Fact]
    public void Text_styles_are_immutable()
    {
        var baseStyle = TextStyle.Default;

        var heading = baseStyle.FontSize(20).Bold();

        Assert.Equal(10, baseStyle.Size);
        Assert.False(baseStyle.IsBold);
        Assert.Equal(20, heading.Size);
        Assert.True(heading.IsBold);
    }

    [Theory]
    [InlineData("#1E3A8A", 0x1E, 0x3A, 0x8A)]
    [InlineData("1e3a8a", 0x1E, 0x3A, 0x8A)]
    [InlineData("#FFF", 255, 255, 255)]
    public void Colors_can_be_parsed_from_hex(string hex, byte r, byte g, byte b)
    {
        Assert.Equal(new Color(r, g, b), Color.FromHex(hex));
    }

    [Theory]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    public void Invalid_hex_colors_are_rejected(string hex)
    {
        Assert.Throws<FormatException>(() => Color.FromHex(hex));
    }

    [Fact]
    public void Fixed_columns_get_their_width_and_relative_columns_share_the_rest()
    {
        var columns = new[] { ColumnWidth.Fixed(100), ColumnWidth.Relative(1), ColumnWidth.Relative(3) };

        var (widths, offsets) = ColumnLayout.Arrange(columns, totalWidth: 520, spacing: 10);

        // 520 - 100 fixed - 2 × 10 spacing = 400 shared 1:3.
        Assert.Equal(new[] { 100f, 100f, 300f }, widths);
        Assert.Equal(new[] { 0f, 110f, 220f }, offsets);
    }

    [Fact]
    public void Table_row_with_more_cells_than_columns_is_rejected()
    {
        var document = PdfDocument.Create()
            .Content(c => c.Table(t => t.Column("Only one").Row("a", "b")));

        Assert.Throws<ArgumentException>(() => document.ToArray());
    }

    [Fact]
    public void Table_without_columns_is_rejected_with_a_helpful_message()
    {
        var document = PdfDocument.Create().Content(c => c.Table(_ => { }));

        var error = Assert.Throws<InvalidOperationException>(() => document.ToArray());
        Assert.Contains(".Column(", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Invalid_sizes_are_rejected_when_called()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ColumnWidth.Fixed(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextStyle.Default.FontSize(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfDocument.Create().Margins(-5));
    }

    [Fact]
    public void Millimeters_convert_to_points()
    {
        Assert.Equal(72f, Unit.Mm(25.4f), precision: 3);
        Assert.Equal(72f, Unit.Inch(1));
    }

    [Fact]
    public void Landscape_swaps_width_and_height()
    {
        var landscape = PageSize.A4.Landscape();

        Assert.Equal(PageSize.A4.Height, landscape.Width);
        Assert.Equal(PageSize.A4, landscape.Portrait());
    }
}

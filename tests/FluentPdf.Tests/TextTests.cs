using FluentPdf.Fonts;
using FluentPdf.Layout;
using FluentPdf.Pdf;

namespace FluentPdf.Tests;

public class TextTests
{
    private static readonly TextStyle Style = TextStyle.Default.FontSize(10);

    [Fact]
    public void Helvetica_widths_come_from_the_font_metrics()
    {
        // H=722, e=556, l=222, l=222, o=556 → 2278/1000 em at 10 pt.
        var width = StandardFont.Get(FontFamily.Helvetica, bold: false, italic: false).Metrics.MeasureWidth("Hello", 10);

        Assert.Equal(22.78f, width, precision: 3);
    }

    [Fact]
    public void Courier_is_monospaced_in_every_style()
    {
        foreach (var (bold, italic) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            var metrics = StandardFont.Get(FontFamily.Courier, bold, italic).Metrics;
            Assert.Equal(metrics.MeasureWidth("iiii", 10), metrics.MeasureWidth("WWWW", 10));
        }
    }

    [Fact]
    public void Short_text_stays_on_one_line()
    {
        Assert.Equal(new[] { "Hello world" }, TextWrapper.Wrap("Hello world", Style, 500));
    }

    [Fact]
    public void Text_wraps_at_spaces_and_no_line_is_too_wide()
    {
        const float maxWidth = 100;
        var text = "The quick brown fox jumps over the lazy dog and keeps on running far away";

        var lines = TextWrapper.Wrap(text, Style, maxWidth);

        var font = Style.ResolveFont();
        Assert.True(lines.Count > 1);
        Assert.All(lines, line => Assert.True(font.MeasureWidth(line, 10) <= maxWidth, $"'{line}' is too wide"));
        Assert.Equal(text, string.Join(" ", lines));
    }

    [Fact]
    public void Line_breaks_in_the_text_are_kept()
    {
        Assert.Equal(new[] { "One", string.Empty, "Two" }, TextWrapper.Wrap("One\r\n\nTwo", Style, 500));
    }

    [Fact]
    public void Word_wider_than_the_line_is_split()
    {
        var lines = TextWrapper.Wrap(new string('W', 50), Style, 50);

        Assert.True(lines.Count > 1);
        Assert.Equal(new string('W', 50), string.Concat(lines));
    }

    [Theory]
    [InlineData('A', (byte)'A')]
    [InlineData('å', 0xE5)]
    [InlineData('Ö', 0xD6)]
    [InlineData('€', 0x80)]
    [InlineData('–', 0x96)]
    [InlineData('漢', (byte)'?')]
    public void Characters_are_encoded_as_WinAnsi(char character, byte expected)
    {
        Assert.Equal(expected, WinAnsiEncoding.Encode(character));
    }

    [Theory]
    [InlineData("sv-SE")]
    [InlineData("fr-FR")]
    [InlineData("nb-NO")]
    public void Culture_formatted_amounts_keep_their_minus_sign_and_digit_grouping(string culture)
    {
        // .NET uses U+2212 (minus) and U+202F (narrow space) for some cultures; neither is in WinAnsi.
        var amount = (-1234567.5m).ToString("N2", System.Globalization.CultureInfo.GetCultureInfo(culture));

        var encoded = WinAnsiEncoding.Encode(amount);

        Assert.DoesNotContain(WinAnsiEncoding.ReplacementCharacter, encoded);
        Assert.Equal((byte)'-', encoded[0]);
    }

    [Fact]
    public void Japanese_currency_uses_the_yen_sign()
    {
        var price = 32800m.ToString("C", System.Globalization.CultureInfo.GetCultureInfo("ja-JP"));

        Assert.Equal(0xA5, WinAnsiEncoding.Encode(price)[0]);
    }

    [Fact]
    public void Literal_strings_escape_delimiters_and_non_ascii_bytes()
    {
        var literal = PdfFormat.LiteralString(WinAnsiEncoding.Encode(@"a(b)c\d €"));

        Assert.Equal(@"(a\(b\)c\\d \200)", literal);
    }

    [Theory]
    [InlineData(12f, "12")]
    [InlineData(12.5f, "12.5")]
    [InlineData(0.12345f, "0.123")]
    [InlineData(-0.0001f, "0")]
    public void Numbers_are_formatted_compactly(float value, string expected)
    {
        Assert.Equal(expected, PdfFormat.Number(value));
    }
}

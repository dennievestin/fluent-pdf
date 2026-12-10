using System.Globalization;
using System.Text.RegularExpressions;
using FluentPdf.Tests.Helpers;

namespace FluentPdf.Tests;

public class PdfStructureTests
{
    private static readonly DateTimeOffset FixedDate = new(2026, 12, 9, 10, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Output_has_pdf_header_and_end_of_file_marker()
    {
        var pdf = new PdfInspector(SimpleDocument().ToArray());

        Assert.StartsWith("%PDF-1.7\n", pdf.Text, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF\n", pdf.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Cross_reference_table_points_at_every_object()
    {
        var pdf = new PdfInspector(SimpleDocument().ToArray());

        var offsets = pdf.CrossReferenceOffsets();

        Assert.NotEmpty(offsets);
        for (var i = 0; i < offsets.Count; i++)
        {
            var objectHeader = $"{i + 1} 0 obj\n";
            Assert.Equal(objectHeader, pdf.Text.Substring((int)offsets[i], objectHeader.Length));
        }
    }

    [Fact]
    public void Startxref_points_at_the_cross_reference_table()
    {
        var pdf = new PdfInspector(SimpleDocument().ToArray());

        Assert.Equal("xref\n", pdf.Text.Substring(pdf.StartXref(), 5));
    }

    [Fact]
    public void Numbers_are_written_with_a_decimal_point_whatever_the_current_culture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            // Swedish uses a decimal comma, which would corrupt the PDF if it leaked into the output.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            var pdf = new PdfInspector(SimpleDocument().ToArray());

            var content = string.Join("\n", pdf.PageContents());
            Assert.Matches(new Regex(@"\d\.\d"), content);
            Assert.DoesNotMatch(new Regex(@"\d,\d"), content);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Same_input_produces_identical_bytes()
    {
        Assert.Equal(SimpleDocument().ToArray(), SimpleDocument().ToArray());
    }

    [Fact]
    public void Metadata_is_written_to_the_info_dictionary()
    {
        var pdf = new PdfInspector(SimpleDocument().ToArray());

        // Text strings are UTF-16BE hex; "Test" = 0054 0065 0073 0074.
        Assert.Contains("/Title <FEFF0054006500730074>", pdf.Text, StringComparison.Ordinal);
        Assert.Contains("/CreationDate (D:20261209100000+01'00')", pdf.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_to_stream_leaves_the_stream_open()
    {
        using var stream = new MemoryStream();

        SimpleDocument().Save(stream);

        Assert.True(stream.CanWrite);
        Assert.True(stream.Length > 0);
    }

    [Fact]
    public void Failed_save_leaves_an_existing_file_untouched()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fluentpdf-{Guid.NewGuid():N}.pdf");
        File.WriteAllText(path, "previous version");
        try
        {
            var broken = PdfDocument.Create().Content(c => c.Table(t => t.Column("One").Row("a", "too many")));

            Assert.Throws<ArgumentException>(() => broken.Save(path));
            Assert.Equal("previous version", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static PdfDocument SimpleDocument() =>
        PdfDocument.Create()
            .Metadata(m => m.Title("Test").CreationDate(FixedDate))
            .Margins(33.3f)
            .Content(c => c.Text("Hello world", s => s.FontSize(10.5f)));
}

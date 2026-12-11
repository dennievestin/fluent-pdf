using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using FluentPdf.Layout;
using FluentPdf.Tests.Helpers;

namespace FluentPdf.Tests;

/// <summary>
/// Automatic column widths. The quality checks lay tables out with <see cref="TableSizing"/> and then wrap
/// every cell with <see cref="TextWrapper.Wrap"/> at its final width, so they test what will be drawn.
/// </summary>
public partial class AutoWidthTests
{
    private const float Padding = 4f;
    private const float FontSize = 10f;
    private const float Tolerance = 0.05f;
    private static readonly TextStyle Body = TextStyle.Default.FontSize(FontSize);
    private static readonly TextStyle Bold = Body.Bold();
    private static readonly float TargetGutter = TableSizing.GutterEm * FontSize;
    private static readonly float RelaxedGutter = Math.Max(2 * Padding, TableSizing.RelaxedGutterEm * FontSize);
    private static readonly float TightGutter = TableSizing.TightGutterEm * FontSize;

    // ---- Counting lines --------------------------------------------------------------------------------------

    [Fact]
    public void Counting_lines_gives_exactly_what_wrapping_produces()
    {
        var random = new Random(1);
        for (var n = 0; n < 2000; n++)
        {
            var text = RandomText(random, random.Next(0, 4));
            var width = 5f + (float)random.NextDouble() * 300f;
            var wrapped = TextWrapper.Wrap(text, Body, width);

            var (lines, broken) = TextWrapper.CountLines(TextWrapper.Prepare(text, Body), width);

            Assert.Equal(wrapped.Count, lines);
            Assert.Equal(Words(text).Count(word => Body.ResolveFont().MeasureWidth(word, FontSize) > width), broken);
        }
    }

    [Fact]
    public void Text_given_its_measured_widest_line_stays_on_one_line()
    {
        foreach (var text in new[] { "Sparkonto 9741-308 552 931-0", "Avgift Nov OCR 4022187311", "a b c d e f g h i j k l m n o p" })
        {
            var measured = TextWrapper.Prepare(text, Body);
            Assert.Single(TextWrapper.Wrap(text, Body, measured.Max));
        }
    }

    // ---- Properties over random tables ---------------------------------------------------------------------

    /// <summary>
    /// The random tables to check: 300 by default, or as many as the AUTOWIDTH_SEEDS environment variable
    /// says (the auto-width report runs 3000).
    /// </summary>
    public static TheoryData<int> Seeds() => new(Enumerable.Range(1,
        int.TryParse(Environment.GetEnvironmentVariable("AUTOWIDTH_SEEDS"), CultureInfo.InvariantCulture, out var count) ? count : 300));

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Random_tables_meet_every_guarantee(int seed)
    {
        var random = new Random(seed);
        var table = RandomTable(random);
        var width = 120f + (float)random.NextDouble() * 700f;
        var placements = Arrange(table, width);
        var layout = Wrap(table, placements);

        // The cells fill the width exactly and follow each other without gaps or overlaps.
        Assert.Equal(width, placements.Sum(p => p.CellWidth), Tolerance);
        for (var i = 1; i < placements.Length; i++)
        {
            Assert.Equal(placements[i - 1].CellOffset + placements[i - 1].CellWidth, placements[i].CellOffset, Tolerance);
        }

        // Text boxes stay inside their cells, and neighbouring text never comes closer than the tight gutter.
        foreach (var p in placements)
        {
            Assert.True(p.TextInset >= Math.Min(Padding, TightGutter / 2) - Tolerance);
            Assert.True(p.TextInset + p.TextWidth <= p.CellWidth + Tolerance);
        }

        foreach (var gutter in Gutters(placements))
        {
            Assert.True(gutter >= TightGutter - Tolerance, $"Gutter {gutter:0.##} pt is narrower than the tight gutter.");
        }

        var wordsFit = table.LongestWords.Sum() + (table.Columns - 1) * TightGutter + 2 * Padding <= width;
        if (wordsFit)
        {
            Assert.Equal(0, layout.BrokenWords);
        }

        var allFit = table.WidestLines.Sum() + (table.Columns - 1) * TargetGutter + 2 * Padding <= width;
        if (allFit)
        {
            Assert.Equal(0, layout.WrappedCells);
            Assert.All(Gutters(placements), gutter => Assert.True(gutter >= TargetGutter - Tolerance));
        }

        var relaxedFits = table.Comfortable.Sum() + (table.Columns - 1) * RelaxedGutter + 2 * Padding <= width;
        if (relaxedFits)
        {
            Assert.All(Gutters(placements), gutter => Assert.True(gutter >= RelaxedGutter - Tolerance));
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Words_only_break_in_columns_whose_longest_word_cannot_fit(int seed)
    {
        var random = new Random(seed);
        var table = RandomTable(random);
        var placements = Arrange(table, 120f + (float)random.NextDouble() * 500f);

        // A column breaks words only if it is narrower than its longest word, and only then if every
        // column with a shorter longest word kept all of its words.
        for (var c = 0; c < table.Columns; c++)
        {
            if (placements[c].TextWidth + Tolerance >= table.LongestWords[c])
            {
                continue;
            }

            for (var other = 0; other < table.Columns; other++)
            {
                if (table.LongestWords[other] <= placements[c].TextWidth)
                {
                    Assert.True(placements[other].TextWidth + Tolerance >= table.LongestWords[other],
                        $"Column {other} breaks words although they are shorter than what column {c} keeps.");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Columns_whose_values_are_single_words_never_wrap_while_the_words_fit(int seed)
    {
        var random = new Random(seed);
        var table = RandomTable(random);
        var width = 120f + (float)random.NextDouble() * 700f;
        if (table.LongestWords.Sum() + (table.Columns - 1) * TightGutter + 2 * Padding > width)
        {
            return;
        }

        var placements = Arrange(table, width);
        for (var c = 0; c < table.Columns; c++)
        {
            if (table.Data.All(row => !row[c].Contains(' ', StringComparison.Ordinal) && !row[c].Contains('\n', StringComparison.Ordinal)))
            {
                foreach (var row in table.Data.Where(row => row[c].Length > 0))
                {
                    Assert.Single(TextWrapper.Wrap(row[c], Body, placements[c].TextWidth));
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Wider_tables_are_never_taller(int seed)
    {
        var random = new Random(seed);
        var table = RandomTable(random);
        var width = 150f + (float)random.NextDouble() * 500f;

        var narrow = Wrap(table, Arrange(table, width));
        foreach (var factor in new[] { 1.005f, 1.03f, 1.25f })
        {
            var wide = Wrap(table, Arrange(table, width * factor));

            Assert.True(wide.Height <= narrow.Height + Tolerance, $"{wide.Height} pt at {factor}× the width, {narrow.Height} pt at the narrower.");
            Assert.True(wide.BrokenWords <= narrow.BrokenWords);
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Adding_a_short_row_does_not_move_the_columns(int seed)
    {
        var random = new Random(seed);
        var table = RandomTable(random);
        var width = 120f + (float)random.NextDouble() * 700f;

        // One character in each column that has content: never wider than what is there, never wraps.
        var shortRow = Enumerable.Range(0, table.Columns)
            .Select(c => table.WidestLines[c] >= Body.ResolveFont().MeasureWidth("1", FontSize) ? "1" : "")
            .ToArray();
        var withRow = table with { Data = [.. table.Data, shortRow] };

        Assert.Equal(Arrange(table, width), Arrange(withRow, width));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Arranging_is_deterministic(int seed)
    {
        var table = RandomTable(new Random(seed));

        Assert.Equal(Arrange(table, 400), Arrange(table, 400));
    }

    // ---- Specific situations ---------------------------------------------------------------------------------

    [Fact]
    public void Everything_that_fits_stays_on_one_line_with_full_gutters_and_fills_the_width()
    {
        var table = Table(["Date", "Receiver", "Amount"], ["2026-12-10", "ICA Supermarket", "-342.50"], ["2026-12-10", "Vattenfall AB", "-890.00"]);

        var placements = Arrange(table, 500);

        Assert.Equal(0, Wrap(table, placements).WrappedCells);
        Assert.All(Gutters(placements), gutter => Assert.True(gutter >= TargetGutter));
        Assert.Equal(500, placements.Sum(p => p.CellWidth), Tolerance);
    }

    [Fact]
    public void Long_text_wraps_while_short_columns_keep_one_line()
    {
        var description = string.Join(' ', Enumerable.Repeat("a long description that has to wrap", 8));
        var table = Table(["Date", "Description", "Amount"], ["2026-12-10", description, "-28,500.00"]);

        var placements = Arrange(table, 300);

        Assert.Single(TextWrapper.Wrap("2026-12-10", Body, placements[0].TextWidth));
        Assert.Single(TextWrapper.Wrap("-28,500.00", Body, placements[2].TextWidth));
        Assert.True(TextWrapper.Wrap(description, Body, placements[1].TextWidth).Count > 1);
        Assert.All(Gutters(placements), gutter => Assert.True(gutter >= TargetGutter - Tolerance));
    }

    [Fact]
    public void A_wrapping_column_keeps_a_comfortable_width_when_the_page_allows()
    {
        var text = string.Join(' ', Enumerable.Repeat("words", 60));
        var table = Table(["Code", "Text", "Other text"], ["A-1", text, text]);

        var placements = Arrange(table, 400);

        var comfort = TableSizing.ComfortEm * FontSize;
        Assert.True(placements[1].TextWidth >= comfort - Tolerance);
        Assert.True(placements[2].TextWidth >= comfort - Tolerance);
    }

    [Fact]
    public void Two_long_text_columns_share_the_space_rather_than_one_becoming_a_sliver()
    {
        var text = string.Join(' ', Enumerable.Repeat("lorem ipsum dolor", 30));
        var table = Table(["Left", "Right"], [text, text]);

        var placements = Arrange(table, 400);

        Assert.Equal(placements[0].TextWidth, placements[1].TextWidth, 8f);
    }

    [Fact]
    public void An_unbreakable_token_breaks_only_in_its_own_column()
    {
        var url = "https://pay.example.com/invoices/2026/12/INV-0001842?token=8f3c2a9b0d7e6f5a4b3c2d1e";
        var table = Table(["Customer", "Payment link", "Amount"], ["Birchwood Consulting", url, "12,400.00"]);

        var placements = Arrange(table, 300);

        Assert.True(TextWrapper.Wrap(url, Body, placements[1].TextWidth).Count > 1);
        Assert.All(new[] { 0, 2 }, c => Assert.True(placements[c].TextWidth + Tolerance >= table.LongestWords[c]));
        Assert.All(Gutters(placements), gutter => Assert.True(gutter >= RelaxedGutter - Tolerance));
    }

    [Fact]
    public void A_long_header_over_short_numbers_wraps_at_spaces()
    {
        var table = Table(["Month", "Accumulated interest year to date"], ["January", "120.50"], ["February", "133.60"]);

        var placements = Arrange(table, 160);

        Assert.True(TextWrapper.Wrap("Accumulated interest year to date", Bold, placements[1].TextWidth).Count > 1);
        Assert.Equal(0, Wrap(table, placements).BrokenWords);
    }

    [Fact]
    public void Explicit_line_breaks_size_a_column_by_its_longest_line()
    {
        var table = Table(["Name", "Address"], ["Northbridge", "5 Harbour Street\n411 10 Gothenburg\nSweden"]);

        var placements = Arrange(table, 1000);

        Assert.Equal(3, TextWrapper.Wrap("5 Harbour Street\n411 10 Gothenburg\nSweden", Body, placements[1].TextWidth).Count);
    }

    [Fact]
    public void Columns_with_nothing_in_them_do_not_break_the_layout()
    {
        var table = Table(["", "", ""], ["", "", ""]);

        var placements = Arrange(table, 300);

        Assert.Equal(300, placements.Sum(p => p.CellWidth), Tolerance);
        Assert.All(placements, p => Assert.True(p.TextWidth >= 1));
    }

    [Fact]
    public void Fixed_columns_keep_their_width_and_relative_columns_keep_their_longest_word()
    {
        var notes = string.Join(' ', Enumerable.Repeat("note", 40));
        ColumnWidth[] columns = [ColumnWidth.Fixed(24), ColumnWidth.Relative(5), ColumnWidth.Auto, ColumnWidth.Relative(1)];
        var table = Table(["#", "Description", "Category", "Notes"], ["1", notes, "Security", "Unconditionally"]) with { Widths = columns };

        var placements = Arrange(table, 360);

        Assert.Equal(24, placements[0].CellWidth, Tolerance);
        Assert.True(placements[3].TextWidth + Tolerance >= table.LongestWords[3]);
        Assert.Equal(360, placements.Sum(p => p.CellWidth), Tolerance);
    }

    [Fact]
    public void Relative_columns_share_the_space_left_over_by_weight()
    {
        ColumnWidth[] columns = [ColumnWidth.Auto, ColumnWidth.Relative(1), ColumnWidth.Relative(3)];
        var table = Table(["Code", "A", "B"], ["X-1", "a", "b"]) with { Widths = columns };

        var placements = Arrange(table, 600);

        Assert.Equal(3, placements[2].TextWidth / placements[1].TextWidth, 0.01f);
    }

    [Fact]
    public void Tables_without_auto_columns_are_placed_exactly_as_before()
    {
        ColumnWidth[] columns = [ColumnWidth.Fixed(50), ColumnWidth.Relative(), ColumnWidth.Relative(2)];
        var table = Table(["A", "B", "C"], ["1", "2", "3"]) with { Widths = columns };

        var placements = Arrange(table, 350);
        var (widths, offsets) = ColumnLayout.Arrange(columns, 350, spacing: 0);

        Assert.Equal(widths, placements.Select(p => p.CellWidth));
        Assert.Equal(offsets, placements.Select(p => p.CellOffset));
        Assert.All(placements, p => Assert.Equal(Padding, p.TextInset));
        Assert.Equal(widths.Select(w => Math.Max(1f, w - 2 * Padding)), placements.Select(p => p.TextWidth));
    }

    [Fact]
    public void Fixed_columns_wider_than_the_page_still_give_the_clear_error()
    {
        ColumnWidth[] columns = [ColumnWidth.Fixed(300), ColumnWidth.Auto];
        var table = Table(["A", "B"], ["1", "2"]) with { Widths = columns };

        var error = Assert.Throws<InvalidOperationException>(() => Arrange(table, 200));
        Assert.Contains("do not fit", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Large_tables_are_sized_quickly()
    {
        var random = new Random(5);
        var rows = Enumerable.Range(0, 5000)
            .Select(_ => new[] { "2026-12-10", RandomWords(random, 1, 4), RandomWords(random, 2, 12), RandomWords(random, 1, 3), "-1,234.50", "42,267.50" })
            .ToArray();
        var table = Table(["Date", "Receiver", "Description", "Reference", "Amount", "Balance"], rows);

        var watch = Stopwatch.StartNew();
        Arrange(table, 515);
        watch.Stop();

        Assert.True(watch.ElapsedMilliseconds < 3000, $"Sizing took {watch.ElapsedMilliseconds} ms.");
    }

    // ---- Whole documents ---------------------------------------------------------------------------------------

    [Fact]
    public void Columns_without_widths_keep_short_values_on_one_line_and_wrap_long_text()
    {
        var longText = string.Join(' ', Enumerable.Repeat("a long description that needs to wrap", 6));

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Table(t => t
                .Column("Date").Column("Description").Column("Amount", col => col.AlignRight())
                .Row("2026-12-10", longText, "-28,500.00")))
            .ToArray());

        var texts = pdf.PageTexts()[0];
        Assert.Contains("2026-12-10", texts);
        Assert.Contains("-28,500.00", texts);
        Assert.True(texts.Count(text => text.Contains("description", StringComparison.Ordinal)) > 1,
            "Expected the long description to wrap over several lines.");
    }

    [Fact]
    public void Auto_columns_have_the_same_width_on_every_page()
    {
        // The widest description comes last, on the last page: it must size the column on page 1 too.
        var rows = Enumerable.Range(1, 3000).Select(i => i == 150 ? "A much, much longer description at the very end" : $"Row {i}").ToList();

        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Table(rows, t => t.Column("Description", r => r).Column("Second", _ => "x")))
            .ToArray());

        var positions = pdf.PageContents().Select(content => HeaderX(content, "Second")).ToList();
        Assert.True(positions.Count > 1, "Expected the table to need more than one page.");
        Assert.All(positions, x => Assert.Equal(positions[0], x));
    }

    [Fact]
    public void Relative_width_1_on_every_column_still_shares_the_width_equally()
    {
        float SecondColumnX(Action<TableColumnOptions> width) => HeaderX(new PdfInspector(PdfDocument.Create()
                .Content(c => c.Table(t => t.Column("A short one", width).Column("Second", width).Row("1", "2")))
                .ToArray()).PageContents()[0], "Second");

        var equal = SecondColumnX(col => col.RelativeWidth(1));
        var auto = SecondColumnX(col => col.AutoWidth());

        var pageContentWidth = PageSize.A4.Width - 2 * Unit.Mm(15);
        Assert.Equal(Unit.Mm(15) + pageContentWidth / 2 + 4, equal, 0.1f);   // half way, plus cell padding
        Assert.NotEqual(equal, auto);
    }

    [Fact]
    public void Grid_borders_follow_the_cells_of_auto_sized_columns()
    {
        var pdf = new PdfInspector(PdfDocument.Create()
            .Content(c => c.Table(t => t.Column("Code").Column("Name").Borders(TableBorders.Grid).Row("A-1", "Northbridge Logistics")))
            .ToArray());

        Assert.Contains(" re S", pdf.PageContents()[0], StringComparison.Ordinal);
    }

    // ---- Helpers -----------------------------------------------------------------------------------------------

    private sealed record TestTable(string[] Header, string[][] Data, ColumnWidth[] Widths)
    {
        public int Columns => Header.Length;

        private IEnumerable<(string Text, TextStyle Style)> Cells(int column) =>
            Data.Select(row => (row[column], Body)).Prepend((Header[column], Bold));

        public float[] LongestWords => Enumerable.Range(0, Columns).Select(c => Cells(c).Max(cell => TextWrapper.Prepare(cell.Text, cell.Style).Min)).ToArray();

        public float[] WidestLines => Enumerable.Range(0, Columns).Select(c => Cells(c).Max(cell => TextWrapper.Prepare(cell.Text, cell.Style).Max)).ToArray();

        public float[] Comfortable => Enumerable.Range(0, Columns)
            .Select(c => Math.Min(WidestLines[c], Math.Max(LongestWords[c], TableSizing.ComfortEm * FontSize)))
            .ToArray();
    }

    private sealed record WrapResult(float Height, int WrappedCells, int BrokenWords);

    private static TestTable Table(string[] header, params string[][] rows) =>
        new(header, rows, Enumerable.Repeat(ColumnWidth.Auto, header.Length).ToArray());

    private static ColumnPlacement[] Arrange(TestTable table, float width)
    {
        static IBlock Cell(string text, TextStyle style) => text.Length == 0 ? EmptyBlock.Instance : new TextBlock(text, style);

        var header = new TableRow(table.Header.Select(h => Cell(h, Bold)).ToArray(), null, IsHeader: true);
        var rows = table.Data.Select(row => new TableRow(row.Select(text => Cell(text, Body)).ToArray(), null)).ToList();
        var options = new TableOptions(TableBorders.Horizontal, Color.LightGray, 0.5f, Padding, Padding, true, FontSize);
        return new TableSizing(table.Widths, header, rows, options).Arrange(width);
    }

    /// <summary>Wraps every cell at its final width, as the table will draw it.</summary>
    private static WrapResult Wrap(TestTable table, ColumnPlacement[] placements)
    {
        var height = 0f;
        var wrapped = 0;
        var broken = 0;
        foreach (var (row, style) in table.Data.Select(r => (r, Body)).Prepend((table.Header, Bold)))
        {
            var rowLines = 1;
            for (var c = 0; c < row.Length; c++)
            {
                var lines = TextWrapper.Wrap(row[c], style, placements[c].TextWidth);
                var written = row[c].ReplaceLineEndings("\n").Split('\n').Length;
                rowLines = Math.Max(rowLines, lines.Count);
                if (lines.Count > written)
                {
                    wrapped++;
                }

                var words = Words(row[c]).ToHashSet();
                broken += lines.SelectMany(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Count(token => !words.Contains(token));
            }

            height += rowLines * style.LineHeightInPoints;
        }

        return new WrapResult(height, wrapped, broken);
    }

    /// <summary>The space between the text boxes of neighbouring columns.</summary>
    private static IEnumerable<float> Gutters(ColumnPlacement[] p) => Enumerable.Range(1, Math.Max(0, p.Length - 1))
        .Select(i => p[i].CellOffset + p[i].TextInset - (p[i - 1].CellOffset + p[i - 1].TextInset + p[i - 1].TextWidth));

    private static IEnumerable<string> Words(string text) =>
        text.ReplaceLineEndings("\n").Split('\n').SelectMany(p => p.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static readonly string[] Vocabulary =
    [
        "a", "of", "the", "ICA", "card", "Kortköp", "payment", "Supermarket", "Vattenfall", "insurance", "monthly",
        "Hemförsäkring", "OCR", "4022187311", "Gothenburg", "refund", "transfer", "Arbetsgivaren", "subscription",
        "Donaudampfschifffahrtsgesellschaft", "consulting", "travel", "hotel", "invoice", "2026-12-10", "-1,234.50",
    ];

    private static string RandomWords(Random random, int min, int max) =>
        string.Join(' ', Enumerable.Range(0, random.Next(min, max + 1)).Select(_ => Vocabulary[random.Next(Vocabulary.Length)]));

    private static string RandomText(Random random, int paragraphs) => paragraphs == 0
        ? RandomWords(random, 0, 12)
        : string.Join('\n', Enumerable.Range(0, paragraphs).Select(_ => RandomWords(random, 0, 10)));

    /// <summary>A table with a random mix of column kinds: dates, amounts, short labels, long text, tokens, empties.</summary>
    private static TestTable RandomTable(Random random)
    {
        var columns = random.Next(1, 10);
        var rows = random.Next(1, 30);
        var kinds = Enumerable.Range(0, columns).Select(_ => random.Next(7)).ToArray();
        string Value(int kind) => kind switch
        {
            0 => "2026-12-" + random.Next(10, 31).ToString(CultureInfo.InvariantCulture),
            1 => (random.NextDouble() * 50_000 - 25_000).ToString("N2", CultureInfo.InvariantCulture),
            2 => RandomWords(random, 1, 3),
            3 => RandomWords(random, 4, 30),
            4 => random.Next(4) == 0 ? "https://example.com/" + new string('x', random.Next(10, 60)) : RandomWords(random, 1, 2),
            5 => random.Next(3) == 0 ? RandomWords(random, 1, 2) : "",
            _ => RandomText(random, random.Next(1, 4)),
        };

        var header = Enumerable.Range(0, columns).Select(_ => RandomWords(random, 0, 4)).ToArray();
        var data = Enumerable.Range(0, rows).Select(_ => kinds.Select(Value).ToArray()).ToArray();
        return new TestTable(header, data, Enumerable.Repeat(ColumnWidth.Auto, columns).ToArray());
    }

    /// <summary>The x coordinate at which a header text is drawn.</summary>
    private static float HeaderX(string content, string text)
    {
        var match = TextPositionPattern().Matches(content).First(m => m.Groups["text"].Value == text);
        return float.Parse(match.Groups["x"].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"(?<x>-?[\d.]+) -?[\d.]+ Td \((?<text>[^)]*)\) Tj")]
    private static partial Regex TextPositionPattern();
}

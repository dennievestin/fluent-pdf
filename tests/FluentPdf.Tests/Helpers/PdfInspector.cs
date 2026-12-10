using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace FluentPdf.Tests.Helpers;

/// <summary>
/// Reads back just enough of a generated PDF to make assertions: the page count, the cross-reference
/// table and the text drawn on each page.
/// </summary>
internal sealed partial class PdfInspector
{
    private readonly byte[] _bytes;

    public PdfInspector(byte[] bytes)
    {
        _bytes = bytes;
        Text = Encoding.Latin1.GetString(bytes);
    }

    /// <summary>The whole file as Latin-1 text (one char per byte, so indexes equal byte offsets).</summary>
    public string Text { get; }

    public int PageCount => PageObjectPattern().Count(Text);

    /// <summary>The decompressed content stream of each page, in page order.</summary>
    public IReadOnlyList<string> PageContents()
    {
        // The renderer writes each page's content stream right before the page object; other
        // compressed streams (such as ToUnicode maps) are followed by something else.
        return ContentStreamPattern().Matches(Text)
            .Select(match =>
            {
                var length = int.Parse(match.Groups["length"].Value, System.Globalization.CultureInfo.InvariantCulture);
                var start = match.Index + match.Length;
                var followedByPage = PageAfterStreamPattern().IsMatch(Text.AsSpan(start + length));
                return followedByPage ? Inflate(_bytes.AsSpan(start, length).ToArray()) : null;
            })
            .OfType<string>()
            .ToList();
    }

    /// <summary>The decompressed font files (FontFile2 streams) embedded in the document.</summary>
    public IReadOnlyList<byte[]> FontFiles() => FontFilePattern().Matches(Text)
        .Select(match =>
        {
            var length = int.Parse(match.Groups["length"].Value, System.Globalization.CultureInfo.InvariantCulture);
            return InflateBytes(_bytes.AsSpan(match.Index + match.Length, length).ToArray());
        })
        .ToList();

    /// <summary>The decompressed streams that contain a CMap, such as ToUnicode maps.</summary>
    public IReadOnlyList<string> CMaps() => ContentStreamPattern().Matches(Text)
        .Select(match =>
        {
            var length = int.Parse(match.Groups["length"].Value, System.Globalization.CultureInfo.InvariantCulture);
            return Inflate(_bytes.AsSpan(match.Index + match.Length, length).ToArray());
        })
        .Where(content => content.Contains("begincmap", StringComparison.Ordinal))
        .ToList();

    /// <summary>The strings drawn on each page, in drawing order.</summary>
    public IReadOnlyList<IReadOnlyList<string>> PageTexts() =>
        PageContents().Select(content => (IReadOnlyList<string>)TextOperatorPattern().Matches(content)
                .Select(match => Unescape(match.Groups["text"].Value))
                .ToList())
            .ToList();

    /// <summary>Byte offsets of objects 1..n as listed in the cross-reference table.</summary>
    public IReadOnlyList<long> CrossReferenceOffsets()
    {
        var start = StartXref();
        var table = Text[start..];
        return XrefEntryPattern().Matches(table)
            .Skip(1) // Entry 0 is the free-list head.
            .Select(match => long.Parse(match.Groups["offset"].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
    }

    public int StartXref()
    {
        var match = StartXrefPattern().Match(Text);
        return int.Parse(match.Groups["offset"].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] InflateBytes(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    private static string Inflate(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(zlib, Encoding.Latin1);
        return reader.ReadToEnd();
    }

    private static string Unescape(string literal) =>
        EscapePattern().Replace(literal, match =>
        {
            var escaped = match.Groups[1].Value;
            return escaped.Length == 3 && escaped.All(char.IsDigit)
                ? ((char)Convert.ToInt32(escaped, 8)).ToString()
                : escaped;
        });

    [GeneratedRegex(@"/Type /Page /Parent")]
    private static partial Regex PageObjectPattern();

    [GeneratedRegex(@"\d+ 0 obj\n<< /Filter /FlateDecode /Length (?<length>\d+) >>\nstream\n")]
    private static partial Regex ContentStreamPattern();

    [GeneratedRegex(@"^\nendstream\nendobj\n\d+ 0 obj\n<< /Type /Page /Parent")]
    private static partial Regex PageAfterStreamPattern();

    [GeneratedRegex(@"\d+ 0 obj\n<< /Length1 \d+ /Filter /FlateDecode /Length (?<length>\d+) >>\nstream\n")]
    private static partial Regex FontFilePattern();

    [GeneratedRegex(@"\((?<text>(?:\\.|[^\\)])*)\) Tj")]
    private static partial Regex TextOperatorPattern();

    [GeneratedRegex(@"\\([0-7]{3}|.)")]
    private static partial Regex EscapePattern();

    [GeneratedRegex(@"(?<offset>\d{10}) \d{5} [nf]\r\n")]
    private static partial Regex XrefEntryPattern();

    [GeneratedRegex(@"startxref\n(?<offset>\d+)\n%%EOF")]
    private static partial Regex StartXrefPattern();
}

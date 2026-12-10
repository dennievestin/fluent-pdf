using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace FluentPdf.Pdf;

/// <summary>
/// Formats values the way the PDF syntax expects them. All numbers are written with the
/// invariant culture: a machine set to e.g. Swedish would otherwise write "12,5" and corrupt the file.
/// </summary>
internal static class PdfFormat
{
    /// <summary>A number with at most three decimals, e.g. <c>12.5</c>.</summary>
    public static string Number(float value)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "PDF numbers must be finite.");
        }

        var text = value.ToString("0.###", CultureInfo.InvariantCulture);
        return text == "-0" ? "0" : text;
    }

    /// <summary>A reference to an indirect object, e.g. <c>12 0 R</c>.</summary>
    public static string Reference(int objectId) => $"{objectId} 0 R";

    /// <summary>An array of references, e.g. <c>[3 0 R 5 0 R]</c>.</summary>
    public static string ReferenceArray(IEnumerable<int> objectIds) =>
        "[" + string.Join(" ", objectIds.Select(Reference)) + "]";

    /// <summary>
    /// A text string for metadata such as the document title. It is written as UTF-16BE in hex,
    /// which supports every language and needs no escaping.
    /// </summary>
    public static string TextString(string text)
    {
        var bytes = Encoding.BigEndianUnicode.GetBytes(text);
        return "<FEFF" + Convert.ToHexString(bytes) + ">";
    }

    /// <summary>A date such as <c>(D:20261209143000+01'00')</c>.</summary>
    public static string Date(DateTimeOffset date)
    {
        var offset = date.Offset;
        var sign = offset < TimeSpan.Zero ? '-' : '+';
        var stamp = date.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        return $"(D:{stamp}{sign}{Math.Abs(offset.Hours):00}'{Math.Abs(offset.Minutes):00}')";
    }

    /// <summary>
    /// A literal string, e.g. <c>(Hello)</c>, from bytes that are already in the font's encoding.
    /// Delimiters are escaped and non-ASCII bytes written as octal, so the result is plain ASCII.
    /// </summary>
    public static string LiteralString(ReadOnlySpan<byte> bytes)
    {
        var builder = new StringBuilder(bytes.Length + 2);
        builder.Append('(');
        foreach (var b in bytes)
        {
            switch (b)
            {
                case (byte)'(':
                case (byte)')':
                case (byte)'\\':
                    builder.Append('\\').Append((char)b);
                    break;
                case < 32 or > 126:
                    builder.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                    break;
                default:
                    builder.Append((char)b);
                    break;
            }
        }

        return builder.Append(')').ToString();
    }

    /// <summary>Compresses data with zlib, which is exactly what the PDF FlateDecode filter reads.</summary>
    public static byte[] Deflate(ReadOnlySpan<byte> data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }
}

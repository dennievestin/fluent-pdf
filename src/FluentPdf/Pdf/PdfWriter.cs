using System.Text;

namespace FluentPdf.Pdf;

/// <summary>
/// Writes the low-level structure of a PDF file: numbered objects, the cross-reference table
/// and the trailer. It knows nothing about pages or layout.
/// </summary>
/// <remarks>
/// Every object's byte offset is recorded as it is written, because the cross-reference table
/// at the end of the file must point to each object's exact position.
/// Object ids can be reserved before the object is written, so objects can refer to each other
/// in any order.
/// </remarks>
internal sealed class PdfWriter
{
    private static readonly Encoding Latin1 = Encoding.Latin1;

    private readonly Stream _output;
    private readonly List<long?> _offsets = new();
    private long _position;

    public PdfWriter(Stream output)
    {
        _output = output;

        // The second line holds bytes above 127 so file transfer tools treat the file as binary.
        WriteText("%PDF-1.7\n");
        WriteBytes(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' });
    }

    /// <summary>Reserves an object id to refer to before the object itself is written.</summary>
    public int ReserveObjectId()
    {
        _offsets.Add(null);
        return _offsets.Count;
    }

    /// <summary>Writes an object, e.g. a dictionary such as <c>&lt;&lt; /Type /Catalog &gt;&gt;</c>.</summary>
    public int WriteObject(string body, int? objectId = null)
    {
        var id = BeginObject(objectId);
        WriteText(body);
        WriteText("\nendobj\n");
        return id;
    }

    /// <summary>
    /// Writes a stream object. <paramref name="dictionaryEntries"/> holds the dictionary entries
    /// other than /Length, which is added here.
    /// </summary>
    public int WriteStream(string dictionaryEntries, ReadOnlySpan<byte> data, int? objectId = null)
    {
        var id = BeginObject(objectId);
        var separator = dictionaryEntries.Length > 0 ? " " : string.Empty;
        WriteText($"<< {dictionaryEntries}{separator}/Length {data.Length} >>\nstream\n");
        WriteBytes(data);
        WriteText("\nendstream\nendobj\n");
        return id;
    }

    /// <summary>Writes the cross-reference table and trailer that complete the file.</summary>
    public void Finish(int catalogId, int infoId)
    {
        var missing = _offsets.FindIndex(offset => offset is null);
        if (missing >= 0)
        {
            throw new InvalidOperationException($"Object {missing + 1} was reserved but never written.");
        }

        var crossReferenceStart = _position;
        var table = new StringBuilder();
        table.Append("xref\n");
        table.Append("0 ").Append(_offsets.Count + 1).Append('\n');

        // Each entry is exactly 20 bytes: 10-digit offset, space, 5-digit generation, space, type, EOL.
        table.Append("0000000000 65535 f\r\n");
        foreach (var offset in _offsets)
        {
            table.Append(offset!.Value.ToString("D10", System.Globalization.CultureInfo.InvariantCulture)).Append(" 00000 n\r\n");
        }

        table.Append("trailer\n");
        table.Append("<< /Size ").Append(_offsets.Count + 1)
            .Append(" /Root ").Append(PdfFormat.Reference(catalogId))
            .Append(" /Info ").Append(PdfFormat.Reference(infoId))
            .Append(" >>\n");
        table.Append("startxref\n").Append(crossReferenceStart).Append("\n%%EOF\n");

        WriteText(table.ToString());
        _output.Flush();
    }

    private int BeginObject(int? objectId)
    {
        var id = objectId ?? ReserveObjectId();
        if (_offsets[id - 1] is not null)
        {
            throw new InvalidOperationException($"Object {id} has already been written.");
        }

        _offsets[id - 1] = _position;
        WriteText($"{id} 0 obj\n");
        return id;
    }

    private void WriteText(string text) => WriteBytes(Latin1.GetBytes(text));

    private void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        _output.Write(bytes);
        _position += bytes.Length;
    }
}

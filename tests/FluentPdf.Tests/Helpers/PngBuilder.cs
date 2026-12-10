using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace FluentPdf.Tests.Helpers;

/// <summary>Writes small PNG files for decoder tests, with a chosen row filter.</summary>
internal static class PngBuilder
{
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="colorType">PNG color type (0, 2, 3, 4 or 6).</param>
    /// <param name="bitDepth">Bits per sample.</param>
    /// <param name="rows">Unfiltered pixel rows, already packed for the bit depth.</param>
    /// <param name="filter">The row filter to apply (0-4).</param>
    /// <param name="palette">PLTE chunk data, for color type 3.</param>
    /// <param name="transparency">tRNS chunk data.</param>
    /// <param name="interlaced">Sets the interlace flag (the data is not actually interlaced).</param>
    public static byte[] Create(
        int width,
        int height,
        byte colorType,
        byte bitDepth,
        byte[][] rows,
        byte filter = 0,
        byte[]? palette = null,
        byte[]? transparency = null,
        bool interlaced = false)
    {
        using var output = new MemoryStream();
        output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = bitDepth;
        header[9] = colorType;
        header[12] = interlaced ? (byte)1 : (byte)0;
        WriteChunk(output, "IHDR", header);

        if (palette is not null)
        {
            WriteChunk(output, "PLTE", palette);
        }

        if (transparency is not null)
        {
            WriteChunk(output, "tRNS", transparency);
        }

        var channels = colorType switch { 0 or 3 => 1, 4 => 2, 2 => 3, _ => 4 };
        var bytesPerPixel = Math.Max(1, channels * bitDepth / 8);
        WriteChunk(output, "IDAT", Compress(Filter(rows, filter, bytesPerPixel)));
        WriteChunk(output, "IEND", Array.Empty<byte>());
        return output.ToArray();
    }

    private static byte[] Filter(byte[][] rows, byte filter, int bytesPerPixel)
    {
        using var output = new MemoryStream();
        for (var y = 0; y < rows.Length; y++)
        {
            output.WriteByte(filter);
            var row = rows[y];
            var previous = y > 0 ? rows[y - 1] : new byte[row.Length];
            for (var x = 0; x < row.Length; x++)
            {
                int left = x >= bytesPerPixel ? row[x - bytesPerPixel] : 0;
                int up = previous[x];
                int upLeft = x >= bytesPerPixel ? previous[x - bytesPerPixel] : 0;
                var predictor = filter switch
                {
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => 0,
                };
                output.WriteByte((byte)(row[x] - predictor));
            }
        }

        return output.ToArray();
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static byte[] Compress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);
        output.Write(Encoding.ASCII.GetBytes(type));
        output.Write(data);
        output.Write(new byte[4]); // CRC: not checked by the decoder.
    }
}

using System.IO.Compression;
using FluentPdf.Images;
using FluentPdf.Tests.Helpers;

namespace FluentPdf.Tests;

public class ImageTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Rgba_png_is_split_into_color_and_alpha_for_every_row_filter(byte filter)
    {
        // 2×2 pixels: red, half-transparent green / blue, fully transparent white.
        var rows = new[]
        {
            new byte[] { 255, 0, 0, 255, 0, 255, 0, 128 },
            new byte[] { 0, 0, 255, 255, 255, 255, 255, 0 },
        };

        var image = PdfImage.FromBytes(PngBuilder.Create(2, 2, colorType: 6, bitDepth: 8, rows, filter)).Data;

        Assert.Equal(ImageColorSpace.Rgb, image.ColorSpace);
        Assert.Equal(new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255 }, Inflate(image.EncodedData));
        Assert.Equal(new byte[] { 255, 128, 255, 0 }, Inflate(image.EncodedAlpha!));
    }

    [Fact]
    public void Opaque_png_has_no_alpha_mask()
    {
        var rows = new[] { new byte[] { 10, 20, 30 } };

        var image = PdfImage.FromBytes(PngBuilder.Create(1, 1, colorType: 2, bitDepth: 8, rows)).Data;

        Assert.Null(image.EncodedAlpha);
        Assert.Equal(new byte[] { 10, 20, 30 }, Inflate(image.EncodedData));
    }

    [Fact]
    public void Palette_png_uses_palette_colors_and_transparency()
    {
        // 4 pixels at 2 bits each, palette indexes 0, 1, 2, 1 packed into one byte: 00 01 10 01.
        var rows = new[] { new byte[] { 0b0001_1001 } };
        var palette = new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255 };
        var transparency = new byte[] { 255, 0 }; // Index 1 is transparent, index 2 is not listed (opaque).

        var image = PdfImage.FromBytes(
            PngBuilder.Create(4, 1, colorType: 3, bitDepth: 2, rows, palette: palette, transparency: transparency)).Data;

        Assert.Equal(new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 255, 0 }, Inflate(image.EncodedData));
        Assert.Equal(new byte[] { 255, 0, 255, 0 }, Inflate(image.EncodedAlpha!));
    }

    [Fact]
    public void Sixteen_bit_grayscale_png_is_reduced_to_eight_bits()
    {
        var rows = new[] { new byte[] { 0xAB, 0xCD, 0x12, 0x34 } };

        var image = PdfImage.FromBytes(PngBuilder.Create(2, 1, colorType: 0, bitDepth: 16, rows)).Data;

        Assert.Equal(ImageColorSpace.Gray, image.ColorSpace);
        Assert.Equal(new byte[] { 0xAB, 0x12 }, Inflate(image.EncodedData));
    }

    [Fact]
    public void Interlaced_png_is_rejected_with_a_helpful_message()
    {
        var png = PngBuilder.Create(1, 1, colorType: 2, bitDepth: 8, new[] { new byte[3] }, interlaced: true);

        var error = Assert.Throws<NotSupportedException>(() => PdfImage.FromBytes(png));
        Assert.Contains("interlac", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Jpeg_size_and_color_model_are_read_from_its_header()
    {
        byte[] jpeg =
        {
            0xFF, 0xD8,                                     // Start of image
            0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00,             // APP0 with 2 bytes of payload
            0xFF, 0xC0, 0x00, 0x11, 0x08,                   // SOF0, length 17, 8-bit precision
            0x01, 0x2C, 0x02, 0x58, 0x03,                   // height 300, width 600, 3 components
            0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
            0xFF, 0xD9,                                     // End of image
        };

        var image = PdfImage.FromBytes(jpeg);

        Assert.Equal(600, image.Width);
        Assert.Equal(300, image.Height);
        Assert.Equal(ImageColorSpace.Rgb, image.Data.ColorSpace);
        Assert.Same(jpeg, image.Data.EncodedData); // Embedded as-is, without re-encoding.
    }

    [Theory]
    [InlineData(65_536, 65_536)] // Would overflow a 32-bit size calculation.
    [InlineData(20_001, 1)] // Wider than the limit.
    [InlineData(10_000, 10_000)] // Each side is fine, but too many pixels in all.
    public void Png_that_claims_to_be_enormous_is_rejected_before_decoding(int width, int height)
    {
        var png = PngBuilder.Create(width, height, colorType: 6, bitDepth: 8, new[] { new byte[4] });

        var error = Assert.Throws<NotSupportedException>(() => PdfImage.FromBytes(png));
        Assert.Contains("too large", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Png_decompression_stops_at_the_size_the_image_needs()
    {
        // A 2×2 image whose pixel data would expand to 10 000 rows: only the first two are read.
        var rows = Enumerable.Range(0, 10_000).Select(_ => new byte[] { 7, 9 }).ToArray();

        var image = PdfImage.FromBytes(PngBuilder.Create(2, 2, colorType: 0, bitDepth: 8, rows)).Data;

        Assert.Equal(new byte[] { 7, 9, 7, 9 }, Inflate(image.EncodedData));
    }

    [Fact]
    public void Png_with_too_little_pixel_data_is_rejected()
    {
        var png = PngBuilder.Create(2, 2, colorType: 0, bitDepth: 8, new[] { new byte[] { 7, 9 } });

        Assert.Throws<InvalidDataException>(() => PdfImage.FromBytes(png));
    }

    [Theory]
    [InlineData(0, 0)] // Gray with bit depth 0.
    [InlineData(0, 3)] // Gray with a bit depth PNG does not have.
    [InlineData(2, 4)] // RGB only allows 8 or 16 bits.
    [InlineData(3, 16)] // Palette indexes are at most 8 bits.
    public void Png_with_an_invalid_bit_depth_is_rejected(byte colorType, byte bitDepth)
    {
        var png = PngBuilder.Create(
            2, 2, colorType, bitDepth, new[] { new byte[8], new byte[8] }, palette: new byte[] { 0, 0, 0 });

        Assert.Throws<InvalidDataException>(() => PdfImage.FromBytes(png));
    }

    [Fact]
    public void Png_with_a_zero_width_is_rejected()
    {
        var png = PngBuilder.Create(0, 2, colorType: 0, bitDepth: 8, new[] { Array.Empty<byte>(), Array.Empty<byte>() });

        Assert.Throws<InvalidDataException>(() => PdfImage.FromBytes(png));
    }

    [Fact]
    public void Png_chunk_with_a_huge_length_is_rejected_as_damaged()
    {
        var png = PngBuilder.Create(1, 1, colorType: 0, bitDepth: 8, new[] { new byte[1] });
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(8), 0x7FFF_FFF0);

        Assert.Throws<InvalidDataException>(() => PdfImage.FromBytes(png));
    }

    [Fact]
    public void Png_that_claims_a_large_size_but_has_little_data_fails_without_allocating_it()
    {
        // 6 000 × 6 000 pixels of 16-bit RGBA would need almost 300 MB, but the file holds one row.
        var png = PngBuilder.Create(6_000, 6_000, colorType: 6, bitDepth: 16, new[] { new byte[48_000] });
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.Throws<InvalidDataException>(() => PdfImage.FromBytes(png));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 20_000_000);
    }

    [Fact]
    public void Png_with_a_short_image_header_is_rejected()
    {
        var png = PngBuilder.Create(1, 1, colorType: 0, bitDepth: 8, new[] { new byte[1] });
        png[11] = 12; // The IHDR length (bytes 8-11) is 13 in a valid file.

        Assert.Throws<InvalidDataException>(() => PdfImage.FromBytes(png));
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00 })] // SOF cut short.
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x10, 0x00, 0x00, 0x00 })] // Segment longer than the file.
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x01, 0x00, 0x00 })] // Segment length below 2.
    public void Truncated_jpeg_is_rejected_as_damaged(byte[] jpeg)
    {
        Assert.Throws<InvalidDataException>(() => PdfImage.FromBytes(jpeg));
    }

    [Fact]
    public void Jpeg_without_a_height_in_its_header_is_rejected()
    {
        byte[] jpeg =
        {
            0xFF, 0xD8,
            0xFF, 0xC0, 0x00, 0x11, 0x08,
            0x00, 0x00, 0x02, 0x58, 0x03,                   // height 0 (given later in a DNL marker), width 600
            0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
            0xFF, 0xD9,
        };

        Assert.Throws<NotSupportedException>(() => PdfImage.FromBytes(jpeg));
    }

    [Fact]
    public void Unknown_file_types_are_rejected()
    {
        Assert.Throws<NotSupportedException>(() => PdfImage.FromBytes("GIF89a"u8.ToArray()));
    }

    [Fact]
    public void An_image_used_on_every_page_is_stored_only_once()
    {
        var logo = PdfImage.FromBytes(PngBuilder.Create(1, 1, colorType: 2, bitDepth: 8, new[] { new byte[3] }));

        var pdf = new PdfInspector(PdfDocument.Create()
            .Header(h => h.Logo(logo))
            .Content(c => c.Text("One").PageBreak().Text("Two").PageBreak().Text("Three"))
            .ToArray());

        Assert.Equal(3, pdf.PageCount);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(pdf.Text, "/Subtype /Image"));
    }

    private static byte[] Inflate(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }
}

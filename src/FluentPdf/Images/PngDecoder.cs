using System.Buffers.Binary;
using System.IO.Compression;
using FluentPdf.Pdf;

namespace FluentPdf.Images;

/// <summary>
/// Decodes PNG images into 8-bit samples for the PDF. Transparency (the alpha channel or a tRNS chunk)
/// becomes a separate soft mask, which is how PDF represents it, so transparent logos stay transparent.
/// </summary>
/// <remarks>
/// Supports every color type and bit depth from the PNG specification. 16-bit samples are reduced to 8 bits.
/// Interlaced (Adam7) images are not supported.
/// </remarks>
internal static class PngDecoder
{
    /// <summary>The largest width or height accepted, in pixels.</summary>
    internal const int MaxDimension = 20_000;

    /// <summary>
    /// The most pixels accepted (width × height). Decoding a 16-bit RGBA image needs about 20 bytes per
    /// pixel at its peak, so this keeps a single image under roughly 800 MB even when the file claims to be
    /// enormous.
    /// </summary>
    internal const long MaxPixels = 40_000_000;

    private const int HeaderLength = 13;

    private static ReadOnlySpan<byte> Signature => new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };

    private enum ColorType : byte
    {
        Gray = 0,
        Rgb = 2,
        Palette = 3,
        GrayAlpha = 4,
        Rgba = 6,
    }

    public static bool IsPng(ReadOnlySpan<byte> data) => data.StartsWith(Signature);

    public static ImageData Decode(byte[] data)
    {
        var png = ReadChunks(data);
        var pixels = Unfilter(Inflate(png.CompressedPixels, png.FilteredSize), png);
        return ConvertToPdfSamples(pixels, png);
    }

    private static PngFile ReadChunks(byte[] data)
    {
        var png = new PngFile();
        using var compressedPixels = new MemoryStream();
        var position = Signature.Length;

        while (position + 8 <= data.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position));
            var type = System.Text.Encoding.ASCII.GetString(data, position + 4, 4);
            // Written as a subtraction so a huge length cannot overflow and slip past the check.
            if (length < 0 || length > data.Length - position - 12)
            {
                throw new InvalidDataException($"The PNG file is damaged: chunk '{type}' is truncated.");
            }

            var chunk = data.AsSpan(position + 8, length);
            switch (type)
            {
                case "IHDR":
                    if (length != HeaderLength)
                    {
                        throw new InvalidDataException("The PNG file is damaged: the image header has the wrong size.");
                    }

                    png.HasHeader = true;
                    png.Width = BinaryPrimitives.ReadInt32BigEndian(chunk);
                    png.Height = BinaryPrimitives.ReadInt32BigEndian(chunk[4..]);
                    png.BitDepth = chunk[8];
                    png.ColorType = (ColorType)chunk[9];
                    png.Interlaced = chunk[12] != 0;
                    break;
                case "PLTE":
                    png.Palette = chunk.ToArray();
                    break;
                case "tRNS":
                    png.Transparency = chunk.ToArray();
                    break;
                case "IDAT":
                    compressedPixels.Write(chunk);
                    break;
            }

            if (type == "IEND")
            {
                break;
            }

            position += 12 + length; // Length + type + data + CRC.
        }

        Validate(png);
        png.CompressedPixels = compressedPixels.ToArray();
        return png;
    }

    private static void Validate(PngFile png)
    {
        if (!png.HasHeader)
        {
            throw new InvalidDataException("The PNG file is damaged: the image header is missing.");
        }

        if (png.Width <= 0 || png.Height <= 0)
        {
            throw new InvalidDataException("The PNG file is damaged: its width or height is zero.");
        }

        if (png.Width > MaxDimension || png.Height > MaxDimension || (long)png.Width * png.Height > MaxPixels)
        {
            throw new NotSupportedException(
                $"The PNG image is too large ({png.Width} × {png.Height} pixels). Images may be at most " +
                $"{MaxDimension} pixels wide or high and have at most {MaxPixels / 1_000_000} million pixels.");
        }

        if (png.Interlaced)
        {
            throw new NotSupportedException(
                "Interlaced PNG images are not supported. Save the image again without interlacing.");
        }

        if (!Enum.IsDefined(png.ColorType))
        {
            throw new InvalidDataException($"The PNG file uses an unknown color type ({(int)png.ColorType}).");
        }

        if (!IsValidBitDepth(png.ColorType, png.BitDepth))
        {
            throw new InvalidDataException(
                $"The PNG file is damaged: bit depth {png.BitDepth} is not valid for color type {(int)png.ColorType}.");
        }

        if (png.ColorType == ColorType.Palette && png.Palette is null)
        {
            throw new InvalidDataException("The PNG file is damaged: the color palette is missing.");
        }
    }

    /// <summary>The bit depths the PNG specification allows for each color type.</summary>
    private static bool IsValidBitDepth(ColorType colorType, int bitDepth) => colorType switch
    {
        ColorType.Gray => bitDepth is 1 or 2 or 4 or 8 or 16,
        ColorType.Palette => bitDepth is 1 or 2 or 4 or 8,
        _ => bitDepth is 8 or 16,
    };

    /// <summary>
    /// Decompresses exactly the number of bytes the image needs. Reading stops there, so a small file
    /// that would expand to gigabytes (a "zip bomb") cannot use more memory than the image size allows.
    /// The buffer grows with the data actually read, so a file that only claims a huge size fails early.
    /// </summary>
    private static byte[] Inflate(byte[] compressed, int expectedLength)
    {
        using var input = new MemoryStream(compressed);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[81_920];

        while (output.Length < expectedLength)
        {
            var read = zlib.Read(buffer, 0, (int)Math.Min(buffer.Length, expectedLength - output.Length));
            if (read == 0)
            {
                throw new InvalidDataException("The PNG file is damaged: there is less pixel data than the image size needs.");
            }

            output.Write(buffer, 0, read);
        }

        return output.ToArray();
    }

    /// <summary>
    /// Undoes the per-row filters PNG applies before compression. Returns the raw rows without filter bytes.
    /// </summary>
    private static byte[] Unfilter(byte[] filtered, PngFile png)
    {
        var stride = png.Stride;
        var bytesPerPixel = Math.Max(1, png.BitsPerPixel / 8);
        var raw = new byte[stride * png.Height];
        for (var y = 0; y < png.Height; y++)
        {
            var filterType = filtered[y * (stride + 1)];
            var source = filtered.AsSpan(y * (stride + 1) + 1, stride);
            var row = raw.AsSpan(y * stride, stride);
            var previous = y > 0 ? raw.AsSpan((y - 1) * stride, stride) : Span<byte>.Empty;

            for (var x = 0; x < stride; x++)
            {
                int left = x >= bytesPerPixel ? row[x - bytesPerPixel] : 0;
                int up = y > 0 ? previous[x] : 0;
                int upLeft = y > 0 && x >= bytesPerPixel ? previous[x - bytesPerPixel] : 0;

                var predictor = filterType switch
                {
                    0 => 0,
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => throw new InvalidDataException($"The PNG file is damaged: unknown row filter {filterType}."),
                };

                row[x] = (byte)(source[x] + predictor);
            }
        }

        return raw;
    }

    private static int Paeth(int left, int up, int upLeft)
    {
        var estimate = left + up - upLeft;
        var distanceLeft = Math.Abs(estimate - left);
        var distanceUp = Math.Abs(estimate - up);
        var distanceUpLeft = Math.Abs(estimate - upLeft);

        if (distanceLeft <= distanceUp && distanceLeft <= distanceUpLeft)
        {
            return left;
        }

        return distanceUp <= distanceUpLeft ? up : upLeft;
    }

    private static ImageData ConvertToPdfSamples(byte[] raw, PngFile png)
    {
        var isGray = png.ColorType is ColorType.Gray or ColorType.GrayAlpha;
        var colorChannels = isGray ? 1 : 3;
        var pixelCount = png.Width * png.Height;
        var color = new byte[pixelCount * colorChannels];
        var alpha = new byte[pixelCount];
        var hasTransparency = false;

        for (var y = 0; y < png.Height; y++)
        {
            var row = raw.AsSpan(y * png.Stride, png.Stride);
            for (var x = 0; x < png.Width; x++)
            {
                var pixel = y * png.Width + x;
                var opacity = ReadPixel(row, x, png, color.AsSpan(pixel * colorChannels, colorChannels));
                alpha[pixel] = opacity;
                hasTransparency |= opacity != 255;
            }
        }

        return new ImageData(
            png.Width,
            png.Height,
            isGray ? ImageColorSpace.Gray : ImageColorSpace.Rgb,
            PdfFormat.Deflate(color),
            "/FlateDecode",
            EncodedAlpha: hasTransparency ? PdfFormat.Deflate(alpha) : null);
    }

    /// <summary>Writes the pixel's 8-bit color into <paramref name="color"/> and returns its opacity.</summary>
    private static byte ReadPixel(ReadOnlySpan<byte> row, int x, PngFile png, Span<byte> color)
    {
        switch (png.ColorType)
        {
            case ColorType.Gray:
            {
                var value = ReadSample(row, x, 0, 1, png.BitDepth);
                color[0] = ScaleToByte(value, png.BitDepth);
                return png.Transparency is { Length: >= 2 } key && value == BinaryPrimitives.ReadUInt16BigEndian(key) ? (byte)0 : (byte)255;
            }

            case ColorType.Rgb:
            {
                var r = ReadSample(row, x, 0, 3, png.BitDepth);
                var g = ReadSample(row, x, 1, 3, png.BitDepth);
                var b = ReadSample(row, x, 2, 3, png.BitDepth);
                color[0] = ScaleToByte(r, png.BitDepth);
                color[1] = ScaleToByte(g, png.BitDepth);
                color[2] = ScaleToByte(b, png.BitDepth);
                var isKeyColor = png.Transparency is { Length: >= 6 } key
                    && r == BinaryPrimitives.ReadUInt16BigEndian(key)
                    && g == BinaryPrimitives.ReadUInt16BigEndian(key.AsSpan(2))
                    && b == BinaryPrimitives.ReadUInt16BigEndian(key.AsSpan(4));
                return isKeyColor ? (byte)0 : (byte)255;
            }

            case ColorType.Palette:
            {
                var index = ReadSample(row, x, 0, 1, png.BitDepth);
                var palette = png.Palette!;
                if (index * 3 + 2 >= palette.Length)
                {
                    throw new InvalidDataException("The PNG file is damaged: a pixel refers to a missing palette color.");
                }

                color[0] = palette[index * 3];
                color[1] = palette[index * 3 + 1];
                color[2] = palette[index * 3 + 2];
                return png.Transparency is { } alphas && index < alphas.Length ? alphas[index] : (byte)255;
            }

            case ColorType.GrayAlpha:
                color[0] = ScaleToByte(ReadSample(row, x, 0, 2, png.BitDepth), png.BitDepth);
                return ScaleToByte(ReadSample(row, x, 1, 2, png.BitDepth), png.BitDepth);

            case ColorType.Rgba:
                color[0] = ScaleToByte(ReadSample(row, x, 0, 4, png.BitDepth), png.BitDepth);
                color[1] = ScaleToByte(ReadSample(row, x, 1, 4, png.BitDepth), png.BitDepth);
                color[2] = ScaleToByte(ReadSample(row, x, 2, 4, png.BitDepth), png.BitDepth);
                return ScaleToByte(ReadSample(row, x, 3, 4, png.BitDepth), png.BitDepth);

            default:
                throw new InvalidDataException($"Unknown PNG color type {png.ColorType}.");
        }
    }

    /// <summary>Reads one sample at its original bit depth (1, 2, 4, 8 or 16 bits).</summary>
    private static int ReadSample(ReadOnlySpan<byte> row, int x, int channel, int channels, int bitDepth)
    {
        var sampleIndex = x * channels + channel;
        switch (bitDepth)
        {
            case 8:
                return row[sampleIndex];
            case 16:
                return BinaryPrimitives.ReadUInt16BigEndian(row[(sampleIndex * 2)..]);
            default:
                var bitOffset = sampleIndex * bitDepth;
                var shift = 8 - bitDepth - (bitOffset % 8);
                var mask = (1 << bitDepth) - 1;
                return (row[bitOffset / 8] >> shift) & mask;
        }
    }

    private static byte ScaleToByte(int value, int bitDepth) => bitDepth switch
    {
        8 => (byte)value,
        16 => (byte)(value >> 8),
        _ => (byte)(value * 255 / ((1 << bitDepth) - 1)),
    };

    private sealed class PngFile
    {
        public int Width { get; set; }

        public int Height { get; set; }

        public int BitDepth { get; set; }

        public ColorType ColorType { get; set; }

        public bool HasHeader { get; set; }

        public bool Interlaced { get; set; }

        public byte[]? Palette { get; set; }

        public byte[]? Transparency { get; set; }

        public byte[] CompressedPixels { get; set; } = Array.Empty<byte>();

        public int Channels => ColorType switch
        {
            ColorType.Gray or ColorType.Palette => 1,
            ColorType.GrayAlpha => 2,
            ColorType.Rgb => 3,
            _ => 4,
        };

        public int BitsPerPixel => Channels * BitDepth;

        public int Stride => (Width * BitsPerPixel + 7) / 8;

        /// <summary>The size of the decompressed data: every row plus its filter-type byte.</summary>
        /// <remarks>Only valid once <see cref="Validate"/> has limited the dimensions, so it cannot overflow.</remarks>
        public int FilteredSize => checked((Stride + 1) * Height);
    }
}

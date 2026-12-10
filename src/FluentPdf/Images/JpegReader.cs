namespace FluentPdf.Images;

/// <summary>
/// Reads the size and color model of a JPEG. PDF readers decode JPEG themselves (the DCTDecode filter),
/// so the file is embedded as it is, with no quality loss.
/// </summary>
internal static class JpegReader
{
    public static bool IsJpeg(ReadOnlySpan<byte> data) => data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8;

    public static ImageData Read(byte[] data)
    {
        var position = 2; // Skip the Start Of Image marker.
        var isAdobe = false;

        while (position + 4 <= data.Length)
        {
            if (data[position] != 0xFF)
            {
                throw new InvalidDataException("The JPEG file is damaged: expected a marker.");
            }

            var marker = data[position + 1];
            position += 2;

            if (marker == 0xFF)
            {
                position--; // Fill byte; the marker starts on the next byte.
                continue;
            }

            if (marker is 0x01 or >= 0xD0 and <= 0xD7)
            {
                continue; // Markers without a length field.
            }

            // The length counts itself (2 bytes) and the segment's data, which must lie inside the file.
            var segmentLength = (data[position] << 8) | data[position + 1];
            if (segmentLength < 2 || position + segmentLength > data.Length)
            {
                throw new InvalidDataException("The JPEG file is damaged: a segment is truncated.");
            }

            if (marker == 0xEE && segmentLength >= 7 && data.AsSpan(position + 2, 5).SequenceEqual("Adobe"u8))
            {
                isAdobe = true;
            }

            if (IsStartOfFrame(marker))
            {
                if (segmentLength < 8)
                {
                    throw new InvalidDataException("The JPEG file is damaged: the image size information is truncated.");
                }

                var height = (data[position + 3] << 8) | data[position + 4];
                var width = (data[position + 5] << 8) | data[position + 6];
                var components = data[position + 7];
                if (width == 0 || height == 0)
                {
                    // A height of 0 means it is given later in a DNL marker, which PDF readers do not support.
                    throw new NotSupportedException("JPEG images without a width and height in their header are not supported.");
                }

                var colorSpace = components switch
                {
                    1 => ImageColorSpace.Gray,
                    3 => ImageColorSpace.Rgb,
                    4 => ImageColorSpace.Cmyk,
                    _ => throw new NotSupportedException($"JPEG images with {components} color components are not supported."),
                };

                // Adobe applications write CMYK JPEGs with inverted values.
                var invert = colorSpace == ImageColorSpace.Cmyk && isAdobe;
                return new ImageData(width, height, colorSpace, data, "/DCTDecode", invert);
            }

            position += segmentLength;
        }

        throw new InvalidDataException("The JPEG file is damaged: no image size information was found.");
    }

    // SOF0-SOF15 hold the image size, except C4 (Huffman tables), C8 (reserved) and CC (arithmetic coding).
    private static bool IsStartOfFrame(byte marker) =>
        marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC);
}

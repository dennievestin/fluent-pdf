using FluentPdf.Images;

namespace FluentPdf;

/// <summary>
/// A PNG or JPEG image that can be placed in a document, for example a company logo.
/// </summary>
/// <remarks>
/// The image is read and checked as soon as it is loaded, so a broken file fails here rather than
/// halfway through generating a document. Load an image once and reuse it: it is stored only once
/// in the PDF however many times it appears.
/// </remarks>
public sealed class PdfImage
{
    private PdfImage(ImageData data)
    {
        Data = data;
    }

    /// <summary>Width of the image in pixels.</summary>
    public int Width => Data.Width;

    /// <summary>Height of the image in pixels.</summary>
    public int Height => Data.Height;

    internal ImageData Data { get; }

    /// <summary>Loads a PNG or JPEG image from a file.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="NotSupportedException">The file is not a supported PNG or JPEG image, or it is too large.</exception>
    /// <exception cref="InvalidDataException">The image file is damaged.</exception>
    public static PdfImage FromFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return FromBytes(File.ReadAllBytes(path));
    }

    /// <summary>Loads a PNG or JPEG image from a stream. The stream is read to its end but not closed.</summary>
    /// <exception cref="NotSupportedException">The data is not a supported PNG or JPEG image, or it is too large.</exception>
    /// <exception cref="InvalidDataException">The image file is damaged.</exception>
    public static PdfImage FromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return FromBytes(buffer.ToArray());
    }

    /// <summary>Loads a PNG or JPEG image from its file contents.</summary>
    /// <exception cref="NotSupportedException">The data is not a supported PNG or JPEG image, or it is too large.</exception>
    /// <exception cref="InvalidDataException">The image file is damaged.</exception>
    public static PdfImage FromBytes(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        if (PngDecoder.IsPng(bytes))
        {
            return new PdfImage(PngDecoder.Decode(bytes));
        }

        if (JpegReader.IsJpeg(bytes))
        {
            return new PdfImage(JpegReader.Read(bytes));
        }

        throw new NotSupportedException("Only PNG and JPEG images are supported.");
    }
}

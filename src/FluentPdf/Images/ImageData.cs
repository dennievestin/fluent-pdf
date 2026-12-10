namespace FluentPdf.Images;

/// <summary>The color model of image samples, matching the PDF device color spaces.</summary>
internal enum ImageColorSpace
{
    Gray,
    Rgb,
    Cmyk,
}

/// <summary>
/// An image ready to be written as a PDF image XObject: pixel data already encoded with a PDF filter.
/// </summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="ColorSpace">Color model of the samples.</param>
/// <param name="EncodedData">Samples encoded with <paramref name="Filter"/>, 8 bits per component.</param>
/// <param name="Filter">The PDF filter name, e.g. <c>/DCTDecode</c> or <c>/FlateDecode</c>.</param>
/// <param name="InvertColors">True for Adobe CMYK JPEGs, which store inverted values.</param>
/// <param name="EncodedAlpha">Optional transparency mask (8-bit gray, FlateDecode), or null when opaque.</param>
internal sealed record ImageData(
    int Width,
    int Height,
    ImageColorSpace ColorSpace,
    byte[] EncodedData,
    string Filter,
    bool InvertColors = false,
    byte[]? EncodedAlpha = null);

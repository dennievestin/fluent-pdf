using FluentPdf.Fonts;
using FluentPdf.Images;
using FluentPdf.Pdf;

namespace FluentPdf.Rendering;

/// <summary>
/// Keeps track of the fonts and images the pages use, gives each one a short resource name
/// (such as <c>/F1</c> or <c>/Im1</c>) and writes each of them to the file only once.
/// </summary>
internal sealed class ResourceRegistry
{
    private readonly Dictionary<FontFace, FontResource> _fonts = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ImageData, string> _images = new(ReferenceEqualityComparer.Instance);

    /// <summary>The document's resource for a font face, created the first time the face is used.</summary>
    public FontResource GetFont(FontFace face)
    {
        if (!_fonts.TryGetValue(face, out var font))
        {
            font = face.CreateResource("F" + (_fonts.Count + 1));
            _fonts.Add(face, font);
        }

        return font;
    }

    /// <summary>The resource name for an image, e.g. <c>Im1</c>.</summary>
    public string GetImageName(ImageData image)
    {
        if (!_images.TryGetValue(image, out var name))
        {
            name = "Im" + (_images.Count + 1);
            _images.Add(image, name);
        }

        return name;
    }

    /// <summary>Writes all used fonts and images, then the resource dictionary that lists them.</summary>
    public void Write(PdfWriter writer, int resourcesId)
    {
        var fontEntries = _fonts.Values
            .Select(font => $"/{font.Name} {PdfFormat.Reference(font.Write(writer))}")
            .ToList();

        var imageEntries = _images.Select(image =>
        {
            var id = WriteImage(writer, image.Key);
            return $"/{image.Value} {PdfFormat.Reference(id)}";
        }).ToList();

        writer.WriteObject(
            $"<< /Font << {string.Join(" ", fontEntries)} >> /XObject << {string.Join(" ", imageEntries)} >> >>",
            resourcesId);
    }

    private static int WriteImage(PdfWriter writer, ImageData image)
    {
        var softMask = string.Empty;
        if (image.EncodedAlpha is { } alpha)
        {
            var maskId = writer.WriteStream(
                $"/Type /XObject /Subtype /Image /Width {image.Width} /Height {image.Height} " +
                "/ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode",
                alpha);
            softMask = $" /SMask {PdfFormat.Reference(maskId)}";
        }

        var colorSpace = image.ColorSpace switch
        {
            ImageColorSpace.Gray => "/DeviceGray",
            ImageColorSpace.Rgb => "/DeviceRGB",
            _ => "/DeviceCMYK",
        };

        var decode = image.InvertColors ? " /Decode [1 0 1 0 1 0 1 0]" : string.Empty;

        return writer.WriteStream(
            $"/Type /XObject /Subtype /Image /Width {image.Width} /Height {image.Height} " +
            $"/ColorSpace {colorSpace} /BitsPerComponent 8 /Filter {image.Filter}{decode}{softMask}",
            image.EncodedData);
    }
}

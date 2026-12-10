using System.Text;
using FluentPdf.Images;
using static FluentPdf.Pdf.PdfFormat;

namespace FluentPdf.Rendering;

/// <summary>
/// Draws on one page by producing its PDF content stream.
/// </summary>
/// <remarks>
/// Coordinates are given from the top-left corner of the page, with y growing downwards, like
/// most UI toolkits. PDF measures from the bottom-left corner with y growing upwards; this class
/// is the only place that converts between the two.
/// </remarks>
internal sealed class PdfCanvas
{
    private readonly StringBuilder _content = new();
    private readonly float _pageHeight;
    private readonly ResourceRegistry _resources;

    public PdfCanvas(float pageHeight, ResourceRegistry resources)
    {
        _pageHeight = pageHeight;
        _resources = resources;
    }

    /// <summary>Draws a single line of text with its baseline at <paramref name="baseline"/>.</summary>
    public void DrawText(string text, float x, float baseline, TextStyle style)
    {
        var font = _resources.GetFont(style.ResolveFont());
        var color = style.TextColor;
        _content.Append("BT /").Append(font.Name).Append(' ').Append(Number(style.Size)).Append(" Tf ")
            .Append(ColorOperands(color)).Append(" rg ")
            .Append(Number(x)).Append(' ').Append(Number(FlipY(baseline))).Append(" Td ")
            .Append(font.Encode(text)).Append(" Tj ET\n");
    }

    /// <summary>Fills a rectangle whose top-left corner is at (<paramref name="x"/>, <paramref name="top"/>).</summary>
    public void FillRectangle(float x, float top, float width, float height, Color color)
    {
        _content.Append("q ").Append(ColorOperands(color)).Append(" rg ")
            .Append(Rectangle(x, top, width, height)).Append(" re f Q\n");
    }

    /// <summary>Draws the outline of a rectangle.</summary>
    public void StrokeRectangle(float x, float top, float width, float height, float thickness, Color color)
    {
        _content.Append("q ").Append(ColorOperands(color)).Append(" RG ").Append(Number(thickness)).Append(" w ")
            .Append(Rectangle(x, top, width, height)).Append(" re S Q\n");
    }

    /// <summary>Draws a straight line.</summary>
    public void DrawLine(float x1, float y1, float x2, float y2, float thickness, Color color)
    {
        _content.Append("q ").Append(ColorOperands(color)).Append(" RG ").Append(Number(thickness)).Append(" w ")
            .Append(Number(x1)).Append(' ').Append(Number(FlipY(y1))).Append(" m ")
            .Append(Number(x2)).Append(' ').Append(Number(FlipY(y2))).Append(" l S Q\n");
    }

    /// <summary>Draws an image stretched to the given box.</summary>
    public void DrawImage(ImageData image, float x, float top, float width, float height)
    {
        var name = _resources.GetImageName(image);

        // An image occupies the unit square; the matrix scales it to the box and moves it into place.
        _content.Append("q ").Append(Number(width)).Append(" 0 0 ").Append(Number(height)).Append(' ')
            .Append(Number(x)).Append(' ').Append(Number(FlipY(top + height))).Append(" cm /")
            .Append(name).Append(" Do Q\n");
    }

    /// <summary>The content stream. It is plain ASCII: fonts encode text as escaped or hexadecimal strings.</summary>
    public byte[] ToBytes() => Encoding.ASCII.GetBytes(_content.ToString());

    private float FlipY(float top) => _pageHeight - top;

    private string Rectangle(float x, float top, float width, float height) =>
        $"{Number(x)} {Number(FlipY(top + height))} {Number(width)} {Number(height)}";

    private static string ColorOperands(Color color) =>
        $"{Number(color.R / 255f)} {Number(color.G / 255f)} {Number(color.B / 255f)}";
}

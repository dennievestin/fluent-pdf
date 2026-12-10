namespace FluentPdf.Layout;

/// <summary>An image scaled to fit a requested box, keeping its proportions.</summary>
internal sealed class ImageBlock : IBlock
{
    // Images without a requested size are shown at 96 pixels per inch, the usual screen resolution.
    private const float PointsPerPixel = 72f / 96f;

    private readonly PdfImage _image;
    private readonly float? _maxWidth;
    private readonly float? _maxHeight;
    private readonly Alignment _alignment;

    /// <param name="image">The image to show.</param>
    /// <param name="maxWidth">Largest width in points, or null for no limit.</param>
    /// <param name="maxHeight">Largest height in points, or null for no limit.</param>
    /// <param name="alignment">Horizontal position within the available width.</param>
    public ImageBlock(PdfImage image, float? maxWidth, float? maxHeight, Alignment alignment)
    {
        _image = image;
        _maxWidth = maxWidth;
        _maxHeight = maxHeight;
        _alignment = alignment;
    }

    public LayoutResult Layout(LayoutArea area)
    {
        var (width, height) = FitInto(Math.Min(_maxWidth ?? float.MaxValue, area.Width), _maxHeight ?? float.MaxValue);

        if (height > area.Height)
        {
            if (!area.IsTopOfPage)
            {
                return LayoutResult.NothingFits(this);
            }

            (width, height) = FitInto(width, area.Height); // Too tall for even an empty page: shrink it.
        }

        var image = _image.Data;
        var offset = TextBlock.AlignmentOffset(area.Width, width, _alignment);
        return LayoutResult.Complete(new Fragment(height, (context, left, top) =>
            context.Canvas.DrawImage(image, left + offset, top, width, height)));
    }

    /// <summary>
    /// The size of the image when scaled, keeping its proportions, to fit inside the box.
    /// When the caller asked for a size the image is scaled up or down to it; otherwise it keeps
    /// its natural size and is only scaled down when it does not fit.
    /// </summary>
    private (float Width, float Height) FitInto(float boxWidth, float boxHeight)
    {
        var naturalWidth = _image.Width * PointsPerPixel;
        var naturalHeight = _image.Height * PointsPerPixel;

        // With no size requested, use the natural size, shrunk only if it does not fit.
        var hasRequestedSize = _maxWidth is not null || _maxHeight is not null;
        var scale = Math.Min(boxWidth / naturalWidth, boxHeight / naturalHeight);
        if (!hasRequestedSize)
        {
            scale = Math.Min(1f, scale);
        }

        return (naturalWidth * scale, naturalHeight * scale);
    }
}

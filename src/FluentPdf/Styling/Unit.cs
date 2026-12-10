namespace FluentPdf;

/// <summary>
/// Converts common units to points, the unit used throughout the library (1 point = 1/72 inch).
/// </summary>
/// <example><code>document.Margins(Unit.Mm(20));</code></example>
public static class Unit
{
    /// <summary>Converts millimeters to points.</summary>
    public static float Mm(float millimeters) => millimeters * 72f / 25.4f;

    /// <summary>Converts centimeters to points.</summary>
    public static float Cm(float centimeters) => Mm(centimeters * 10f);

    /// <summary>Converts inches to points.</summary>
    public static float Inch(float inches) => inches * 72f;
}

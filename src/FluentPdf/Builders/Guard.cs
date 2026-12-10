using System.Runtime.CompilerServices;

namespace FluentPdf;

/// <summary>Argument checks with consistent, helpful error messages.</summary>
internal static class Guard
{
    public static void Positive(float value, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!float.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be a positive number.");
        }
    }

    public static void NotNegative(float value, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!float.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be zero or a positive number.");
        }
    }
}

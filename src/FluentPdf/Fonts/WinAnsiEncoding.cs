namespace FluentPdf.Fonts;

/// <summary>
/// Converts .NET (UTF-16) characters to WinAnsiEncoding, the single-byte encoding the built-in
/// PDF fonts are used with. It covers Western European languages (for example å, ä, ö, é, ü, ß and €).
/// Characters outside the encoding are replaced with <see cref="ReplacementCharacter"/>.
/// </summary>
/// <remarks>
/// We implement the table ourselves because <c>Encoding.GetEncoding(1252)</c> needs the
/// CodePages provider on .NET Core and differs from WinAnsi in a few undefined positions.
/// </remarks>
internal static class WinAnsiEncoding
{
    public const byte ReplacementCharacter = (byte)'?';

    // Code points 0x80-0x9F of WinAnsi are not Latin-1: they hold typographic characters.
    private static readonly Dictionary<char, byte> SpecialCharacters = new()
    {
        ['€'] = 0x80, // €
        ['‚'] = 0x82, // ‚
        ['ƒ'] = 0x83, // ƒ
        ['„'] = 0x84, // „
        ['…'] = 0x85, // …
        ['†'] = 0x86, // †
        ['‡'] = 0x87, // ‡
        ['ˆ'] = 0x88, // ˆ
        ['‰'] = 0x89, // ‰
        ['Š'] = 0x8A, // Š
        ['‹'] = 0x8B, // ‹
        ['Œ'] = 0x8C, // Œ
        ['Ž'] = 0x8E, // Ž
        ['‘'] = 0x91, // ‘
        ['’'] = 0x92, // ’
        ['“'] = 0x93, // “
        ['”'] = 0x94, // ”
        ['•'] = 0x95, // •
        ['–'] = 0x96, // –
        ['—'] = 0x97, // —
        ['˜'] = 0x98, // ˜
        ['™'] = 0x99, // ™
        ['š'] = 0x9A, // š
        ['›'] = 0x9B, // ›
        ['œ'] = 0x9C, // œ
        ['ž'] = 0x9E, // ž
        ['Ÿ'] = 0x9F, // Ÿ

        // Characters WinAnsi lacks but that look the same as one it has. .NET's number formatting
        // produces several of them, e.g. "−1 234,50" for sv-SE (U+2212) and "1 234,50" for fr-FR (U+202F).
        ['−'] = (byte)'-', // Minus sign
        ['‐'] = (byte)'-', // Hyphen
        ['‑'] = (byte)'-', // Non-breaking hyphen
        [' '] = 0xA0, // Narrow no-break space (digit grouping)
        [' '] = 0xA0, // Figure space (digit grouping)
        [' '] = (byte)' ', // Thin space
        [' '] = (byte)' ', // En space
        [' '] = (byte)' ', // Em space
        ['\uFFE5'] = 0xA5, // Full-width yen sign, used by ja-JP currency formatting
    };

    /// <summary>Encodes one character. Unsupported characters become '?'.</summary>
    public static byte Encode(char c)
    {
        if (c == '\t')
        {
            return (byte)' ';
        }

        if (c is >= ' ' and <= '~' or >= ' ' and <= 'ÿ')
        {
            return (byte)c;
        }

        return SpecialCharacters.TryGetValue(c, out var code) ? code : ReplacementCharacter;
    }

    /// <summary>Encodes a whole string.</summary>
    public static byte[] Encode(string text)
    {
        var bytes = new byte[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            bytes[i] = Encode(text[i]);
        }

        return bytes;
    }
}

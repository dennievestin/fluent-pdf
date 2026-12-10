using System.Buffers.Binary;
using System.Text;

namespace FluentPdf.Fonts.TrueType;

/// <summary>
/// The parts of a TrueType font file (.ttf) needed to measure text and embed the font in a PDF.
/// </summary>
/// <remarks>
/// Only fonts with TrueType outlines (a <c>glyf</c> table) are supported. OpenType fonts with
/// PostScript outlines (.otf files that start with <c>OTTO</c>) and font collections (.ttc) are
/// rejected with a clear message.
/// </remarks>
internal sealed class TrueTypeFont
{
    private const uint TrueTypeVersion = 0x00010000;
    private const uint AppleTrueTypeTag = 0x74727565; // 'true'
    private const uint OpenTypeCffTag = 0x4F54544F; // 'OTTO'
    private const uint CollectionTag = 0x74746366; // 'ttcf'

    private readonly Dictionary<string, TableRecord> _tables;
    private readonly ushort[] _advanceWidths;
    private readonly Dictionary<int, int> _glyphsByCodePoint;
    private readonly uint[] _glyphOffsets;

    private TrueTypeFont(byte[] data)
    {
        Data = data;
        if (data.Length < 12)
        {
            throw new NotSupportedException("The data is not a TrueType font.");
        }

        var version = ReadUInt32(0);
        if (version == OpenTypeCffTag)
        {
            throw new NotSupportedException(
                "OpenType fonts with PostScript (CFF) outlines are not supported. Use a TrueType font (.ttf) instead.");
        }

        if (version == CollectionTag)
        {
            throw new NotSupportedException("Font collections (.ttc) are not supported. Use a single TrueType font (.ttf).");
        }

        if (version != TrueTypeVersion && version != AppleTrueTypeTag)
        {
            throw new NotSupportedException("The data is not a TrueType font.");
        }

        _tables = ReadTableDirectory();

        var head = Table("head");
        UnitsPerEm = ReadUInt16(head + 18);
        if (UnitsPerEm == 0)
        {
            throw new InvalidDataException("The font is damaged: its units per em is zero.");
        }

        BoundingBox = (ReadInt16(head + 36), ReadInt16(head + 38), ReadInt16(head + 40), ReadInt16(head + 42));
        var macStyle = ReadUInt16(head + 44);
        var longOffsets = ReadInt16(head + 50) == 1;

        var hhea = Table("hhea");
        Ascender = ReadInt16(hhea + 4);
        Descender = ReadInt16(hhea + 6);
        var horizontalMetricCount = ReadUInt16(hhea + 34);

        GlyphCount = ReadUInt16(Table("maxp") + 4);
        if (GlyphCount == 0 || horizontalMetricCount == 0 || horizontalMetricCount > GlyphCount)
        {
            throw new InvalidDataException("The font is damaged: its glyph counts are inconsistent.");
        }

        _advanceWidths = ReadAdvanceWidths(Table("hmtx"), horizontalMetricCount);
        _glyphOffsets = ReadGlyphOffsets(Table("loca"), longOffsets);
        _glyphsByCodePoint = ReadCharacterMap(Table("cmap"));

        // The OS/2 and post tables are optional in theory and always present in practice.
        if (_tables.TryGetValue("OS/2", out var os2))
        {
            var os2Version = ReadUInt16(os2.Offset);
            Weight = ReadUInt16(os2.Offset + 4);
            EmbeddingPermissions = ReadUInt16(os2.Offset + 8);
            CapHeight = os2Version >= 2 && os2.Length >= 90 ? ReadInt16(os2.Offset + 88) : 0;
        }
        else
        {
            Weight = (macStyle & 1) != 0 ? 700 : 400;
        }

        if (CapHeight <= 0)
        {
            CapHeight = Ascender;
        }

        if (_tables.TryGetValue("post", out var post))
        {
            ItalicAngle = ReadInt32(post.Offset + 4) / 65536f;
            IsFixedPitch = ReadUInt32(post.Offset + 12) != 0;
        }

        IsItalic = (macStyle & 2) != 0 || ItalicAngle != 0;
        PostScriptName = ReadPostScriptName();

        if (!CanBeEmbedded(EmbeddingPermissions))
        {
            throw new NotSupportedException(
                $"The license of font '{PostScriptName}' does not allow embedding it in documents.");
        }
    }

    /// <summary>The whole font file.</summary>
    public byte[] Data { get; }

    /// <summary>The PostScript name, cleaned so it can be used as a PDF name.</summary>
    public string PostScriptName { get; }

    /// <summary>Font units per em: all metrics below are in these units.</summary>
    public int UnitsPerEm { get; }

    public int GlyphCount { get; }

    public int Ascender { get; }

    public int Descender { get; }

    public int CapHeight { get; }

    /// <summary>The weight class: 400 is regular, 700 is bold.</summary>
    public int Weight { get; }

    public float ItalicAngle { get; }

    public bool IsItalic { get; }

    public bool IsFixedPitch { get; }

    public (int XMin, int YMin, int XMax, int YMax) BoundingBox { get; }

    /// <summary>The <c>fsType</c> flags from the OS/2 table that say how the font may be embedded.</summary>
    public int EmbeddingPermissions { get; }

    /// <summary>True when the font's license asks for the whole font to be embedded rather than a subset.</summary>
    public bool ForbidsSubsetting => (EmbeddingPermissions & 0x0100) != 0;

    /// <summary>Loads a font, checking that it is a TrueType font that may be embedded.</summary>
    /// <exception cref="NotSupportedException">The data is not a supported TrueType font.</exception>
    /// <exception cref="InvalidDataException">The font file is damaged.</exception>
    public static TrueTypeFont Parse(byte[] data) => new(data);

    /// <summary>The glyph for a Unicode code point, or 0 (the "missing glyph" box) when the font has none.</summary>
    public int GetGlyphId(int codePoint) => _glyphsByCodePoint.TryGetValue(codePoint, out var glyph) ? glyph : 0;

    /// <summary>The advance width of a glyph in font units.</summary>
    public int GetAdvanceWidth(int glyphId) =>
        // Glyphs after the last horizontal metric (often in monospaced fonts) reuse its advance width.
        _advanceWidths[Math.Min(glyphId, _advanceWidths.Length - 1)];

    /// <summary>The bytes of a glyph's outline in the glyf table (empty for glyphs without an outline).</summary>
    public ReadOnlySpan<byte> GetGlyphData(int glyphId)
    {
        var glyf = Table("glyf");
        var start = _glyphOffsets[glyphId];
        var end = _glyphOffsets[glyphId + 1];
        if (end < start || glyf + end > Data.Length)
        {
            throw new InvalidDataException($"The font is damaged: glyph {glyphId} lies outside the font.");
        }

        return Data.AsSpan(glyf + (int)start, (int)(end - start));
    }

    /// <summary>The raw bytes of a table, or an empty span when the font does not have it.</summary>
    public ReadOnlySpan<byte> GetTable(string tag) =>
        _tables.TryGetValue(tag, out var table) ? Data.AsSpan(table.Offset, table.Length) : ReadOnlySpan<byte>.Empty;

    private static bool CanBeEmbedded(int permissions)
    {
        // Bits 0-3 hold the usage permission. 2 means "restricted license embedding": the font must not
        // be embedded. Bit 9 (0x0200) means only bitmaps may be embedded, which does not apply to PDF.
        return (permissions & 0x000F) != 0x0002 && (permissions & 0x0200) == 0;
    }

    private Dictionary<string, TableRecord> ReadTableDirectory()
    {
        var count = ReadUInt16(4);
        var tables = new Dictionary<string, TableRecord>(count, StringComparer.Ordinal);

        for (var i = 0; i < count; i++)
        {
            var record = 12 + i * 16;
            CheckRange(record, 16);
            var tag = Encoding.ASCII.GetString(Data, record, 4);
            var offset = ReadUInt32(record + 8);
            var length = ReadUInt32(record + 12);
            if (offset + (long)length > Data.Length)
            {
                throw new InvalidDataException($"The font is damaged: table '{tag}' lies outside the file.");
            }

            tables[tag] = new TableRecord((int)offset, (int)length);
        }

        return tables;
    }

    private int Table(string tag) => _tables.TryGetValue(tag, out var table)
        ? table.Offset
        : throw new InvalidDataException($"The font is damaged or not a TrueType font: the '{tag}' table is missing.");

    private ushort[] ReadAdvanceWidths(int hmtx, int metricCount)
    {
        // Each horizontal metric is an advance width followed by a left side bearing.
        var widths = new ushort[metricCount];
        for (var i = 0; i < metricCount; i++)
        {
            widths[i] = ReadUInt16(hmtx + i * 4);
        }

        return widths;
    }

    private uint[] ReadGlyphOffsets(int loca, bool longOffsets)
    {
        var offsets = new uint[GlyphCount + 1];
        for (var i = 0; i <= GlyphCount; i++)
        {
            // Short offsets are stored divided by two.
            offsets[i] = longOffsets ? ReadUInt32(loca + i * 4) : ReadUInt16(loca + i * 2) * 2u;
        }

        return offsets;
    }

    private Dictionary<int, int> ReadCharacterMap(int cmap)
    {
        // Pick the best Unicode subtable: full Unicode (format 12) first, then the Basic Multilingual Plane (format 4).
        int? best = null;
        var bestScore = 0;
        var count = ReadUInt16(cmap + 2);

        for (var i = 0; i < count; i++)
        {
            var record = cmap + 4 + i * 8;
            var platform = ReadUInt16(record);
            var encoding = ReadUInt16(record + 2);
            var subtable = cmap + (int)ReadUInt32(record + 4);
            var format = ReadUInt16(subtable);

            var isUnicode = platform == 0 || (platform == 3 && (encoding == 1 || encoding == 10));
            var score = !isUnicode ? 0 : format switch
            {
                12 => 2,
                4 => 1,
                _ => 0,
            };

            if (score > bestScore)
            {
                (best, bestScore) = (subtable, score);
            }
        }

        if (best is not { } bestSubtable)
        {
            throw new NotSupportedException("The font has no Unicode character map, so text cannot be mapped to glyphs.");
        }

        return bestScore == 2 ? ReadFormat12(bestSubtable) : ReadFormat4(bestSubtable);
    }

    private Dictionary<int, int> ReadFormat4(int subtable)
    {
        var map = new Dictionary<int, int>();
        var segmentCount = ReadUInt16(subtable + 6) / 2;
        var endCodes = subtable + 14;
        var startCodes = endCodes + segmentCount * 2 + 2; // Skips the reserved padding word.
        var deltas = startCodes + segmentCount * 2;
        var rangeOffsets = deltas + segmentCount * 2;

        // Format 4 covers the 65 536 code points of the Basic Multilingual Plane; a valid map never visits
        // more. Stopping there keeps a crafted font with overlapping segments from making loading slow.
        const int MaxCodePoints = 0x10000;
        var visited = 0;

        for (var segment = 0; segment < segmentCount; segment++)
        {
            int start = ReadUInt16(startCodes + segment * 2);
            int end = ReadUInt16(endCodes + segment * 2);
            visited += Math.Max(0, end - start + 1);
            if (visited > MaxCodePoints)
            {
                throw new InvalidDataException("The font is damaged: its character map has overlapping ranges.");
            }

            int delta = ReadInt16(deltas + segment * 2);
            var rangeOffsetPosition = rangeOffsets + segment * 2;
            int rangeOffset = ReadUInt16(rangeOffsetPosition);

            for (var code = start; code <= end && code != 0xFFFF; code++)
            {
                int glyph;
                if (rangeOffset == 0)
                {
                    glyph = (code + delta) & 0xFFFF;
                }
                else
                {
                    // The offset is relative to its own position in the idRangeOffset array.
                    glyph = ReadUInt16(rangeOffsetPosition + rangeOffset + (code - start) * 2);
                    if (glyph != 0)
                    {
                        glyph = (glyph + delta) & 0xFFFF;
                    }
                }

                if (glyph != 0 && glyph < GlyphCount)
                {
                    map[code] = glyph;
                }
            }
        }

        return map;
    }

    private Dictionary<int, int> ReadFormat12(int subtable)
    {
        // Unicode has 0x110000 code points; a valid map never visits more. Stopping there keeps a
        // crafted font with huge, overlapping groups from making loading take minutes.
        const long MaxCodePoints = 0x110000;

        var map = new Dictionary<int, int>();
        var groupCount = ReadUInt32(subtable + 12);
        CheckRange(subtable + 16, (int)Math.Min(groupCount * 12L, int.MaxValue));
        var visited = 0L;

        for (var group = 0; group < groupCount; group++)
        {
            var record = subtable + 16 + group * 12;
            var start = ReadUInt32(record);
            var end = ReadUInt32(record + 4);
            var startGlyph = ReadUInt32(record + 8);
            if (end < start || end > 0x10FFFF)
            {
                throw new InvalidDataException("The font is damaged: its character map has an invalid range.");
            }

            // Only code points whose glyph exists in the font are useful; skip the rest of the group.
            if (startGlyph >= GlyphCount)
            {
                continue;
            }

            end = Math.Min(end, start + ((uint)GlyphCount - 1 - startGlyph));
            visited += end - start + 1;
            if (visited > MaxCodePoints)
            {
                throw new InvalidDataException("The font is damaged: its character map has overlapping ranges.");
            }

            for (var code = start; code <= end; code++)
            {
                var glyph = startGlyph + (code - start);
                if (glyph != 0)
                {
                    map[(int)code] = (int)glyph;
                }
            }
        }

        return map;
    }

    private string ReadPostScriptName()
    {
        const int PostScriptNameId = 6;
        string? name = null;

        if (_tables.TryGetValue("name", out var table))
        {
            var count = ReadUInt16(table.Offset + 2);
            var strings = table.Offset + ReadUInt16(table.Offset + 4);

            for (var i = 0; i < count && name is null; i++)
            {
                var record = table.Offset + 6 + i * 12;
                if (ReadUInt16(record + 6) != PostScriptNameId)
                {
                    continue;
                }

                var platform = ReadUInt16(record);
                var length = ReadUInt16(record + 8);
                var offset = strings + ReadUInt16(record + 10);
                CheckRange(offset, length);

                name = platform switch
                {
                    0 or 3 => Encoding.BigEndianUnicode.GetString(Data, offset, length),
                    1 => Encoding.ASCII.GetString(Data, offset, length),
                    _ => null,
                };
            }
        }

        // A PDF name may not contain spaces or delimiters; PostScript names should not either, but be safe.
        var cleaned = new string((name ?? string.Empty).Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray());
        return cleaned.Length > 0 ? cleaned : "EmbeddedFont";
    }

    private ushort ReadUInt16(int offset)
    {
        CheckRange(offset, 2);
        return BinaryPrimitives.ReadUInt16BigEndian(Data.AsSpan(offset));
    }

    private short ReadInt16(int offset)
    {
        CheckRange(offset, 2);
        return BinaryPrimitives.ReadInt16BigEndian(Data.AsSpan(offset));
    }

    private uint ReadUInt32(int offset)
    {
        CheckRange(offset, 4);
        return BinaryPrimitives.ReadUInt32BigEndian(Data.AsSpan(offset));
    }

    private int ReadInt32(int offset)
    {
        CheckRange(offset, 4);
        return BinaryPrimitives.ReadInt32BigEndian(Data.AsSpan(offset));
    }

    private void CheckRange(int offset, int length)
    {
        if (offset < 0 || offset + (long)length > Data.Length)
        {
            throw new InvalidDataException("The font is damaged: it ends unexpectedly.");
        }
    }

    private readonly record struct TableRecord(int Offset, int Length);
}

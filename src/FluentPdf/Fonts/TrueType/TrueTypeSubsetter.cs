using System.Buffers.Binary;
using System.Text;

namespace FluentPdf.Fonts.TrueType;

/// <summary>
/// Builds a smaller copy of a TrueType font that only contains the glyphs a document uses.
/// </summary>
/// <remarks>
/// Glyph ids are kept as they are: unused glyphs simply become empty. The PDF can therefore refer
/// to glyphs by their original ids, and the many glyph-indexed tables (such as <c>hmtx</c>) can be
/// copied unchanged. Only <c>glyf</c> and <c>loca</c> are rebuilt, which is where the size is.
/// </remarks>
internal static class TrueTypeSubsetter
{
    // The tables a PDF reader needs to draw the glyphs. The character map is not needed: the PDF
    // addresses glyphs by id. Hinting tables (cvt, fpgm, prep) are kept when present.
    private static readonly string[] CopiedTables = ["cvt ", "fpgm", "hhea", "hmtx", "maxp", "OS/2", "prep"];

    // Flags of a component in a composite glyph.
    private const int ArgumentsAreWords = 0x0001;
    private const int HasScale = 0x0008;
    private const int MoreComponents = 0x0020;
    private const int HasXYScale = 0x0040;
    private const int HasTwoByTwo = 0x0080;

    /// <summary>Creates a font file that contains the given glyphs (and the glyphs they are built from).</summary>
    public static byte[] Subset(TrueTypeFont font, IEnumerable<int> glyphIds)
    {
        var glyphs = CollectGlyphs(font, glyphIds);
        var (glyf, loca) = BuildGlyphTables(font, glyphs);

        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["glyf"] = glyf,
            ["loca"] = loca,
            ["head"] = BuildHead(font),
            ["post"] = BuildPost(font),
        };

        foreach (var tag in CopiedTables)
        {
            var table = font.GetTable(tag);
            if (!table.IsEmpty)
            {
                tables[tag] = table.ToArray();
            }
        }

        return WriteFontFile(tables);
    }

    /// <summary>
    /// The requested glyphs plus glyph 0 and every glyph a composite glyph refers to. Accented letters
    /// such as "å" are often composites of a base letter and an accent, so this step keeps them intact.
    /// </summary>
    internal static SortedSet<int> CollectGlyphs(TrueTypeFont font, IEnumerable<int> glyphIds)
    {
        var result = new SortedSet<int>();
        var pending = new Stack<int>(glyphIds.Append(0)); // Glyph 0 (the missing-glyph box) must always be there.

        while (pending.Count > 0)
        {
            var glyph = pending.Pop();
            if (glyph < 0 || glyph >= font.GlyphCount || !result.Add(glyph))
            {
                continue;
            }

            foreach (var component in GetComponents(font.GetGlyphData(glyph)))
            {
                if (!result.Contains(component))
                {
                    pending.Push(component);
                }
            }
        }

        return result;
    }

    private static List<int> GetComponents(ReadOnlySpan<byte> glyph)
    {
        var components = new List<int>();

        // A negative contour count marks a composite glyph; simple glyphs have no components.
        if (glyph.Length < 10 || BinaryPrimitives.ReadInt16BigEndian(glyph) >= 0)
        {
            return components;
        }

        var offset = 10; // Skips the contour count and the bounding box.
        int flags;
        do
        {
            if (offset + 4 > glyph.Length)
            {
                throw new InvalidDataException("The font is damaged: a composite glyph ends unexpectedly.");
            }

            flags = BinaryPrimitives.ReadUInt16BigEndian(glyph[offset..]);
            components.Add(BinaryPrimitives.ReadUInt16BigEndian(glyph[(offset + 2)..]));
            offset += 4;
            offset += (flags & ArgumentsAreWords) != 0 ? 4 : 2;
            offset += (flags & HasScale) != 0 ? 2 : (flags & HasXYScale) != 0 ? 4 : (flags & HasTwoByTwo) != 0 ? 8 : 0;
        }
        while ((flags & MoreComponents) != 0);

        return components;
    }

    private static (byte[] Glyf, byte[] Loca) BuildGlyphTables(TrueTypeFont font, SortedSet<int> glyphs)
    {
        using var glyf = new MemoryStream();
        var loca = new byte[(font.GlyphCount + 1) * 4]; // Long (32-bit) offsets.

        for (var glyph = 0; glyph < font.GlyphCount; glyph++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(loca.AsSpan(glyph * 4), (uint)glyf.Length);
            if (!glyphs.Contains(glyph))
            {
                continue; // An unused glyph becomes empty: its start and end offsets are equal.
            }

            var data = font.GetGlyphData(glyph);
            glyf.Write(data);
            glyf.Write(new byte[Padding(data.Length)]);
        }

        BinaryPrimitives.WriteUInt32BigEndian(loca.AsSpan(font.GlyphCount * 4), (uint)glyf.Length);
        return (glyf.ToArray(), loca);
    }

    private static byte[] BuildHead(TrueTypeFont font)
    {
        var head = font.GetTable("head").ToArray();
        BinaryPrimitives.WriteUInt32BigEndian(head.AsSpan(8), 0); // checkSumAdjustment: set once the file is complete.
        BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), 1); // indexToLocFormat: the new loca uses long offsets.
        return head;
    }

    private static byte[] BuildPost(TrueTypeFont font)
    {
        // Version 3 of the post table has the same header but no glyph names, which are not needed.
        var post = new byte[32];
        var original = font.GetTable("post");
        if (original.Length >= 32)
        {
            original[..32].CopyTo(post);
        }

        BinaryPrimitives.WriteUInt32BigEndian(post, 0x00030000);
        return post;
    }

    private static byte[] WriteFontFile(SortedDictionary<string, byte[]> tables)
    {
        var count = tables.Count;
        var entrySelector = (int)Math.Log2(count);
        var searchRange = (1 << entrySelector) * 16;

        var directorySize = 12 + count * 16;
        var file = new byte[directorySize + tables.Values.Sum(table => table.Length + Padding(table.Length))];
        var span = file.AsSpan();

        BinaryPrimitives.WriteUInt32BigEndian(span, 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(span[4..], (ushort)count);
        BinaryPrimitives.WriteUInt16BigEndian(span[6..], (ushort)searchRange);
        BinaryPrimitives.WriteUInt16BigEndian(span[8..], (ushort)entrySelector);
        BinaryPrimitives.WriteUInt16BigEndian(span[10..], (ushort)(count * 16 - searchRange));

        var record = 12;
        var offset = directorySize;
        var headOffset = 0;

        foreach (var (tag, table) in tables)
        {
            Encoding.ASCII.GetBytes(tag, span[record..]);
            BinaryPrimitives.WriteUInt32BigEndian(span[(record + 4)..], Checksum(table));
            BinaryPrimitives.WriteUInt32BigEndian(span[(record + 8)..], (uint)offset);
            BinaryPrimitives.WriteUInt32BigEndian(span[(record + 12)..], (uint)table.Length);
            table.CopyTo(span[offset..]);

            if (tag == "head")
            {
                headOffset = offset;
            }

            record += 16;
            offset += table.Length + Padding(table.Length);
        }

        // The head table stores a value that makes the checksum of the whole file a fixed number.
        BinaryPrimitives.WriteUInt32BigEndian(span[(headOffset + 8)..], unchecked(0xB1B0AFBA - Checksum(file)));
        return file;
    }

    /// <summary>The TrueType checksum: the sum of the data as big-endian 32-bit numbers, zero-padded.</summary>
    internal static uint Checksum(ReadOnlySpan<byte> data)
    {
        uint sum = 0;
        var i = 0;
        for (; i + 4 <= data.Length; i += 4)
        {
            sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(data[i..]));
        }

        if (i < data.Length)
        {
            Span<byte> last = stackalloc byte[4];
            last.Clear();
            data[i..].CopyTo(last);
            sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(last));
        }

        return sum;
    }

    private static int Padding(int length) => (4 - length % 4) % 4;
}

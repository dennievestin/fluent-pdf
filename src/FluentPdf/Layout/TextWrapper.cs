using System.Globalization;
using System.Text;
using FluentPdf.Fonts;

namespace FluentPdf.Layout;

/// <summary>Breaks text into lines that fit a given width.</summary>
internal static class TextWrapper
{
    /// <summary>
    /// Wraps <paramref name="text"/> at spaces so that no line is wider than <paramref name="maxWidth"/>.
    /// Line breaks in the text are kept. A word too long for a line is split across lines.
    /// </summary>
    public static IReadOnlyList<string> Wrap(string text, TextStyle style, float maxWidth)
    {
        var font = style.ResolveFont();
        var lines = new List<string>();

        foreach (var paragraph in text.ReplaceLineEndings("\n").Split('\n'))
        {
            WrapParagraph(paragraph, font, style.Size, maxWidth, lines);
        }

        return lines;
    }

    /// <summary>
    /// Splits <paramref name="text"/> into words and measures them once, so that the line count at many
    /// different widths can be worked out quickly with <see cref="CountLines"/>.
    /// </summary>
    public static MeasuredText Prepare(string text, TextStyle style)
    {
        var font = style.ResolveFont();
        var spaceWidth = font.MeasureWidth(" ", style.Size);
        var paragraphs = text.ReplaceLineEndings("\n").Split('\n')
            .Select(paragraph => paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToArray();
        var widths = paragraphs
            .Select(words => words.Select(word => font.MeasureWidth(word, style.Size)).ToArray())
            .ToArray();

        var min = 0f;
        var max = 0f;
        foreach (var wordWidths in widths)
        {
            // Add up a line the way WrapParagraph does, so the widest line is measured with its arithmetic.
            var lineWidth = 0f;
            for (var i = 0; i < wordWidths.Length; i++)
            {
                if (i == 0)
                {
                    lineWidth = wordWidths[0];
                }
                else
                {
                    lineWidth += spaceWidth + wordWidths[i];
                }

                min = Math.Max(min, wordWidths[i]);
            }

            max = Math.Max(max, lineWidth);
        }

        return new MeasuredText(paragraphs, widths, spaceWidth, font, style.Size, style.LineHeightInPoints, min, max);
    }

    /// <summary>
    /// The number of lines <see cref="Wrap"/> produces at <paramref name="maxWidth"/>, and how many words it
    /// has to break, without building the lines.
    /// </summary>
    public static (int Lines, int BrokenWords) CountLines(MeasuredText text, float maxWidth)
    {
        var lines = 0;
        var broken = 0;
        for (var p = 0; p < text.Words.Length; p++)
        {
            var words = text.Words[p];
            var widths = text.WordWidths[p];
            if (words.Length == 0)
            {
                lines++;
                continue;
            }

            // Mirrors WrapParagraph step by step, including its floating-point arithmetic.
            var lineOpen = false;
            var lineWidth = 0f;
            for (var i = 0; i < words.Length; i++)
            {
                var wordWidth = widths[i];
                if (lineOpen && lineWidth + text.SpaceWidth + wordWidth <= maxWidth)
                {
                    lineWidth += text.SpaceWidth + wordWidth;
                    continue;
                }

                if (lineOpen)
                {
                    lines++;
                }

                lineOpen = true;
                if (wordWidth <= maxWidth)
                {
                    lineWidth = wordWidth;
                    continue;
                }

                var pieces = BreakLongWord(words[i], text.Font, text.FontSize, maxWidth);
                broken++;
                lines += pieces.Count - 1;
                lineWidth = text.Font.MeasureWidth(pieces[^1], text.FontSize);
            }

            lines++;
        }

        return (lines, broken);
    }

    private static void WrapParagraph(string paragraph, FontFace font, float fontSize, float maxWidth, List<string> lines)
    {
        var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            lines.Add(string.Empty); // An empty line in the text stays an empty line.
            return;
        }

        var spaceWidth = font.MeasureWidth(" ", fontSize);
        var line = new StringBuilder();
        var lineWidth = 0f;

        foreach (var word in words)
        {
            var wordWidth = font.MeasureWidth(word, fontSize);

            if (line.Length > 0 && lineWidth + spaceWidth + wordWidth <= maxWidth)
            {
                line.Append(' ').Append(word);
                lineWidth += spaceWidth + wordWidth;
                continue;
            }

            if (line.Length > 0)
            {
                lines.Add(line.ToString());
                line.Clear();
            }

            if (wordWidth <= maxWidth)
            {
                line.Append(word);
                lineWidth = wordWidth;
                continue;
            }

            // The word is wider than a whole line: split it, keeping the last piece open for more words.
            var pieces = BreakLongWord(word, font, fontSize, maxWidth);
            lines.AddRange(pieces.Take(pieces.Count - 1));
            line.Append(pieces[^1]);
            lineWidth = font.MeasureWidth(pieces[^1], fontSize);
        }

        lines.Add(line.ToString());
    }

    private static List<string> BreakLongWord(string word, FontFace font, float fontSize, float maxWidth)
    {
        // Break between text elements (what a reader sees as one character), never inside a surrogate
        // pair or between a letter and its combining accent.
        var pieces = new List<string>();
        var start = 0;
        while (start < word.Length)
        {
            // Always take at least one character so a very narrow column still makes progress.
            var length = StringInfo.GetNextTextElementLength(word, start);
            while (start + length < word.Length)
            {
                var next = length + StringInfo.GetNextTextElementLength(word, start + length);
                if (font.MeasureWidth(word.Substring(start, next), fontSize) > maxWidth)
                {
                    break;
                }

                length = next;
            }

            pieces.Add(word.Substring(start, length));
            start += length;
        }

        return pieces;
    }
}

/// <summary>Text split into words with their widths: everything needed to count its lines at any width.</summary>
/// <param name="Words">The words of each paragraph (each line of the text as written).</param>
/// <param name="WordWidths">The width of each word, in the same layout.</param>
/// <param name="SpaceWidth">The width of a space.</param>
/// <param name="Font">The font face, for breaking words that are wider than a line.</param>
/// <param name="FontSize">The font size in points.</param>
/// <param name="LineHeight">The height of one line in points.</param>
/// <param name="Min">The longest word: the narrowest width that needs no broken words.</param>
/// <param name="Max">The widest line when nothing wraps.</param>
internal sealed record MeasuredText(
    string[][] Words,
    float[][] WordWidths,
    float SpaceWidth,
    FontFace Font,
    float FontSize,
    float LineHeight,
    float Min,
    float Max)
{
    /// <summary>True when there is no text at all.</summary>
    public bool IsEmpty => Max <= 0;
}

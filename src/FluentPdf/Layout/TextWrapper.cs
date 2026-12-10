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

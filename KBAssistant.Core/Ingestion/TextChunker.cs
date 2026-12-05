using System.Text;

namespace KBAssistant.Core.Ingestion;

/// <summary>Paragraph-aware chunker with character overlap between consecutive chunks.</summary>
public static class TextChunker
{
    public static IReadOnlyList<string> Chunk(string text, int maxChars, int overlapChars)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChars, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(overlapChars);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(overlapChars, maxChars);

        var units = text
            .Replace("\r\n", "\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(p => SplitLongParagraph(p, maxChars - overlapChars));

        var chunks = new List<string>();
        var current = new StringBuilder();

        foreach (var unit in units)
        {
            if (current.Length > 0 && current.Length + unit.Length + 2 > maxChars)
            {
                var finished = current.ToString();
                chunks.Add(finished);
                current.Clear().Append(OverlapTail(finished, overlapChars));
            }

            if (current.Length > 0)
            {
                current.Append("\n\n");
            }

            current.Append(unit);
        }

        if (current.Length > 0 && (chunks.Count == 0 || current.Length > overlapChars))
        {
            chunks.Add(current.ToString());
        }

        return chunks;
    }

    private static IEnumerable<string> SplitLongParagraph(string paragraph, int limit)
    {
        if (paragraph.Length <= limit)
        {
            yield return paragraph;
            yield break;
        }

        var piece = new StringBuilder();
        foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (piece.Length > 0 && piece.Length + word.Length + 1 > limit)
            {
                yield return piece.ToString();
                piece.Clear();
            }

            if (piece.Length > 0)
            {
                piece.Append(' ');
            }

            piece.Append(word);
        }

        if (piece.Length > 0)
        {
            yield return piece.ToString();
        }
    }

    private static string OverlapTail(string chunk, int overlapChars)
    {
        if (overlapChars == 0 || chunk.Length <= overlapChars)
        {
            return string.Empty;
        }

        var tail = chunk[^overlapChars..];
        var firstSpace = tail.IndexOf(' ');
        return firstSpace >= 0 ? tail[(firstSpace + 1)..] : tail;
    }
}

using System.Globalization;
using System.Text.RegularExpressions;

namespace DuckbillTweak.Core.Text;

/// <summary>Display-only wrapping with caller-supplied font measurements; no UI or game dependencies.</summary>
public static class ReadableTextWrap
{
    private static readonly Regex Phrases = new(
        @"\S*할[ \t]+수[ \t]+없습니다[.!?…]?|\S+[ \t]+(?:없습니다|주세요)[.!?…]?|아이템[ \t]+레벨|item[ \t]+level|(?:please[ \t]+)?try[ \t]+again(?:[ \t]+shortly)?[.!?…]?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static float MinimumWidth(string text, Func<string, float> measure, IReadOnlyList<string>? keepTogether = null)
    {
        float width = 0;
        foreach (var paragraph in Paragraphs(text))
        {
            var start = 0;
            foreach (var end in Breaks(paragraph, keepTogether))
            {
                var token = paragraph[start..end];
                width = Math.Max(width, measure(start == 0 ? token.TrimEnd(' ', '\t') : token.Trim(' ', '\t')));
                start = end;
            }
        }
        return width;
    }

    public static string Wrap(string text, float width, Func<string, float> measure, IReadOnlyList<string>? keepTogether = null)
    {
        if (string.IsNullOrEmpty(text) || !float.IsFinite(width) || width <= 0) return text;
        return string.Join('\n', Paragraphs(text).Select(p => WrapParagraph(p, width, measure, keepTogether)));
    }

    private static string[] Paragraphs(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

    private static List<int> Breaks(string text, IReadOnlyList<string>? keepTogether)
    {
        var breaks = new List<int>();
        var seenText = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is ' ' or '\t')
            {
                while (i + 1 < text.Length && text[i + 1] is (' ' or '\t')) i++;
                if (seenText) breaks.Add(i + 1);
            }
            else
            {
                seenText = true;
                var numeric = i > 0 && i + 1 < text.Length && char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1]);
                // Slashes inside ratios/URLs are part of the token; spaced separators have natural breaks.
                if (text[i] is ('|' or '·') || (text[i] == ',' && !numeric)) breaks.Add(i + 1);
            }
        }
        if (breaks.Count == 0 || breaks[^1] != text.Length) breaks.Add(text.Length);
        // Keep standalone punctuation with the preceding word rather than starting a line with it.
        breaks.RemoveAll(at => at < text.Length && text[at] is ('/' or '|' or '·' or ',') &&
            (at + 1 == text.Length || text[at + 1] is (' ' or '\t')));
        foreach (Match match in Phrases.Matches(text))
            breaks.RemoveAll(at => at > match.Index && at < match.Index + match.Length);
        foreach (var phrase in keepTogether ?? [])
        {
            if (string.IsNullOrEmpty(phrase)) continue;
            var start = 0;
            while (start < text.Length)
            {
                var at = text.IndexOf(phrase, start, StringComparison.Ordinal);
                if (at < 0) break;
                breaks.RemoveAll(end => end > at && end < at + phrase.Length);
                start = at + phrase.Length;
            }
        }
        return breaks;
    }

    private static string WrapParagraph(string text, float width, Func<string, float> measure, IReadOnlyList<string>? keepTogether)
    {
        if (text.Length == 0 || measure(text) <= width) return text;
        var breaks = Breaks(text, keepTogether);
        var lines = new List<(int Start, int End)>();
        var start = 0;
        while (start < text.Length)
        {
            var end = start;
            foreach (var candidate in breaks)
            {
                if (candidate <= start) continue;
                if (measure(text[start..candidate].TrimEnd(' ', '\t')) > width) break;
                end = candidate;
            }
            if (end == start)
            {
                // The caller expands to MinimumWidth up to the viewport. Only an over-wide token
                // reaches this fallback; split at Unicode text elements, never inside a surrogate/mark.
                var tokenEnd = breaks.First(at => at > start);
                var token = text[start..tokenEnd];
                var elements = StringInfo.ParseCombiningCharacters(token);
                end = start + (elements.Length > 1 ? elements[1] : token.Length);
                for (var i = 1; i <= elements.Length; i++)
                {
                    var length = i == elements.Length ? token.Length : elements[i];
                    if (measure(token[..length].TrimEnd(' ', '\t')) > width) break;
                    end = start + length;
                }
            }
            lines.Add((start, end));
            start = end;
            while (start < text.Length && text[start] is (' ' or '\t')) start++;
        }
        if (lines.Count >= 2)
        {
            var last = lines[^1];
            var tail = text[last.Start..last.End].Trim();
            if (!tail.Any(char.IsWhiteSpace) && StringInfo.ParseCombiningCharacters(tail).Length <= 6)
            {
                var previous = lines[^2];
                var moved = breaks.LastOrDefault(at => at > previous.Start && at < previous.End);
                if (moved > previous.Start && measure(text[moved..last.End].Trim()) <= width)
                {
                    lines[^2] = (previous.Start, moved);
                    lines[^1] = (moved, last.End);
                }
            }
        }
        return string.Join('\n', lines.Select(line => text[line.Start..line.End].TrimEnd(' ', '\t')));
    }
}

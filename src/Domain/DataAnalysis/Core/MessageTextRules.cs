using System.Globalization;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The single source for what counts as a question, shouting or stretching, and for what a message ends with.</summary>
internal static class MessageTextRules
{
    private const int StretchedLetterRun = 3;

    public static bool IsQuestion(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Contains('?');

    /// <summary>One letter three times in a row, in the same case.</summary>
    public static bool IsStretching(string text)
    {
        int run = 0;
        char previous = default;
        foreach (var character in text)
        {
            if (!char.IsLetter(character))
                run = 0;
            else if (character == previous)
                run++;
            else
                run = 1;

            if (run == StretchedLetterRun)
                return true;

            previous = character;
        }

        return false;
    }

    public static bool IsShouting(string text)
    {
        if (text.Length < StatisticsConstants.Writing.ShoutingMinMessageLength)
            return false;

        int letters = 0;
        int upper = 0;
        foreach (var character in text)
        {
            if (!char.IsLetter(character))
                continue;
            letters++;
            if (char.IsUpper(character))
                upper++;
        }

        return letters > 0 && (double)upper / letters > StatisticsConstants.Writing.ShoutingUppercaseThreshold;
    }

    // Many messages end in a mark nobody sees: a direction or joiner mark, or the selector that draws ❤ as an emoji.
    // A grapheme keeps an emoji whole: a keycap emoji would otherwise end in its bare enclosing mark U+20E3.
    public static string? LastVisibleGrapheme(string text)
    {
        int end = text.Length;
        while (end > 0 && (char.IsWhiteSpace(text[end - 1]) || IsInvisibleMark(text[end - 1])))
            end--;
        if (end == 0)
            return null;

        var visible = text.AsSpan(0, end);
        int start = 0, length;
        while (start + (length = StringInfo.GetNextTextElementLength(visible[start..])) < end)
            start += length;

        return visible[start..].ToString();
    }

    private static bool IsInvisibleMark(char ch) =>
        CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.Format || ch is >= '\uFE00' and <= '\uFE0F';
}

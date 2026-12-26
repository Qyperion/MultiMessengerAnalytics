using System.Globalization;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

public static class TextPreview
{
    public const int MaxLength = 100;

    public static string Of(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        return Shorten(text.ReplaceLineEndings(" ").Trim(), MaxLength);
    }

    /// <param name="maxLength">In UTF-16 units, the ellipsis not counted. The cut falls between text elements, so an
    /// emoji, a letter with its combining marks or a joined emoji sequence is kept whole or dropped whole.</param>
    public static string Shorten(string text, int maxLength)
    {
        if (text.Length <= maxLength)
            return text;

        int cut = 0;
        while (cut < text.Length)
        {
            int next = cut + StringInfo.GetNextTextElementLength(text, cut);
            if (next > maxLength)
                break;
            cut = next;
        }

        return text[..cut] + "…";
    }
}

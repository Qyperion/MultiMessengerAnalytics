namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Every chip grid shares the scale, so panels side by side read alike.</summary>
public static class EmojiChip
{
    public const int MinGlyphPx = 22;
    public const int MaxGlyphPx = 44;

    public static int GlyphSizePx(int count, int maxCount)
    {
        double ratio = maxCount > 0 ? (double)count / maxCount : 0;
        return (int)Math.Round(MinGlyphPx + ratio * (MaxGlyphPx - MinGlyphPx), MidpointRounding.ToEven);
    }
}

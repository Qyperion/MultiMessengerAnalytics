namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

/// <summary>The dimensions of a <see cref="StylometricFingerprint"/>, in its order.</summary>
public enum StyleDimension
{
    MeanMessageLength,
    MeanSentenceLength,
    Uppercase,
    Commas,
    VocabularyRichness,
    EmojiMessages,
    MultiPunctuation,
    Shouting,
}

public static class StyleDimensionExtensions
{
    extension(StyleDimension dimension)
    {
        public bool IsPercent => dimension is StyleDimension.Uppercase or StyleDimension.Commas
            or StyleDimension.EmojiMessages or StyleDimension.MultiPunctuation or StyleDimension.Shouting;
    }
}

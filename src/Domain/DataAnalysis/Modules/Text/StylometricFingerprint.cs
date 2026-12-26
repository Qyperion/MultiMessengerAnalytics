using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public sealed class StylometricFingerprint
{
    public IReadOnlyList<StylometricDimension> Dimensions { get; }

    public StylometricFingerprint(
        CountStatistics count,
        MessagesPattern pattern,
        WordsStatistics words)
    {
        Dimensions = BuildDimensions(count, pattern, words);
    }

    private static IReadOnlyList<StylometricDimension> BuildDimensions(
        CountStatistics count,
        MessagesPattern pattern,
        WordsStatistics words)
    {
        return
        [
            BuildDimension(
                StyleDimension.MeanMessageLength,
                "Average message length",
                count.MeanMessageLength,
                StatisticsConstants.Stylometry.MeanMessageLengthLogOffset,
                StatisticsConstants.Stylometry.MeanMessageLengthTypicalLogSpread),
            BuildDimension(
                StyleDimension.MeanSentenceLength,
                "Average sentence length",
                pattern.MeanSentenceLength,
                StatisticsConstants.Stylometry.MeanSentenceLengthLogOffset,
                StatisticsConstants.Stylometry.MeanSentenceLengthTypicalLogSpread),
            BuildDimension(
                StyleDimension.Uppercase,
                "Uppercase chars %",
                pattern.TotalCharsCaseInfo.UppercaseCharsRatio * 100.0,
                StatisticsConstants.Stylometry.UppercaseLogOffset,
                StatisticsConstants.Stylometry.UppercaseTypicalLogSpread),
            BuildDimension(
                StyleDimension.Commas,
                "Commas %",
                pattern.CommasFraction * 100.0,
                StatisticsConstants.Stylometry.CommasLogOffset,
                StatisticsConstants.Stylometry.CommasTypicalLogSpread),
            BuildDimension(
                StyleDimension.VocabularyRichness,
                "Vocabulary richness",
                count.VocabularyRichness,
                StatisticsConstants.Stylometry.VocabularyRichnessLogOffset,
                StatisticsConstants.Stylometry.VocabularyRichnessTypicalLogSpread),
            BuildDimension(
                StyleDimension.EmojiMessages,
                "Emoji messages %",
                words.MessagesWithEmojiPercentage,
                StatisticsConstants.Stylometry.EmojiMessagesLogOffset,
                StatisticsConstants.Stylometry.EmojiMessagesTypicalLogSpread),
            BuildDimension(
                StyleDimension.MultiPunctuation,
                "Multi-punctuation messages %",
                pattern.Fingerprint.MultiPunctuationMessagesPercentage,
                StatisticsConstants.Stylometry.MultiPunctuationLogOffset,
                StatisticsConstants.Stylometry.MultiPunctuationTypicalLogSpread),
            BuildDimension(
                StyleDimension.Shouting,
                "Shouting messages %",
                pattern.ShoutingMessagesPercentage,
                StatisticsConstants.Stylometry.ShoutingLogOffset,
                StatisticsConstants.Stylometry.ShoutingTypicalLogSpread),
        ];
    }

    private static StylometricDimension BuildDimension(
        StyleDimension dimension, string label, double? raw, double logOffset, double typicalLogSpread) => new()
        {
            Dimension = dimension,
            DisplayLabel = label,
            RawValue = raw,
            LogOffset = logOffset,
            TypicalLogSpread = typicalLogSpread,
        };
}

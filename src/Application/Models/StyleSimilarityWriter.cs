using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants.Stylometry;

namespace MultiMessengerAnalytics.Application.Models;

public static class StyleSimilarityWriter
{
    private const int MostDifferentDimensionsCount = 2;

    public static string NoFingerprintText =>
        $"No one wrote {NumberFormat.Integer(StatisticsConstants.TextHabits.MinTextMessagesForShare)} text messages to fingerprint.";

    public static string BlankMembersNote(string participantNoun) =>
        $"A {participantNoun.ToLowerInvariant()} with fewer than " +
        $"{NumberFormat.Integer(StatisticsConstants.TextHabits.MinTextMessagesForShare)} text messages is left blank.";

    public const string MethodNote =
        "Each dimension is compared against how much it usually differs between people in messenger chats.";

    public static string VerdictHint =>
        $"From {ThresholdPercent(VerySimilarFrom)} very similar, from {ThresholdPercent(SimilarFrom)} similar, from " +
        $"{ThresholdPercent(NoticeablyDifferentFrom)} noticeably different, below that very different.";

    public static string MembersLeftOutNote =>
        $"Members with fewer than {NumberFormat.Integer(StatisticsConstants.Stylometry.MinTextMessagesPerSide)} text " +
        "messages are left out of the pairs.";

    /// <summary>The radar cannot leave a point out of a shape, so a value a drawn member does not have sits at the center
    /// like a zero. Text without a letter has no share of capitals; a member without any text is not drawn at all.</summary>
    public static string? RadarGapsNote(IReadOnlyList<FingerprintRadarPoint> points, IReadOnlyList<FingerprintUser> drawn)
    {
        var gaps = points
            .Select(point => (Point: point, Names: drawn.Where(user => !point.RawValueByUser.ContainsKey(user.Name)).Select(user => user.Name).ToList()))
            .Where(gap => gap.Names.Count > 0)
            .ToList();
        if (gaps.Count == 0)
            return null;

        int missingPoints = gaps.Sum(gap => gap.Names.Count);
        return $"{string.Join("; ", gaps.Select(gap => GapClause(gap.Point, gap.Names)))}: the radar can only draw " +
               $"{(missingPoints == 1 ? "that point" : "those points")} at the center.";
    }

    private static string GapClause(FingerprintRadarPoint point, IReadOnlyList<string> names)
    {
        bool one = names.Count == 1;
        string who = TextList.JoinWithAnd(names);
        string hasNo = $"{(one ? "has" : "have")} no {MidSentence(point.DimensionLabel)}";
        return point.Dimension == StyleDimension.Uppercase
            ? $"{who} {(one ? "writes" : "write")} no letter, so {hasNo}"
            : $"{who} {hasNo}";
    }

    private static string CloseFrom => NumberFormat.WholePercent(StatisticsConstants.Stylometry.CloseDimensionScore);

    public static string MethodDetails(int dimensionsCount) =>
        "On a log scale, equal values score 100% and two typical spreads apart 0%; similarity averages the " +
        $"{dimensionsCount} scores, leaving out a dimension either side lacks, and from {CloseFrom} a dimension counts as close.";

    public static string VerdictOf(double score) => score switch
    {
        >= VerySimilarFrom => "very similar",
        >= SimilarFrom => "similar",
        >= NoticeablyDifferentFrom => "noticeably different",
        _ => "very different",
    };

    public static string CloseDimensions(StyleSimilarity similarity) =>
        $"{similarity.CloseDimensionsCount} of {similarity.DimensionScores.Count}";

    public static string Insight(SimilarityRow pair)
    {
        var similarity = pair.Similarity;
        var headline = $"{pair.UserA} and {pair.UserB} write in a {VerdictOf(similarity.Score)} style: " +
                       $"{NumberFormat.Percent(similarity.Score)} similarity, " +
                       $"close on {CloseDimensions(similarity)} dimensions.";
        return $"{headline} {DifferenceSentence(pair)}";
    }

    /// <summary>A group names only the most any member below the threshold wrote: a list of every member reads as a wall.</summary>
    public static string NoPairs(IReadOnlyList<FingerprintMember> members, string participantNoun, bool isGroup)
    {
        var tooFew = members.Where(member => !StyleSimilarity.HasEnoughText(member.Statistics)).ToList();
        if (members.Count < 2 || tooFew.Count == 0)
            return $"Need at least two {participantNoun.ToLowerInvariant()}s to compare styles.";

        string threshold = NumberFormat.Integer(StatisticsConstants.Stylometry.MinTextMessagesPerSide);
        if (isGroup)
        {
            string most = NumberFormat.Integer(tooFew.Max(member => member.Statistics.CountStatistics.TextMessagesCount));
            return members.Except(tooFew).FirstOrDefault() is { } only
                ? $"Only {only.User.Name} wrote {threshold} text messages (the next most: {most})."
                : $"No member wrote {threshold} text messages (the most: {most}).";
        }

        var tooFewTexts = tooFew.Select(member =>
            $"{member.User.Name} wrote {NumberFormat.Integer(member.Statistics.CountStatistics.TextMessagesCount)}");
        return $"Too few text messages to compare styles: each side needs at least {threshold} ({TextList.JoinWithAnd([.. tooFewTexts])}).";
    }

    private static string DifferenceSentence(SimilarityRow pair)
    {
        var scores = pair.Similarity.DimensionScores;
        if (scores.All(dimension => dimension.IsClose))
            return "They are close on every dimension.";

        var mostDifferent = scores
            .Where(dimension => !dimension.IsClose)
            .OrderBy(dimension => dimension.Score)
            .Take(MostDifferentDimensionsCount)
            .Select(dimension =>
                $"{MidSentence(dimension.DisplayLabel)} ({DescribeGap(dimension, pair)}, {NumberFormat.WholePercent(dimension.Score)} close)");
        return $"They differ most — compared with how much people usually differ — in {string.Join(" and ", mostDifferent)}.";
    }

    private static string MidSentence(string label) => char.ToLowerInvariant(label[0]) + label[1..];

    private static string DescribeGap(StyleDimensionScore dimension, SimilarityRow pair)
    {
        double higher = Math.Max(dimension.RawValueA, dimension.RawValueB);
        double lower = Math.Min(dimension.RawValueA, dimension.RawValueB);
        if (lower <= 0 && higher > 0)
            return $"only {(dimension.RawValueA > dimension.RawValueB ? pair.UserA : pair.UserB)} uses it";

        return NumberFormat.Times(higher, lower);
    }

    // As VerdictOf compares: a threshold between two whole percents keeps its decimal instead of rounding to either.
    private static string ThresholdPercent(double fraction) => $"{NumberFormat.UpToOneDecimal(fraction * 100)}%";
}

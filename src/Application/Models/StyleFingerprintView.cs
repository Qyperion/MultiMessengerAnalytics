using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record FingerprintUser(string Name, string Color);

public sealed record FingerprintMember(string Id, FingerprintUser User, UserMessagesStatistics Statistics);

public sealed class StyleFingerprintView
{
    private const string NotComparable = Placeholder.Missing;

    private const string SpreadHint = "How many times the highest member's value is the lowest one's.";

    public StyleFingerprintView(IReadOnlyList<FingerprintMember> members, bool mostSimilarFirst)
    {
        Members = members;
        Users = [.. members.Select(member => member.User)];
        UserNames = [.. Users.Select(user => user.Name)];
        Points = BuildPoints(members);
        var rows = BuildSimilarityRows(members);
        SimilarityRows = mostSimilarFirst ? [.. rows.OrderByDescending(row => row.Similarity.Score)] : rows;
    }

    public IReadOnlyList<FingerprintMember> Members { get; }

    public IReadOnlyList<FingerprintUser> Users { get; }

    public IReadOnlyList<string> UserNames { get; }

    public IReadOnlyList<FingerprintRadarPoint> Points { get; }

    public IReadOnlyList<SimilarityRow> SimilarityRows { get; }

    public bool HasData => Points.Any(point => point.RawValueByUser.Count > 0);

    public bool HasMembersWithTooLittleText => Members.Any(member => !StyleSimilarity.HasEnoughText(member.Statistics));

    /// <summary>A share of a handful of messages would stretch every scale, so such a member's values stay blank.</summary>
    public bool HasBlankMembers => Members.Any(member => !HasEnoughTextForValues(member));

    private static bool HasEnoughTextForValues(FingerprintMember member) =>
        member.Statistics.CountStatistics.TextMessagesCount >= StatisticsConstants.TextHabits.MinTextMessagesForShare;

    public IReadOnlyList<FingerprintRadarPoint> PointsOf(IReadOnlySet<StyleDimension> dimensions) =>
        [.. Points.Where(point => dimensions.Contains(point.Dimension))];

    public IReadOnlyList<FingerprintRadarPoint> LeaderRelativePointsOf(IReadOnlySet<StyleDimension> dimensions) =>
    [
        .. PointsOf(dimensions).Select(point =>
        {
            double max = point.HighestRawValue;
            var relative = point.RawValueByUser.ToDictionary(
                entry => entry.Key,
                entry => max > 0 ? entry.Value / max : 0.0);
            return point with { ValueByUser = relative };
        }),
    ];

    /// <summary>A member with no value on any of the points has no shape to draw.</summary>
    public IReadOnlyList<FingerprintUser> UsersWithValuesIn(IReadOnlyList<FingerprintRadarPoint> points) =>
        [.. Users.Where(user => points.Any(point => point.RawValueByUser.ContainsKey(user.Name)))];

    public StyleParallels Parallels() => new(
        [.. Points.Select(point => new StyleParallelAxis(point.Dimension, point.DimensionLabel))],
        [
            .. Members.Where(HasEnoughTextForValues).Select(member =>
            {
                var values = member.Statistics.StylometricFingerprint.Dimensions.Take(Points.Count).Select(dimension => dimension.RawValue).ToList();
                return new StyleParallelLine(
                    member.User.Name,
                    member.User.Color,
                    values,
                    [.. values.Select((value, index) => ValueLine(Points[index], value))]);
            }),
        ]);

    private static string ValueLine(FingerprintRadarPoint point, double? value) =>
        point.Unit is { } unit && value is not null
            ? $"{point.DimensionLabel}: {point.FormatRaw(value)} {unit}"
            : $"{point.DimensionLabel}: {point.FormatRaw(value)}";

    public bool ShowsSpread => UserNames.Count > 2;

    public string ComparisonTitle => ShowsSpread ? "Spread" : ParticipantRatio.ColumnTitle;

    public string ComparisonHint => UserNames.Count switch
    {
        < 2 => string.Empty,
        2 => ParticipantRatio.Hint(UserNames[0], UserNames[1]),
        _ => SpreadHint,
    };

    public string FormatComparison(FingerprintRadarPoint point)
    {
        if (UserNames.Count < 2)
            return NotComparable;

        if (!ShowsSpread)
            return point.GetRaw(UserNames[0]) is { } first && point.GetRaw(UserNames[1]) is { } second
                ? ParticipantRatio.Of(first, second)
                : NotComparable;

        var values = point.RawValueByUser.Values.ToList();
        if (values.Count < 2)
            return NotComparable;

        var lowest = values.Min();
        return lowest > 0 ? NumberFormat.Times(values.Max() / lowest) : NotComparable;
    }

    private StyleSimilarity? TwoUserSimilarity =>
        UserNames.Count == 2 && SimilarityRows is [var pair] ? pair.Similarity : null;

    public bool HasCloseness => TwoUserSimilarity is not null;

    public string FormatCloseness(FingerprintRadarPoint point) =>
        TwoUserSimilarity?.DimensionScores.FirstOrDefault(dimension => dimension.Dimension == point.Dimension) is { } score
            ? NumberFormat.Percent(score.Score)
            : NotComparable;

    private static List<FingerprintRadarPoint> BuildPoints(IReadOnlyList<FingerprintMember> members)
    {
        if (members.Count == 0)
            return [];

        var firstDimensions = members[0].Statistics.StylometricFingerprint.Dimensions;
        var result = new List<FingerprintRadarPoint>(firstDimensions.Count);

        for (int i = 0; i < firstDimensions.Count; i++)
        {
            var raw = new Dictionary<string, double>(members.Count);
            foreach (var member in members.Where(HasEnoughTextForValues))
                if (member.Statistics.StylometricFingerprint.Dimensions[i].RawValue is { } value)
                    raw[member.User.Name] = value;

            result.Add(new FingerprintRadarPoint
            {
                Dimension = firstDimensions[i].Dimension,
                DimensionLabel = firstDimensions[i].DisplayLabel,
                RawValueByUser = raw,
            });
        }

        return result;
    }

    private static List<SimilarityRow> BuildSimilarityRows(IReadOnlyList<FingerprintMember> members)
    {
        var rows = new List<SimilarityRow>();
        for (int i = 0; i < members.Count; i++)
        {
            for (int j = i + 1; j < members.Count; j++)
            {
                if (StyleSimilarity.Between(members[i].Statistics, members[j].Statistics) is not { } similarity)
                    continue;

                rows.Add(new SimilarityRow
                {
                    UserAId = members[i].Id,
                    UserA = members[i].User.Name,
                    UserBId = members[j].Id,
                    UserB = members[j].User.Name,
                    Similarity = similarity,
                });
            }
        }

        return rows;
    }
}

using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class StyleFingerprintTabComponent : StatisticsTabBase
{
    /// <summary>No shared unit (chars, a 0..1 ratio), so each gets its own scale instead of the radar.</summary>
    private static readonly HashSet<StyleDimension> LengthCardDimensions =
    [
        StyleDimension.MeanMessageLength,
        StyleDimension.MeanSentenceLength,
        StyleDimension.VocabularyRichness,
    ];

    /// <summary>On an absolute 0..1 radar these bunch at the centre, so each axis is relative to its leader.</summary>
    private static readonly HashSet<StyleDimension> EmphasisRadarDimensions =
    [
        StyleDimension.Uppercase,
        StyleDimension.Commas,
        StyleDimension.EmojiMessages,
        StyleDimension.MultiPunctuation,
        StyleDimension.Shouting,
    ];

    protected static string LengthDimensionsInWords => NumberFormat.InWordsCapitalized(LengthCardDimensions.Count);

    protected static string EmphasisDimensionsInWords => NumberFormat.InWordsCapitalized(EmphasisRadarDimensions.Count);

    protected StyleFingerprintView Fingerprints => GetOrCompute(nameof(Fingerprints), BuildFingerprints);

    /// <summary>A legend of up to top-K colors would leave the reader matching swatches.</summary>
    protected bool ShowsNamesOnBars => IsGroup;

    protected string? BarLabelOf(FingerprintUser user) => ShowsNamesOnBars ? BarLabel.Name(user.Name) : null;

    /// <summary>A length bar's track at 1920×1080: half the page, less the dimension names and the numbers.</summary>
    protected const double LengthBarNarrowestWidthPx = 480;

    protected IReadOnlyList<FingerprintRadarPoint> LengthViewModels =>
        GetOrCompute(nameof(LengthViewModels), () => Fingerprints.PointsOf(LengthCardDimensions));

    protected IReadOnlyList<FingerprintRadarPoint> EmphasisViewModels =>
        GetOrCompute(nameof(EmphasisViewModels), () => Fingerprints.LeaderRelativePointsOf(EmphasisRadarDimensions));

    protected IReadOnlyList<FingerprintUser> EmphasisRadarUsers =>
        GetOrCompute(nameof(EmphasisRadarUsers), () => Fingerprints.UsersWithValuesIn(EmphasisViewModels));

    protected bool HasEmphasisData => Fingerprints.HasData && EmphasisRadarUsers.Count > 0;

    protected string? EmphasisRadarGapsNote => GetOrCompute(nameof(EmphasisRadarGapsNote),
        () => StyleSimilarityWriter.RadarGapsNote(EmphasisViewModels, EmphasisRadarUsers));

    protected ApexChartOptions<FingerprintRadarPoint> EmphasisRadarOptions => GetOrCompute(nameof(EmphasisRadarOptions), () =>
        ApexChartOptionsFactory.CreateLeaderRelativeRadarOptions<FingerprintRadarPoint>(
            [.. EmphasisRadarUsers.Select(user => user.Color)]));

    protected static decimal? RadarValueOf(FingerprintRadarPoint point, string userName) =>
        point.ValueByUser.TryGetValue(userName, out var value) ? (decimal)value : null;

    /// <summary>Two people read well on the radar; from three on their polygons cover one another.</summary>
    private const int MinMembersForParallelView = 3;

    protected bool OffersParallelView => IsGroup && Fingerprints.Users.Count >= MinMembersForParallelView;

    protected StyleProfileView ProfileView
    {
        get => CardView(StyleProfileView.Parallel);
        set => KeepCardView(value);
    }

    protected StyleParallels Parallels => GetOrCompute(nameof(Parallels), () => Fingerprints.Parallels());

    protected string SimilarityInsight => GetOrCompute(nameof(SimilarityInsight), () =>
        Fingerprints.SimilarityRows.FirstOrDefault() is { } pair ? StyleSimilarityWriter.Insight(pair) : string.Empty);

    protected bool HasSimilarityInsight => !string.IsNullOrEmpty(SimilarityInsight);

    protected string SimilarityMethodDetails => StyleSimilarityWriter.MethodDetails(Fingerprints.Points.Count);

    protected string SimilarityHint => HintOf(MetricKey.StyleSimilarity);

    protected string ClosenessHint => HintOf(MetricKey.StyleCloseness);

    protected string? LimitedMembersNote => IsGroup && !ChartedMembers.AreEveryone
        ? $"Limited to {ChartedMembers.InSentence} so the charts and table stay readable."
        : null;

    protected bool LeavesMembersOutOfPairs => IsGroup && Fingerprints.HasMembersWithTooLittleText;

    protected string? BlankMembersNote => Fingerprints.HasBlankMembers ? StyleSimilarityWriter.BlankMembersNote(ParticipantNoun) : null;

    protected string NoPairsDescription => GetOrCompute(nameof(NoPairsDescription), () =>
        StyleSimilarityWriter.NoPairs(Fingerprints.Members, ParticipantNoun, IsGroup));

    private StyleFingerprintView BuildFingerprints()
    {
        // Dozens of overlaid series would be unreadable, so a group compares its most active members only.
        var users = IsGroup ? TopMembersByMessages() : UsersStatistics;
        var colors = UserColorsPalette.ShownMemberColors(
            GetUserColorMap(), [.. users.Select(user => (string?)ResolveMemberId(user))]);
        var members = users
            .Select((user, index) => new FingerprintMember(
                ResolveMemberId(user), new FingerprintUser(ResolveMemberName(user), colors[index]), user))
            .ToList();
        return new StyleFingerprintView(members, mostSimilarFirst: IsGroup);
    }
}

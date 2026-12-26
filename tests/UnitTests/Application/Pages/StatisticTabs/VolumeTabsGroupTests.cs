using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Reflection;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class VolumeTabsGroupTests
{
    private const int GroupTopK = GroupPresentationContext.DefaultTopK;

    public static IEnumerable<object[]> BreakdownTabs() =>
    [
        [typeof(MediaStatisticsTabComponent), "MediaBreakdown"],
        [typeof(WordComparisonTabComponent), "WordsBreakdown"],
        [typeof(WritingAnalysisTabComponent), "WritingBreakdown"],
        [typeof(VoiceMessageAnalysisTabComponent), "VoiceBreakdown"],
        [typeof(CallStatisticsTabComponent), "CallsBreakdown"],
        [typeof(ReactionStatisticsTabComponent), "ReactionsBreakdown"],
        [typeof(ReplyStatisticsTabComponent), "RepliesBreakdown"],
        [typeof(EditStatisticsTabComponent), "EditsBreakdown"],
    ];

    [Theory]
    [MemberData(nameof(BreakdownTabs))]
    public void VolumeTab_GroupBreakdown_IsRankedTopKWithWellFormedRows(Type tabType, string propertyName)
    {
        // Arrange & Act
        var breakdown = BuildBreakdown(tabType, propertyName);

        // Assert
        breakdown.HasRows.Should().BeTrue($"{tabType.Name}.{propertyName} should produce rows from a 14-member group");
        breakdown.ColumnTitles.Should().NotBeEmpty();

        breakdown.NamedRows.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        breakdown.NamedRows.Select(r => r.BarValue).Should().BeInDescendingOrder();
        breakdown.NamedRows.Should().OnlyContain(r => r.BarValue > 0 && !string.IsNullOrWhiteSpace(r.Name));

        breakdown.Rows.Select(r => r.Rank).Should().Equal(Enumerable.Range(1, breakdown.Rows.Count));
        breakdown.Rows.Should().OnlyContain(r => r.Cells.Count == breakdown.ColumnTitles.Count);

        if (breakdown.Rows.Count > breakdown.NamedRows.Count)
        {
            breakdown.Rows[^1].IsOthers.Should().BeTrue();
            breakdown.Rows.Count(r => r.IsOthers).Should().Be(1);

            breakdown.TailRows.Should().NotBeEmpty();
            breakdown.TailRows.Should().OnlyContain(r => !r.IsOthers && r.Cells.Count == breakdown.ColumnTitles.Count);
            breakdown.TailRows[0].Rank.Should().Be(breakdown.NamedRows.Count + 1);
            breakdown.TailRows.Select(r => r.Rank).Should().BeInAscendingOrder();
        }
        else
        {
            breakdown.TailRows.Should().BeEmpty();
        }
    }

    [Theory]
    [MemberData(nameof(BreakdownTabs))]
    [InlineData(typeof(ReplyStatisticsTabComponent), "LatencyBreakdown")]
    [InlineData(typeof(DateStatisticsTabComponent), "DateBreakdown")]
    public void GroupBreakdown_SortsByEveryShownColumn_AndEachMemberCellHasItsValue(Type tabType, string propertyName)
    {
        // Arrange & Act
        var breakdown = BuildBreakdown(tabType, propertyName);

        // Assert
        breakdown.HasRows.Should().BeTrue();
        breakdown.ShownColumns.Should().OnlyContain(columnIndex => breakdown.IsSortable(columnIndex),
            $"every column of {tabType.Name}.{propertyName} shows a number or a date");
        foreach (var columnIndex in breakdown.ShownColumns)
        {
            breakdown.NamedRows.Concat(breakdown.TailRows)
                .Where(row => row.Cells[columnIndex] != BreakdownColumn.BlankCell)
                .Should().OnlyContain(row => row.SortValueAt(columnIndex) != null,
                    $"{tabType.Name}.{propertyName} column {breakdown.ColumnTitles[columnIndex]} sorts every member that shows a value");
        }
    }

    [Fact]
    public void ResponseTime_Group_BarsTheMedianInTheSameWholeSecondsAsTheTable()
    {
        // Arrange & Act
        var breakdown = BuildBreakdown(typeof(ReplyStatisticsTabComponent), "LatencyBreakdown");

        // Assert
        breakdown.NamedRows.Should().NotBeEmpty();
        breakdown.NamedRows.Should().OnlyContain(row =>
            row.BarValue == Math.Round(row.BarValue, MidpointRounding.ToEven)
            && row.Cells[1] == (row.BarValue == 0 ? "<1s" : DurationFormat.FromSeconds((long)row.BarValue)));
    }

    [Fact]
    public void StyleFingerprint_Group_CapsToTopKMembers_AndOrdersPairsMostSimilarFirst()
    {
        // Arrange — 14 members, each with enough text for the style comparison.
        var (messages, users) = TextConversation.Build([.. Enumerable.Range(0, 14).Select(index => 100 + index * 5)]);
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = new StyleTab(stats);

        // Assert
        tab.Names.Should().HaveCountLessThanOrEqualTo(GroupTopK);
        tab.Pairs.Should().NotBeEmpty();
        tab.Pairs.Select(p => p.Similarity.Score).Should().BeInDescendingOrder();
    }

    [Fact]
    public void StyleFingerprint_Group_LeavesMembersBelowTheTextThresholdOutOfThePairs()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(150, 140, 99);
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = new StyleTab(stats);

        // Assert
        tab.Pairs.Should().ContainSingle().Which.Should().Match<SimilarityRow>(row => row.UserAId == "u1" && row.UserBId == "u2");
    }

    private static GroupBreakdown BuildBreakdown(Type tabType, string propertyName)
    {
        var stats = Analyses.Group(14);
        var tab = TestCircuit.Inject((StatisticsTabBase)Activator.CreateInstance(tabType)!);
        typeof(StatisticsTabBase).GetProperty(nameof(StatisticsTabBase.Statistics))!.SetValue(tab, stats);
        typeof(StatisticsTabBase)
            .GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(tab, null);

        return (GroupBreakdown)tabType
            .GetProperty(propertyName, BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(tab)!;
    }

    private sealed class StyleTab : StyleFingerprintTabComponent
    {
        public StyleTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public IReadOnlyList<string> Names => Fingerprints.UserNames;
        public IReadOnlyList<SimilarityRow> Pairs => Fingerprints.SimilarityRows;
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class AsymmetryProfileTests
{
    private static readonly DialogAnalysisResult Private = Analyses.Private();

    private static UserMessagesStatistics First => Participants[0];

    private static UserMessagesStatistics Second => Participants[1];

    private static UserMessagesStatistics[] Participants => [.. Private.UsersStatistics.Where(user => user.User is not null)];

    [Fact]
    public void Rows_KeepTheOrderOfTheMetrics_AndCarryTheSourceTablesOwnTexts()
    {
        // Arrange
        var messages = PairStatRows.Messages;
        var chars = PairStatRows.Chars;

        // Act
        var profile = AsymmetryProfile.Of([new("Characters", chars), new("Messages", messages)], Private.UsersStatistics)!;

        // Assert
        profile.FirstName.Should().Be(GroupPresentationContext.ResolveMemberName(First));
        profile.SecondName.Should().Be(GroupPresentationContext.ResolveMemberName(Second));
        profile.Rows.Select(row => row.Label).Should().Equal("Characters", "Messages");
        var row = profile.Rows[1];
        row.FirstValue.Should().Be(messages.ValueFunc(First));
        row.SecondValue.Should().Be(messages.ValueFunc(Second));
        row.RatioText.Should().Be(ParticipantRatio.Format(messages, First, Second));
        row.Ratio.Should().Be((double)First.CountStatistics.MessagesCount / Second.CountStatistics.MessagesCount);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    [InlineData(0, 0)]
    public void AMetricOneSideHasNoneOf_HasNoRow(double first, double second)
    {
        // Arrange
        var metric = new AsymmetryMetric("Rare", Constant(first, second));

        // Act
        var profile = AsymmetryProfile.Of([metric], Private.UsersStatistics)!;

        // Assert
        profile.Rows.Should().BeEmpty();
    }

    [Fact]
    public void AMetricWithoutComparableNumbers_HasNoRow()
    {
        // Arrange
        var missingSide = new TableStatItem("Latency", _ => "—", Magnitude: stats => ReferenceEquals(stats, First) ? 3 : null);
        var notANumber = new TableStatItem("Name", _ => "text");

        // Act
        var profile = AsymmetryProfile.Of([new("Latency", missingSide), new("Name", notANumber)], Private.UsersStatistics)!;

        // Assert
        profile.Rows.Should().BeEmpty();
    }

    [Fact]
    public void AMetricWhoseRatioIsADash_HasNoRow()
    {
        // Arrange
        var underASecond = new TableStatItem(
            "Latency", stats => ReferenceEquals(stats, First) ? "15s" : "<1s",
            Magnitude: stats => ReferenceEquals(stats, First) ? 0.25 : 0.001, IsDuration: true);

        // Act
        var profile = AsymmetryProfile.Of([new("Latency", underASecond)], Private.UsersStatistics)!;

        // Assert
        profile.Rows.Should().BeEmpty();
    }

    [Fact]
    public void ARow_ReachesTowardWhoeverHasMore_EquallyFarForTwiceAndHalf()
    {
        // Act
        var profile = AsymmetryProfile.Of(
            [new("Twice", Constant(8, 4)), new("Half", Constant(4, 8)), new("Level", Constant(3, 3))], Private.UsersStatistics)!;

        // Assert
        profile.Rows.Select(row => row.TowardFirst).Should().Equal(true, false, true);
        profile.Rows.Select(row => row.Reach(4)).Should().Equal(1, -1, 0);
        profile.Rows.Select(row => row.TimesMore).Should().Equal(NumberFormat.Times(2), NumberFormat.Times(2), NumberFormat.Times(1));
    }

    [Theory]
    [InlineData(30.17, 30.31, true)]
    [InlineData(1.004, 1, true)]
    [InlineData(1, 1, true)]
    [InlineData(1.006, 1, false)]
    [InlineData(0.99, 1, false)]
    public void ARow_IsEven_ExactlyWhenItsLabelReadsOneTimes(double first, double second, bool even)
    {
        // Act
        var row = AsymmetryProfile.Of([new("Close", Constant(first, second))], Private.UsersStatistics)!.Rows.Should().ContainSingle().Subject;

        // Assert
        row.IsEven.Should().Be(even);
        (row.TimesMore == NumberFormat.Times(1)).Should().Be(even);
    }

    [Fact]
    public void ARatioPastTheAxis_StopsAtItsEnd_AndStillSaysItsNumber()
    {
        // Act
        var row = AsymmetryProfile.Of([new("Far", Constant(1, 40))], Private.UsersStatistics)!.Rows.Should().ContainSingle().Subject;

        // Assert
        row.Reach(4).Should().Be(-4);
        row.TimesMore.Should().Be(NumberFormat.Times(40));
    }

    [Fact]
    public void AMetricWhereMoreIsNotBetter_KeepsItsNote_AndStillReachesTowardTheBiggerNumber()
    {
        // Act
        var row = AsymmetryProfile.Of(
            [new("Median response", Constant(30, 10), AsymmetryMetrics.SlowerNote)], Private.UsersStatistics)!.Rows[0];

        // Assert
        row.Note.Should().Be(AsymmetryMetrics.SlowerNote);
        row.TowardFirst.Should().BeTrue();
        AsymmetryProfileChartComponent.TooltipLines(row, new AsymmetryProfile("A", "B", [row]))[0]
            .Should().Be("Median response (longer = slower)");
    }

    [Fact]
    public void AGroup_HasNoProfile()
    {
        // Act & Assert
        AsymmetryProfile.Of([new("Messages", PairStatRows.Messages)], Analyses.Group(4).UsersStatistics).Should().BeNull();
    }

    [Fact]
    public void EveryMetricOfTheSet_IsARowOfASourceTable_WithANumberToCompare()
    {
        // Act
        var metrics = AsymmetryMetrics.Of(Private.ResponseLatency, toTheSecond: true);

        // Assert
        metrics.Should().OnlyContain(metric => metric.Source.Magnitude != null);
        metrics.Select(metric => metric.Label).Should().OnlyHaveUniqueItems();
    }

    private static TableStatItem Constant(double first, double second) =>
        new("Constant", _ => "", Magnitude: stats => ReferenceEquals(stats, First) ? first : second);
}

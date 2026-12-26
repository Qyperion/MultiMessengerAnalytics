using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class SynchronyTabTests
{
    [Fact]
    public void Private_HeadlineFigures_NameEachParticipantsBusiestHour()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var figures = new TestTab(stats).Figures;

        // Assert
        figures.Where(figure => figure.Title.StartsWith("Busiest hour · ", StringComparison.Ordinal)).Should().HaveCount(2);
        figures.Should().OnlyContain(figure => figure.Value.Contains(" – ", StringComparison.Ordinal));
    }

    [Fact]
    public void Group_HeadlineFigures_PlaceTheTopMembersPeaks()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);

        // Act
        var figures = new TestTab(stats).Figures;

        // Assert
        figures.Select(figure => figure.Title).Should().Equal("Busiest hour", "Members peaking then", "Earliest peak", "Latest peak");
        figures[1].Value.Should().MatchRegex(@"^\d+ of the \d+ busiest$");
    }

    [Fact]
    public void Group_HeadlineFigures_CountEveryMember_WhenAllOfThemAreCharted()
    {
        // Arrange
        var stats = Analyses.Group(5, mentions: true);

        // Act
        var figures = new TestTab(stats).Figures;

        // Assert
        figures[1].Value.Should().MatchRegex(@"^\d+ of \d+$");
    }

    [Fact]
    public void Group_HeadlineFigures_NameTheMembersOnce_WhenEveryPeakFallsInOneHour()
    {
        // Arrange — twelve members, each writing only between 11:00 and 12:00, the first most.
        string[] ids = [.. Enumerable.Range(1, 12).Select(index => $"u{index}")];
        var start = new DateTime(2024, 5, 6, 11, 0, 0, DateTimeKind.Utc);
        var messages = ids
            .SelectMany((id, member) => Enumerable.Range(0, 13 - member).Select(day => new Message
            {
                MessageId = $"{id}-{day}",
                FromId = id,
                Date = start.AddDays(day).AddMinutes(member),
                Text = "Lunch?",
                Reactions = [],
            }))
            .ToList();
        var stats = new DialogAnalysisResult("g", "Group", messages, TestUsers.Named(ids), new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var figures = new TestTab(stats).Figures;

        // Assert
        figures.Select(figure => figure.Title).Should().Equal("Busiest hour", "Peak of the 10 busiest");
        figures[1].Value.Should().Be(figures[0].Value);
        figures[1].Caption.Should().Be("U1, U2, U3, U4, U5, U6, U7, U8, U9, U10");
    }

    [Fact]
    public void Group_HourlyOverlay_DrawsTheGroupAndTheFiveBusiest_InSharesOfTheirOwnMessages()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.OverlaySeriesNames.Should().Equal(["All", .. tab.TopMemberNames.Take(5)]);
        tab.OverlayColors.Should().Equal([UserColorsPalette.Aggregate, .. tab.TopMemberColors.Take(5)]);
        tab.OverlayFillOpacities.Should().Equal(0.18, 0.06, 0.06, 0.06, 0.06, 0.06);
        tab.OverlayFillsSolid.Should().BeTrue();
        tab.OverlayLineWidths.Should().OnlyContain(width => width == 2);
        tab.OverlayYAxisTitle.Should().Be("Share of own messages");
        tab.Overlay.Should().OnlyContain(line => line.Points.Count == 24);
        tab.Overlay.Select(line => line.Points.Sum(point => point.Value)).Should().AllSatisfy(sum => sum.Should().BeApproximately(100, 1e-9));
        tab.Note.Should().Be("All members and the five busiest; pick a member in Find member above to add them.");
    }

    [Fact]
    public void Group_HourlyOverlay_AddsAMemberPickedOutsideTheBusiest_AsABoldLastLine()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);
        var probe = new TestTab(stats);
        string pickedName = probe.TopMemberNames[6];

        // Act
        var tab = new TestTab(stats) { HighlightedMemberId = probe.TopMemberIds[6] };

        // Assert
        tab.OverlaySeriesNames.Should().Equal(["All", .. probe.TopMemberNames.Take(5), pickedName]);
        tab.OverlayLineWidths.Should().Equal(2, 2, 2, 2, 2, 2, 4);
        tab.OverlayFillOpacities[^1].Should().Be(0.12);
        tab.OverlayColors.Should().OnlyHaveUniqueItems();
        tab.Overlay[^1].Points.Sum(point => point.Value).Should().BeApproximately(100, 1e-9);
        tab.Note.Should().Be($"All members and the five busiest, plus {pickedName} picked in Find member.");
    }

    [Fact]
    public void Group_HourlyOverlay_DrawsAPickedBusiestMembersLineBolder_WithoutAddingOne()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);
        var probe = new TestTab(stats);

        // Act
        var tab = new TestTab(stats) { HighlightedMemberId = probe.TopMemberIds[1] };

        // Assert
        tab.OverlaySeriesNames.Should().Equal(["All", .. probe.TopMemberNames.Take(5)]);
        tab.OverlayLineWidths.Should().Equal(2, 2, 4, 2, 2, 2);
        tab.Note.Should().Be($"All members and the five busiest; the bold line is {probe.TopMemberNames[1]}, picked in Find member.");
    }

    [Fact]
    public void Group_PolarChart_EmphasizesOnlyThePickedMembersLine()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);
        var probe = new TestTab(stats);

        // Act
        var tab = new TestTab(stats) { HighlightedMemberId = probe.TopMemberIds[1] };

        // Assert
        tab.Clock.Lines.Select(line => line.Emphasized).Should().Equal(false, true, false, false, false);
    }

    [Fact]
    public void Private_HourlyOverlay_DrawsBothParticipantsInSharesOfTheirOwnMessages_LikeThePolarView()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.OverlaySeriesNames.Should().Equal(tab.ParticipantNames);
        tab.Overlay.Select(line => line.Points.Sum(point => point.Value)).Should().AllSatisfy(sum => sum.Should().BeApproximately(100, 1e-9));
        tab.Overlay.Select(line => line.Points.Select(point => point.Value)).Should()
            .BeEquivalentTo(tab.Clock.Bars.Select(bar => bar.Shares), options => options.WithStrictOrdering());
        tab.OverlayYAxisTitle.Should().Be("Share of own messages");
        tab.Note.Should().Be(tab.Polar);
    }

    [Fact]
    public void Private_HourlyOverlay_KeepsTheOwnerBlueAndThePartnerGreen()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.OverlayColors.Should().Equal(UserColorsPalette.Primary, UserColorsPalette.Secondary);
        tab.OverlayFillOpacities.Should().Equal(0.35, 0.35);
        tab.OverlayFillsSolid.Should().BeFalse("two areas keep their gradient");
    }

    [Fact]
    public void HourlyActivity_NamesEachHoursMessagesBesideItsShare_InBothViews()
    {
        // Arrange
        var stats = Analyses.Group(8);

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.Overlay[0].Points.Sum(point => point.Messages).Should().Be(stats.WholeDialogStatistics.CountStatistics.MessagesCount);
        tab.Overlay.Should().OnlyContain(line => line.Points.All(point => point.Messages > 0 || point.Value == 0));
        tab.OverlayTooltip.Should().Contain(tab.Overlay[0].Points.First(point => point.Messages > 1).Messages + " messages");
        tab.Clock.Bars[0].Messages.Should().Equal(tab.Overlay[0].Points.Select(point => point.Messages));
        tab.Clock.Lines.Select(line => line.Messages!.Sum()).Should().Equal(tab.Overlay.Skip(1).Select(line => line.Points.Sum(point => point.Messages)));
    }

    [Fact]
    public void Private_HourClock_NamesEachPersonsMessagesPerHour()
    {
        // Act
        var tab = new TestTab(Analyses.Private());

        // Assert
        tab.Clock.Bars.Select(bar => bar.Messages!.Sum()).Should().Equal(tab.Overlay.Select(line => line.Points.Sum(point => point.Messages)));
    }

    [Fact]
    public void Group_PolarNote_NamesTheBarsAndTheLines_AfterTheOverlaysOwnNote()
    {
        // Arrange
        var stats = Analyses.Group(6);

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.Polar.Should().StartWith(tab.Note).And.EndWith(
            "The bars are all members together and each line is one member, all in shares of their own messages.");
    }

    [Fact]
    public void Private_HourClock_StandsTheTwoPeopleSideBySide_EachInSharesOfTheirOwnMessages()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var clock = new TestTab(stats).Clock;

        // Assert
        clock.Lines.Should().BeEmpty();
        clock.Bars.Select(bar => bar.Color).Should().Equal(UserColorsPalette.Primary, UserColorsPalette.Secondary);
        clock.Bars.Should().OnlyContain(bar => Math.Abs(bar.Shares.Sum() - 100) < 1e-9);
    }

    [Fact]
    public void Group_HourClock_DrawsTheWholeAsBars_UnderTheOverlaysMemberLines()
    {
        // Arrange
        var stats = Analyses.Group(8);

        // Act
        var tab = new TestTab(stats);

        // Assert
        var whole = tab.Clock.Bars.Should().ContainSingle().Subject;
        whole.Name.Should().Be(tab.OverlaySeriesNames[0]);
        whole.Shares.Sum().Should().BeApproximately(100, 1e-9);
        tab.Clock.Lines.Select(line => line.Name).Should().Equal(tab.OverlaySeriesNames.Skip(1));
        tab.Clock.Lines.Select(line => line.Color).Should().Equal(tab.OverlayColors.Skip(1));
        tab.Clock.Lines.Should().OnlyContain(line => !line.Emphasized);
        tab.Clock.Should().BeSameAs(tab.Clock, "a new instance would redraw the chart on every render");
    }

    [Fact]
    public void Group_HourClock_AddsAMemberPickedOutsideTheBusiest_AsAnEmphasizedLastLine()
    {
        // Arrange
        var stats = Analyses.Group(8);
        var probe = new TestTab(stats);

        // Act
        var tab = new TestTab(stats) { HighlightedMemberId = probe.TopMemberIds[6] };

        // Assert
        tab.Clock.Lines.Should().HaveCount(probe.Clock.Lines.Count + 1);
        tab.Clock.Lines.Select(line => line.Emphasized).Should().Equal([.. Enumerable.Repeat(false, probe.Clock.Lines.Count), true]);
    }

    [Fact]
    public void Private_PolarNote_SpeaksOfPeople()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.Polar.Should().Be("Each person's share of their own messages per hour of day.");
    }

    private sealed class TestTab : SynchronyTabComponent
    {
        public TestTab(DialogAnalysisResult stats, int? groupTopMembers = null)
        {
            Statistics = stats;
            AppState = groupTopMembers is int topMembers
                ? new ScopedAppState { StatisticsSettings = new StatisticsSettings { GroupTopMembers = topMembers } }
                : new ScopedAppState();
        }

        public IReadOnlyList<HeadlineFigure> Figures => HeadlineFigures;

        public IReadOnlyList<HourlyActivitySeries> Overlay => HourlyActivityOverlay;

        public IReadOnlyList<string> OverlaySeriesNames => [.. HourlyActivityOverlay.Select(line => line.Name)];

        public IReadOnlyList<string> OverlayColors => OverlayOptions.Colors;

        public IReadOnlyList<double> OverlayFillOpacities =>
            OverlayOptions.Fill is { Opacity: { } opacity } ? [.. opacity] : [];

        public IReadOnlyList<double> OverlayLineWidths =>
            OverlayOptions.Stroke is { Width: { } width } ? [.. width] : [];

        public string OverlayYAxisTitle => string.Join(" ", OverlayOptions.Yaxis[0].Title.Text);

        public string OverlayTooltip => OverlayOptions.Tooltip.Y.Formatter;

        public string? Note => OverlayNote;

        public string Polar => PolarNote;

        public HourClock Clock => HourClock;

        public bool OverlayFillsSolid => OverlayOptions.Fill.Type?.Contains(FillType.Solid) == true;

        public IReadOnlyList<string> TopMemberIds => [.. TopMembersByMessages().Select(ResolveMemberId)];

        public IReadOnlyList<string> TopMemberColors =>
            [.. TopMembersByMessages().Select(member => GetUserColorMap()[ResolveMemberId(member)])];

        public IReadOnlyList<string> ParticipantNames => [.. UsersStatistics.Select(ResolveMemberName)];

        public IReadOnlyList<string> TopMemberNames => [.. TopMembersByMessages().Select(ResolveMemberName)];
    }
}

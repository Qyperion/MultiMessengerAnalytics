using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class StreakTimelineModelTests
{
    [Fact]
    public void DrawnSpan_RunsToTheDayAfterTheBandsLastDay()
    {
        // Act
        var band = Timeline(months: 12, streaks: [Days(new DateTime(2020, 3, 10), 20)]).LayoutFor().Streaks[0];

        // Assert
        (band.From, band.To).Should().Be((new DateTime(2020, 3, 10), new DateTime(2020, 3, 30)));
    }

    [Fact]
    public void DrawnSpan_WidensABandTooNarrowToSee_OnALongTimeline()
    {
        // Arrange — ten years: a three-hundredth of them is a little over twelve days.
        var model = Timeline(months: 120, streaks: [Days(new DateTime(2020, 3, 10), 2)]);

        // Act
        var band = model.LayoutFor().Streaks[0];

        // Assert
        (band.From, band.To).Should().Be((new DateTime(2020, 3, 10), new DateTime(2020, 3, 23)));
    }

    [Fact]
    public void LayoutFor_AZoomedInWindow_PutsANarrowBandBackOnItsOwnDays()
    {
        // Arrange
        var model = Timeline(months: 120, streaks: [Days(new DateTime(2020, 3, 10), 2)]);

        // Act
        var whole = model.LayoutFor(model.Days).Streaks[0];
        var halfYear = model.LayoutFor(visibleDays: 182).Streaks[0];

        // Assert
        whole.Should().Be(model.LayoutFor().Streaks[0]);
        whole.To.Should().Be(new DateTime(2020, 3, 23));
        halfYear.To.Should().Be(new DateTime(2020, 3, 12));
    }

    [Fact]
    public void DrawsLike_TellsWhetherAnotherWindowMovesAnyBand()
    {
        // Arrange — on ten years only a band shorter than thirteen days is widened.
        var model = Timeline(months: 120, streaks: [Days(new DateTime(2020, 3, 10), 2)], silences: [Days(new DateTime(2021, 1, 1), 40)]);

        // Act & Assert
        model.LayoutFor(model.Days * 0.99).DrawsLike(model.LayoutFor()).Should().BeTrue();
        model.LayoutFor(visibleDays: 182).DrawsLike(model.LayoutFor()).Should().BeFalse();
    }

    [Fact]
    public void BandAt_FindsTheBandOfADay_AndNoneBetweenBands()
    {
        // Arrange
        var model = Timeline(
            months: 12,
            streaks: [Days(new DateTime(2020, 5, 1), 10), Days(new DateTime(2020, 2, 1), 5)],
            silences: [Days(new DateTime(2020, 7, 1), 30)]);

        // Act & Assert
        var layout = model.LayoutFor();
        layout.BandAt(new DateTime(2020, 2, 3, 12, 0, 0)).Should().Be(new StreakTimelineBand(StreakBandKind.Streak, 1));
        layout.BandAt(new DateTime(2020, 7, 30, 23, 0, 0)).Should().Be(new StreakTimelineBand(StreakBandKind.Silence, 0));
        layout.BandAt(new DateTime(2020, 7, 31)).Should().BeNull();
        layout.BandAt(new DateTime(2020, 6, 1)).Should().BeNull();
    }

    [Fact]
    public void BandAt_WhereAWidenedStreakRunsIntoASilence_IsTheStreakDrawnOnTop()
    {
        // Arrange — on ten years a two-day streak is drawn thirteen days wide, over the silence that follows it.
        var model = Timeline(
            months: 120,
            streaks: [Days(new DateTime(2020, 3, 10), 2)],
            silences: [Days(new DateTime(2020, 3, 12), 40)]);

        // Act & Assert
        model.LayoutFor().BandAt(new DateTime(2020, 3, 15)).Should().Be(new StreakTimelineBand(StreakBandKind.Streak, 0));
        model.LayoutFor().BandAt(new DateTime(2020, 3, 25)).Should().Be(new StreakTimelineBand(StreakBandKind.Silence, 0));
    }

    [Fact]
    public void BandAt_InAZoomedInWindow_IsTheSilenceOnTheDaysAfterANarrowStreak()
    {
        // Arrange
        var model = Timeline(
            months: 120,
            streaks: [Days(new DateTime(2020, 3, 10), 2)],
            silences: [Days(new DateTime(2020, 3, 12), 40)]);

        // Act
        var layout = model.LayoutFor(visibleDays: 182);

        // Assert
        layout.BandAt(new DateTime(2020, 3, 11)).Should().Be(new StreakTimelineBand(StreakBandKind.Streak, 0));
        layout.BandAt(new DateTime(2020, 3, 15)).Should().Be(new StreakTimelineBand(StreakBandKind.Silence, 0));
    }

    [Fact]
    public void LayoutFor_LabelsBandsFarApart_InOneRow()
    {
        // Arrange
        var model = Timeline(months: 12, streaks: [Days(new DateTime(2020, 3, 1), 3), Days(new DateTime(2020, 9, 1), 3)]);

        // Act
        var streaks = model.LayoutFor().Streaks;

        // Assert
        streaks.Select(band => band.Label).Should().Equal("3 d", "3 d");
        streaks.Select(band => band.LabelRow).Should().Equal(0, 0);
    }

    [Fact]
    public void LayoutFor_MovesACrowdedLabelToTheSecondRow_AndTheNextOneBackWhenTheFirstIsFree()
    {
        // Arrange — on a year a three-day label is about five days wide; the bands are listed longest first.
        var model = Timeline(
            months: 12,
            streaks: [Days(new DateTime(2020, 3, 12), 3), Days(new DateTime(2020, 3, 5), 3), Days(new DateTime(2020, 3, 1), 3)]);

        // Act
        var streaks = model.LayoutFor().Streaks;

        // Assert
        streaks.Select(band => band.LabelRow).Should().Equal(0, 1, 0);
    }

    [Fact]
    public void LayoutFor_HidesALabelBothRowsWouldRunInto_AndLabelsTheNextOneWhereARowIsFreeAgain()
    {
        // Arrange — on a year a two-day band is drawn two days wide and its label is about five days wide.
        var model = Timeline(
            months: 12,
            streaks:
            [
                Days(new DateTime(2020, 3, 1), 2), Days(new DateTime(2020, 3, 3), 2),
                Days(new DateTime(2020, 3, 5), 2), Days(new DateTime(2020, 3, 7), 2),
            ]);

        // Act
        var streaks = model.LayoutFor().Streaks;

        // Assert
        streaks.Select(band => band.LabelRow).Should().Equal(0, 1, null, 0);
    }

    [Fact]
    public void BandLinesIn_NamesEveryBandThatTakesInADayOfTheMonth()
    {
        // Arrange
        var model = Timeline(
            months: 12,
            streaks: [Days(new DateTime(2020, 3, 30), 4)],
            silences: [Days(new DateTime(2020, 4, 10), 40)]);

        // Act & Assert
        model.BandLinesIn(new DateTime(2020, 3, 1)).Should().Equal("Streak of 4 days");
        model.BandLinesIn(new DateTime(2020, 4, 1)).Should().Equal("Streak of 4 days", "Silence of 40 days");
        model.BandLinesIn(new DateTime(2020, 5, 1)).Should().Equal("Silence of 40 days");
        model.BandLinesIn(new DateTime(2020, 6, 1)).Should().BeEmpty();
    }

    [Fact]
    public void LayoutFor_AZoomedInWindow_GivesCrowdedLabelsRoomInOneRow()
    {
        // Arrange
        var model = Timeline(months: 12, streaks: [Days(new DateTime(2020, 3, 5), 3), Days(new DateTime(2020, 3, 1), 3)]);

        // Act
        var streaks = model.LayoutFor(visibleDays: 182).Streaks;

        // Assert
        streaks.Select(band => band.LabelRow).Should().Equal(0, 0);
    }

    [Fact]
    public void LayoutFor_LaysOutStreakAndSilenceLabelsApart()
    {
        // Arrange — the silence label stands above the bands, the streak label inside their top.
        var model = Timeline(
            months: 12,
            streaks: [Days(new DateTime(2020, 3, 1), 3)],
            silences: [Days(new DateTime(2020, 3, 4), 3)]);

        // Act
        var layout = model.LayoutFor();

        // Assert
        layout.Streaks[0].LabelRow.Should().Be(0);
        layout.Silences[0].LabelRow.Should().Be(0);
    }

    [Fact]
    public void WithoutMonths_HasNothingToDraw()
    {
        new StreakTimelineModel([], [], []).HasMessages.Should().BeFalse();
    }

    private static StreakTimelineModel Timeline(int months, TimePeriod[]? streaks = null, TimePeriod[]? silences = null) => new(
        [.. Enumerable.Range(0, months).Select(index => new ActivityPoint(new DateTime(2020, 1, 1).AddMonths(index), 10))],
        streaks ?? [],
        silences ?? []);

    private static TimePeriod Days(DateTime first, int count) => new(first, first.AddDays(count - 1));
}

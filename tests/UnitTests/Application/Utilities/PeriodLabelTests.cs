using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class PeriodLabelTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Use("uk-UA");

    public void Dispose() => _culture.Dispose();

    [Theory]
    [InlineData(ActivityChartGrouping.Week, "Week 1, 2024")]
    [InlineData(ActivityChartGrouping.Month, "Jan 2024")]
    [InlineData(ActivityChartGrouping.Quarter, "Q1 2024")]
    [InlineData(ActivityChartGrouping.Year, "2024")]
    public void Format_ActivityGrouping_StaysEnglishUnderAnyRegionalFormat(ActivityChartGrouping grouping, string expected)
    {
        // Act & Assert
        PeriodLabel.Format(new DateTime(2024, 1, 1), grouping).Should().Be(expected);
    }

    [Theory]
    [InlineData(TrendPeriodGrouping.Month, "May 2017")]
    [InlineData(TrendPeriodGrouping.Quarter, "Q2 2017")]
    [InlineData(TrendPeriodGrouping.Year, "2017")]
    public void Format_TrendGrouping_StaysEnglishUnderAnyRegionalFormat(TrendPeriodGrouping grouping, string expected)
    {
        // Act & Assert
        PeriodLabel.Format(new DateTime(2017, 5, 1), grouping).Should().Be(expected);
    }

    [Theory]
    [InlineData("uk-UA", "25.05.2017")]
    [InlineData("en-US", "5/25/2017")]
    public void Format_Day_FollowsRegionalFormat(string cultureName, string expected)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);

        // Act & Assert
        PeriodLabel.Format(new DateTime(2017, 5, 25), ActivityChartGrouping.Day).Should().Be(expected);
    }

    [Fact]
    public void PartialNote_SaysTheFirstDayInEnglish_AndWhetherThePeriodGoesOn()
    {
        // Act & Assert
        PeriodLabel.PartialNote(new PartialPeriod(CoveredFrom: null, InProgress: true)).Should().Be("in progress");
        PeriodLabel.PartialNote(new PartialPeriod(new DateTime(2017, 5, 25), InProgress: false)).Should().Be("from 25 May");
        PeriodLabel.PartialNote(new PartialPeriod(null, InProgress: false, new DateTime(2021, 8, 15))).Should().Be("to 15 August");
        PeriodLabel.PartialNote(new PartialPeriod(new DateTime(2021, 6, 10), InProgress: false, new DateTime(2021, 8, 15)))
            .Should().Be("from 10 June to 15 August");
        PeriodLabel.PartialNote(new PartialPeriod(new DateTime(2026, 9, 3), InProgress: true))
            .Should().Be("from 3 September · in progress");
    }

    [Fact]
    public void YearChangeNote_SaysWhichYearIsShort_AndNothingForTwoWholeYears()
    {
        // Arrange
        var firstDay = new DateTime(2017, 5, 25);
        const string began = "when the chat began";

        // Act & Assert
        PeriodLabel.YearChangeNote(2025, null, "2026 is not over yet", began, "; ")
            .Should().Be("Compared with the whole of 2025; 2026 is not over yet.");
        PeriodLabel.YearChangeNote(2017, firstDay, toUnfinished: null, began, "; ")
            .Should().Be("Compared with 2017 from 25 May, when the chat began.");
        PeriodLabel.YearChangeNote(2017, firstDay, "2018 is not over yet", began, " — ")
            .Should().Be("Compared with 2017 from 25 May, when the chat began — 2018 is not over yet.");
        PeriodLabel.YearChangeNote(2024, null, toUnfinished: null, began, "; ").Should().BeNull();
    }

    [Theory]
    [InlineData(8, 15, true, "2021 is not over yet")]
    [InlineData(8, 15, false, "the data ends on 15 August 2021")]
    [InlineData(12, 31, true, "2021 is not over yet")]
    [InlineData(12, 31, false, null)]
    public void UnfinishedYearNote_OfAnExport_NamesTheDayItsDataEnds(int month, int day, bool historyGoesOn, string? expected) =>
        PeriodLabel.UnfinishedYearNote(2021, new DateTime(2021, month, day), historyGoesOn).Should().Be(expected);

    [Theory]
    [InlineData("uk-UA", "25.05.2017 – 03.06.2017")]
    [InlineData("en-US", "5/25/2017 – 6/3/2017")]
    public void DayRange_JoinsRegionalDatesWithAnEnDash(string cultureName, string expected)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);

        // Act & Assert
        PeriodLabel.DayRange(new TimePeriod(new DateTime(2017, 5, 25), new DateTime(2017, 6, 3))).Should().Be(expected);
    }

    [Fact]
    public void DayRange_OfTwoMoments_NamesTheDaysTheBoundaryPutsThemOn()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("uk-UA");
        var firstMoment = new DateTime(2018, 1, 1, 3, 59, 0);
        var lastMoment = new DateTime(2019, 1, 1, 2, 0, 0);

        // Act & Assert
        PeriodLabel.DayRange(firstMoment, lastMoment, new DayBoundary(4)).Should().Be("31.12.2017 – 31.12.2018");
        PeriodLabel.DayRange(firstMoment, lastMoment, DayBoundary.Midnight).Should().Be("01.01.2018 – 01.01.2019");
    }

    [Theory]
    [InlineData(2024, 1, 8, "Week 2, 2024")]
    [InlineData(2018, 12, 24, "Week 52, 2018")]
    [InlineData(2018, 12, 31, "Week 1, 2019")]
    [InlineData(2024, 12, 30, "Week 1, 2025")]
    [InlineData(2020, 12, 28, "Week 53, 2020")]
    public void Format_Week_UsesIsoWeekNumberAndItsYear(int year, int month, int day, string expected)
    {
        // Act & Assert
        PeriodLabel.Format(new DateTime(year, month, day), ActivityChartGrouping.Week).Should().Be(expected);
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class AnalysisPeriodTests
{
    private static readonly DateOnly Today = new(2026, 10, 15);

    public static TheoryData<string> QueryValues => ["12m", "3m", "2025", "2025-08..2026-10", "2025-08..2025-08"];

    [Theory]
    [MemberData(nameof(QueryValues))]
    public void Parse_RoundTripsEveryForm_ThroughQueryValue(string value)
    {
        // Act
        var period = AnalysisPeriod.Parse(value);

        // Assert
        period.Should().NotBe(AnalysisPeriod.AllTime);
        period.QueryValue.Should().Be(value);
        AnalysisPeriod.Parse(period.QueryValue).Should().Be(period);
    }

    [Fact]
    public void Parse_ReadsEachFormIntoItsPeriod()
    {
        // Act & Assert
        AnalysisPeriod.Parse("12m").Should().BeSameAs(AnalysisPeriod.LastTwelveMonths);
        AnalysisPeriod.Parse("3m").Should().BeSameAs(AnalysisPeriod.LastThreeMonths);
        AnalysisPeriod.Parse("2025").Should().Be(AnalysisPeriod.OfYear(2025));
        AnalysisPeriod.Parse("2025-08..2026-10")
            .Should().Be(AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 1), new DateOnly(2026, 10, 1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("all")]
    [InlineData("6m")]
    [InlineData("12")]
    [InlineData("202")]
    [InlineData("20255")]
    [InlineData("+202")]
    [InlineData("9999")]
    [InlineData("2025-13..2026-01")]
    [InlineData("2025-08")]
    [InlineData("2025-08..")]
    [InlineData("2025-08..2026-10..2026-11")]
    [InlineData("2025-8..2026-10")]
    [InlineData("2025-08—2026-10")]
    public void Parse_UnknownOrMalformedValue_FallsBackToAllTime(string? value)
    {
        // Act & Assert
        AnalysisPeriod.Parse(value).Should().BeSameAs(AnalysisPeriod.AllTime);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(9998, true)]
    [InlineData(9999, false)]
    public void CanBeYear_TakesTheYearsWhoseEndIsADate_AndOfYearOnlyThose(int year, bool canBe)
    {
        // Act
        var building = () => AnalysisPeriod.OfYear(year);

        // Assert
        AnalysisPeriod.CanBeYear(year).Should().Be(canBe);
        if (canBe)
            building.Should().NotThrow();
        else
            building.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AllTime_HasNoQueryValue_AndNoBounds()
    {
        // Act & Assert
        AnalysisPeriod.AllTime.QueryValue.Should().BeNull();
        AnalysisPeriod.AllTime.Bounds(Today).Should().BeNull();
    }

    [Fact]
    public void Year_SpansItsFirstToItsLastDay()
    {
        // Act
        var bounds = AnalysisPeriod.OfYear(2025).Bounds(Today)!.Value;

        // Assert
        bounds.From.Should().Be(new DateTime(2025, 1, 1));
        bounds.To.Should().Be(new DateTime(2026, 1, 1));
        bounds.Contains(new DateTime(2025, 12, 31, 23, 59, 59), DayBoundary.Midnight).Should().BeTrue();
        bounds.Contains(new DateTime(2026, 1, 1), DayBoundary.Midnight).Should().BeFalse();
        bounds.Contains(new DateTime(2024, 12, 31, 23, 59, 59), DayBoundary.Midnight).Should().BeFalse();
    }

    [Fact]
    public void Year_PastTheDayBoundary_KeepsNewYearsNightWithTheOldYear()
    {
        // Arrange
        var bounds = AnalysisPeriod.OfYear(2025).Bounds(Today)!.Value;
        var fourOClock = new DayBoundary(4);

        // Act & Assert
        bounds.Contains(new DateTime(2025, 1, 1, 3, 59, 0), fourOClock).Should().BeFalse();
        bounds.Contains(new DateTime(2025, 1, 1, 4, 0, 0), fourOClock).Should().BeTrue();
        bounds.Contains(new DateTime(2026, 1, 1, 3, 59, 0), fourOClock).Should().BeTrue();
        bounds.Contains(new DateTime(2026, 1, 1, 4, 0, 0), fourOClock).Should().BeFalse();
    }

    [Fact]
    public void MonthRange_SpansTheFirstDayOfTheFirstMonth_ToTheLastDayOfTheLastMonth()
    {
        // Act
        var bounds = AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 17), new DateOnly(2026, 10, 3)).Bounds(Today)!.Value;

        // Assert
        bounds.From.Should().Be(new DateTime(2025, 8, 1));
        bounds.To.Should().Be(new DateTime(2026, 11, 1));
    }

    [Fact]
    public void MonthRange_InReverse_IsTheSameRange()
    {
        // Act
        var reversed = AnalysisPeriod.OfMonths(new DateOnly(2026, 10, 1), new DateOnly(2025, 8, 1));

        // Assert
        reversed.Should().Be(AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 1), new DateOnly(2026, 10, 1)));
        AnalysisPeriod.Parse("2026-10..2025-08").QueryValue.Should().Be("2025-08..2026-10");
    }

    [Fact]
    public void LastTwelveMonths_EndsWithToday_AndSpans365Days()
    {
        // Act
        var bounds = AnalysisPeriod.LastTwelveMonths.Bounds(Today)!.Value;

        // Assert
        bounds.From.Should().Be(new DateTime(2025, 10, 16));
        bounds.To.Should().Be(new DateTime(2026, 10, 16));
        (bounds.To - bounds.From).Days.Should().Be(365);
        bounds.Contains(new DateTime(2026, 10, 15, 23, 59, 59), DayBoundary.Midnight).Should().BeTrue();
        bounds.Contains(new DateTime(2025, 10, 15, 23, 59, 59), DayBoundary.Midnight).Should().BeFalse();
    }

    [Fact]
    public void LastTwelveMonths_PastTheDayBoundary_RunUntilTheBoundaryHourAfterToday()
    {
        // Arrange
        var bounds = AnalysisPeriod.LastTwelveMonths.Bounds(Today)!.Value;
        var fourOClock = new DayBoundary(4);

        // Act & Assert
        bounds.Contains(new DateTime(2026, 10, 16, 3, 0, 0), fourOClock).Should().BeTrue();
        bounds.Contains(new DateTime(2026, 10, 16, 4, 0, 0), fourOClock).Should().BeFalse();
        bounds.Contains(new DateTime(2025, 10, 16, 3, 0, 0), fourOClock).Should().BeFalse();
    }

    [Fact]
    public void LastThreeMonths_FollowsTheGivenToday()
    {
        // Act
        var bounds = AnalysisPeriod.LastThreeMonths.Bounds(new DateOnly(2026, 5, 31))!.Value;

        // Assert
        bounds.From.Should().Be(new DateTime(2026, 3, 1));
        bounds.To.Should().Be(new DateTime(2026, 6, 1));
    }

    [Theory]
    [InlineData(2024, false, false)]
    [InlineData(2025, true, false)]
    [InlineData(2026, true, true)]
    [InlineData(2027, false, false)]
    public void Bounds_OverlapAYearWithADayInThem_AndCoverOneWhollyInThem(int year, bool overlaps, bool covers)
    {
        // Arrange
        var bounds = new PeriodBounds(new DateTime(2025, 12, 31), new DateTime(2027, 1, 1));
        var start = new DateTime(year, 1, 1);
        var end = new DateTime(year + 1, 1, 1);

        // Act & Assert
        bounds.Overlaps(start, end).Should().Be(overlaps);
        bounds.Covers(start, end).Should().Be(covers);
    }

    [Fact]
    public void Labels_NameEachPeriodInEnglish()
    {
        // Act & Assert
        AnalysisPeriod.AllTime.Label.Should().Be("All time");
        AnalysisPeriod.LastTwelveMonths.Label.Should().Be("Last 12 months");
        AnalysisPeriod.LastThreeMonths.Label.Should().Be("Last 3 months");
        AnalysisPeriod.OfYear(2025).Label.Should().Be("2025");
        AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 1), new DateOnly(2026, 10, 1)).Label.Should().Be("Aug 2025 – Oct 2026");
        AnalysisPeriod.OfMonths(new DateOnly(2024, 3, 1), new DateOnly(2024, 8, 1)).Label.Should().Be("Mar – Aug 2024");
        AnalysisPeriod.OfMonths(new DateOnly(2025, 8, 1), new DateOnly(2025, 8, 1)).Label.Should().Be("Aug 2025");
    }
}

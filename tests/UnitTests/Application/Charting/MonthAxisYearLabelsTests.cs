using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class MonthAxisYearLabelsTests
{
    [Fact]
    public void HistoryFromNovember_NamesOnlyTheNextJanuary()
    {
        // Act
        var labels = MonthAxisYearLabels.Of(MonthsFrom(new DateOnly(2018, 11, 1), 5));

        // Assert
        labels.Should().Equal("", "", "2019", "", "");
    }

    [Fact]
    public void HistoryFromMarch_NamesItsFirstMonth_AndTheNextJanuary()
    {
        // Act
        var labels = MonthAxisYearLabels.Of(MonthsFrom(new DateOnly(2019, 3, 1), 12));

        // Assert
        labels.Should().Equal("2019", "", "", "", "", "", "", "", "", "", "2020", "");
    }

    [Fact]
    public void HistoryFromOctober_HasTheThreeMonthsItsFirstLabelNeeds()
    {
        // Act
        var labels = MonthAxisYearLabels.Of(MonthsFrom(new DateOnly(2018, 10, 1), 4));

        // Assert
        labels.Should().Equal("2018", "", "", "2019");
    }

    [Fact]
    public void HistoryWithinTheLastMonthsOfAYear_StillNamesIt()
    {
        // Act
        var labels = MonthAxisYearLabels.Of(MonthsFrom(new DateOnly(2025, 11, 1), 2));

        // Assert
        labels.Should().Equal("2025", "");
    }

    [Fact]
    public void EmptyAxis_HasNoLabels()
    {
        // Act
        var labels = MonthAxisYearLabels.Of([]);

        // Assert
        labels.Should().BeEmpty();
    }

    private static DateOnly[] MonthsFrom(DateOnly first, int count) =>
        [.. Enumerable.Range(0, count).Select(first.AddMonths)];
}

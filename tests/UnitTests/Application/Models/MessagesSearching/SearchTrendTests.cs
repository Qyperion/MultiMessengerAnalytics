using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.MessagesSearching;

public class SearchTrendTests
{
    private static readonly SearchTrendMember Ann = new("1", "Ann");
    private static readonly SearchTrendMember Bob = new("2", "Bob");
    private static readonly SearchTrendMember Cid = new("3", "Cid");
    private static readonly SearchTrendMember Dan = new("4", "Dan");

    // The chat began on 10 March 2022 and goes on: today is 20 August 2022.
    private static readonly CoveredDays Analysis = new(new DateTime(2022, 3, 10), new DateTime(2022, 8, 20));

    [Fact]
    public void Of_RunsOverTheAnalysisToItsCurrentMonth_WithZerosAroundAndBetweenTheMatches()
    {
        // Act
        var trend = Of([Match(Ann, 2022, 4, 3), Match(Bob, 2022, 6, 9), Match(Ann, 2022, 6, 30)]);

        // Assert
        trend.Months.Select(month => month.Label).Should().Equal("Mar 2022", "Apr 2022", "May 2022", "Jun 2022", "Jul 2022", "Aug 2022");
        trend.Months.Select(month => month.Total).Should().Equal(0, 1, 0, 2, 0, 0);
        trend.Months[3].Counts.Should().Equal(1, 1, 0);
        trend.FirstMatch.Should().Be(new DateTime(2022, 4, 3, 12, 0, 0));
        trend.LastMatch.Should().Be(new DateTime(2022, 6, 30, 12, 0, 0));
    }

    [Fact]
    public void Of_HatchesTheFirstMonthFromTheAnalysisStart_AndTheMonthStillInProgress()
    {
        // Act
        var trend = Of([Match(Ann, 2022, 5, 1)]);

        // Assert
        trend.PartialMonths.NotesByLabel.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["Mar 2022"] = "from 10 March",
            ["Aug 2022"] = "in progress",
        });
    }

    [Fact]
    public void Of_WithADateRange_RunsOverItsDaysWithinTheAnalysis_AndNamesWhereTheRangeCutsAMonthShort()
    {
        // Act
        var trend = Of([Match(Ann, 2022, 5, 1)], new SearchedDays(new DateOnly(2022, 4, 15), new DateOnly(2022, 6, 10)));

        // Assert
        trend.Months.Select(month => month.Label).Should().Equal("Apr 2022", "May 2022", "Jun 2022");
        trend.PartialMonths.NotesByLabel.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["Apr 2022"] = "from 15 April",
            ["Jun 2022"] = "to 10 June",
        });
    }

    [Fact]
    public void Of_WithADateRangeReachingPastTheAnalysis_KeepsToTheAnalysis()
    {
        // Act
        var trend = Of([Match(Ann, 2022, 5, 1)], new SearchedDays(new DateOnly(2021, 1, 1), new DateOnly(2023, 1, 1)));

        // Assert
        trend.Months.Select(month => month.Label).Should().Equal("Mar 2022", "Apr 2022", "May 2022", "Jun 2022", "Jul 2022", "Aug 2022");
        trend.PartialMonths.NotesByLabel.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["Mar 2022"] = "from 10 March",
            ["Aug 2022"] = "in progress",
        });
    }

    [Fact]
    public void Of_WithADateRangeWithinOneMonth_NamesBothItsEnds()
    {
        // Act
        var trend = Of([Match(Ann, 2022, 5, 12)], new SearchedDays(new DateOnly(2022, 5, 10), new DateOnly(2022, 5, 20)));

        // Assert
        trend.Months.Select(month => month.Label).Should().Equal("May 2022");
        trend.PartialMonths.NotesByLabel.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["May 2022"] = "from 10 May to 20 May",
        });
    }

    [Fact]
    public void Of_APrivateChat_KeepsEveryParticipantAsASeries()
    {
        // Act
        var trend = Of([Match(Bob, 2022, 5, 1)]);

        // Assert
        trend.Series.Should().Equal(new SearchTrendSeries("Ann", 0, "1"), new SearchTrendSeries("Bob", 1, "2"));
    }

    [Fact]
    public void Of_AGroup_KeepsTheTopMembersByMatches_AndFoldsTheRestIntoOthers()
    {
        // Act
        var trend = SearchTrend.Of(
            [Match(Cid, 2022, 5, 1), Match(Cid, 2022, 5, 2), Match(Bob, 2022, 5, 3), Match(Ann, 2022, 6, 1), Match(Dan, 2022, 6, 2)],
            [Ann, Bob, Cid, Dan], isGroup: true, topK: 2, Analysis, default)!;

        // Assert
        trend.Series.Select(series => (series.Name, series.MemberId)).Should().Equal(("Cid", "3"), ("Ann", "1"), ("Others (2)", null));
        trend.Months.Single(month => month.Label == "May 2022").Counts.Should().Equal(2, 0, 1);
        trend.Months.Single(month => month.Label == "Jun 2022").Counts.Should().Equal(0, 1, 1);
    }

    [Fact]
    public void BusiestMonth_OfATie_IsTheEarliest()
    {
        // Act
        var trend = Of([Match(Ann, 2022, 6, 1), Match(Ann, 2022, 6, 2), Match(Bob, 2022, 4, 1), Match(Bob, 2022, 4, 2)]);

        // Assert
        trend.BusiestMonth.Label.Should().Be("Apr 2022");
        trend.BusiestMonth.Total.Should().Be(2);
    }

    [Fact]
    public void DaysOf_AMonth_IsTheWholeMonth_WithinTheAnalysis()
    {
        // Arrange
        var trend = Of([Match(Ann, 2022, 5, 1)]);

        // Act
        var first = trend.DaysOf(trend.Months[0]);
        var middle = trend.DaysOf(trend.Months[2]);
        var current = trend.DaysOf(trend.Months[^1]);

        // Assert
        first.Should().Be(new SearchedDays(new DateOnly(2022, 3, 10), new DateOnly(2022, 3, 31)));
        middle.Should().Be(new SearchedDays(new DateOnly(2022, 5, 1), new DateOnly(2022, 5, 31)));
        current.Should().Be(new SearchedDays(new DateOnly(2022, 8, 1), new DateOnly(2022, 8, 20)));
    }

    [Fact]
    public void DaysOf_AMonthOfADateRange_KeepsToTheDaysTheSearchRanOver()
    {
        // Arrange
        var trend = Of([Match(Ann, 2022, 5, 12)], new SearchedDays(new DateOnly(2022, 5, 10), new DateOnly(2022, 5, 20)));

        // Act
        var may = trend.DaysOf(trend.Months.Single());

        // Assert
        may.Should().Be(new SearchedDays(new DateOnly(2022, 5, 10), new DateOnly(2022, 5, 20)));
    }

    [Fact]
    public void DaysOf_ADateRangeOfOneDay_IsThatDay()
    {
        // Arrange
        var trend = Of([Match(Ann, 2022, 5, 15)], new SearchedDays(new DateOnly(2022, 5, 15), new DateOnly(2022, 5, 15)));

        // Act
        var may = trend.DaysOf(trend.Months.Single());

        // Assert
        may.Should().Be(new SearchedDays(new DateOnly(2022, 5, 15), new DateOnly(2022, 5, 15)));
    }

    [Fact]
    public void DaysOf_ADateRangeOpenAtOneEnd_TakesThatEndFromTheMonthAndTheAnalysis()
    {
        // Arrange
        var fromMay = Of([Match(Ann, 2022, 5, 12)], new SearchedDays(new DateOnly(2022, 5, 10), null));
        var toMay = Of([Match(Ann, 2022, 4, 12)], new SearchedDays(null, new DateOnly(2022, 5, 20)));

        // Act & Assert
        fromMay.DaysOf(fromMay.Months[0]).Should().Be(new SearchedDays(new DateOnly(2022, 5, 10), new DateOnly(2022, 5, 31)));
        fromMay.DaysOf(fromMay.Months[^1]).Should().Be(new SearchedDays(new DateOnly(2022, 8, 1), new DateOnly(2022, 8, 20)));
        toMay.DaysOf(toMay.Months[0]).Should().Be(new SearchedDays(new DateOnly(2022, 3, 10), new DateOnly(2022, 3, 31)));
        toMay.DaysOf(toMay.Months[^1]).Should().Be(new SearchedDays(new DateOnly(2022, 5, 1), new DateOnly(2022, 5, 20)));
    }

    [Fact]
    public void DaysOf_TheMonthInProgress_OfADateRangeEndingToday_KeepsTodaysMatches()
    {
        // Arrange
        var trend = Of([Match(Ann, 2022, 8, 20)], new SearchedDays(new DateOnly(2022, 8, 5), new DateOnly(2022, 8, 20)));

        // Act
        var august = trend.DaysOf(trend.Months.Single());

        // Assert
        august.Should().Be(new SearchedDays(new DateOnly(2022, 8, 5), new DateOnly(2022, 8, 20)));
    }

    [Fact]
    public void DaysOf_TheMonthInProgress_KeepsTheMatchesOfTheNightAfterItsLastStatisticsDay()
    {
        // Arrange — the statistics day of 20 August runs to 04:00 on the 21st.
        var trend = Of([Match(Ann, 2022, 8, 20), Match(Bob, 2022, 8, 21, hour: 2)]);

        // Act
        var august = trend.DaysOf(trend.Months[^1]);

        // Assert
        august.Should().Be(new SearchedDays(new DateOnly(2022, 8, 1), new DateOnly(2022, 8, 21)));
    }

    [Fact]
    public void DaysOf_AMonthBegunByTheNightAlone_IsThatNight()
    {
        // Arrange — the statistics day running now is 31 August, on the calendar already 1 September.
        var trend = SearchTrend.Of(
            [Match(Ann, 2022, 8, 30), Match(Ann, 2022, 9, 1, hour: 1)], [Ann, Bob], isGroup: false, topK: 5,
            Analysis with { End = new DateTime(2022, 8, 31) }, default)!;

        // Act
        var september = trend.DaysOf(trend.Months[^1]);

        // Assert
        september.Should().Be(new SearchedDays(new DateOnly(2022, 9, 1), new DateOnly(2022, 9, 1)));
    }

    [Fact]
    public void Of_NoMatches_IsNull()
    {
        // Act
        var trend = SearchTrend.Of([], [Ann, Bob], isGroup: false, topK: 5, Analysis, default);

        // Assert
        trend.Should().BeNull();
    }

    private static SearchTrend Of(IReadOnlyList<MessageViewModel> matches, SearchedDays searched = default) =>
        SearchTrend.Of(matches, [Ann, Bob], isGroup: false, topK: 5, Analysis, searched)!;

    private static MessageViewModel Match(SearchTrendMember from, int year, int month, int day, int hour = 12) =>
        new(new Message { MessageId = $"{from.Id}-{year}-{month}-{day}", FromId = from.Id, Date = new DateTime(year, month, day, hour, 0, 0), Text = "hit" }, from.Name);
}

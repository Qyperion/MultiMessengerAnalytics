using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Trends;

public class ActiveAuthorsTimelineTests
{
    [Fact]
    public void Timeline_MeasuresDistinctAuthors_NotVolume()
    {
        // January: one person's 5-message monologue. February: three people speak once each.

        // Arrange
        var messages = new List<Message>
        {
            Msg("u1", new DateTime(2024, 1, 5, 9, 0, 0)),
            Msg("u1", new DateTime(2024, 1, 5, 9, 1, 0)),
            Msg("u1", new DateTime(2024, 1, 5, 9, 2, 0)),
            Msg("u1", new DateTime(2024, 1, 5, 9, 3, 0)),
            Msg("u1", new DateTime(2024, 1, 5, 9, 4, 0)),
            Msg("u1", new DateTime(2024, 2, 5, 9, 0, 0)),
            Msg("u2", new DateTime(2024, 2, 5, 9, 1, 0)),
            Msg("u3", new DateTime(2024, 2, 5, 9, 2, 0)),
        };

        var timeline = new ActiveAuthorsTimeline(messages, DayBoundary.Default);

        // Act
        var months = timeline.PointsByGrouping[ActivityChartGrouping.Month];

        // Assert
        months.Should().HaveCount(2);
        months[0].DistinctAuthors.Should().Be(1);
        months[0].MessagesCount.Should().Be(5);
        months[1].DistinctAuthors.Should().Be(3);
        months[1].MessagesCount.Should().Be(3);

        var peak = timeline.PeaksByGrouping[ActivityChartGrouping.Month];
        peak.PeriodStart.Should().Be(new DateTime(2024, 2, 1));
        peak.DistinctAuthors.Should().Be(3);
    }

    [Fact]
    public void Peak_PrefersMoreMessages_WhenDistinctAuthorsTie()
    {
        // Both months have two distinct authors; February sent more messages, so it wins the tie.

        // Arrange
        var messages = new List<Message>
        {
            Msg("u1", new DateTime(2024, 1, 5, 9, 0, 0)),
            Msg("u2", new DateTime(2024, 1, 5, 9, 1, 0)),
            Msg("u1", new DateTime(2024, 2, 5, 9, 0, 0)),
            Msg("u1", new DateTime(2024, 2, 5, 9, 1, 0)),
            Msg("u2", new DateTime(2024, 2, 5, 9, 2, 0)),
        };

        // Act
        var peak = new ActiveAuthorsTimeline(messages, DayBoundary.Default).PeaksByGrouping[ActivityChartGrouping.Month];

        // Assert
        peak.PeriodStart.Should().Be(new DateTime(2024, 2, 1));
        peak.DistinctAuthors.Should().Be(2);
        peak.MessagesCount.Should().Be(3);
    }

    [Fact]
    public void Peak_PrefersEarlierPeriod_OnFullTie()
    {
        // January and March are identical (2 authors, 2 messages); the earlier period wins. February has fewer authors.

        // Arrange
        var messages = new List<Message>
        {
            Msg("u1", new DateTime(2024, 1, 5, 9, 0, 0)),
            Msg("u2", new DateTime(2024, 1, 5, 9, 1, 0)),
            Msg("u3", new DateTime(2024, 2, 5, 9, 0, 0)),
            Msg("u1", new DateTime(2024, 3, 5, 9, 0, 0)),
            Msg("u2", new DateTime(2024, 3, 5, 9, 1, 0)),
        };

        // Act
        var peak = new ActiveAuthorsTimeline(messages, DayBoundary.Default).PeaksByGrouping[ActivityChartGrouping.Month];

        // Assert
        peak.PeriodStart.Should().Be(new DateTime(2024, 1, 1));
    }

    [Fact]
    public void Timeline_KeepsEmptyPeriods_AsGaps()
    {
        // Arrange
        var messages = new List<Message>
        {
            Msg("u1", new DateTime(2024, 1, 5, 9, 0, 0)),
            Msg("u2", new DateTime(2024, 3, 5, 9, 0, 0)),
        };

        // Act
        var months = new ActiveAuthorsTimeline(messages, DayBoundary.Default).PointsByGrouping[ActivityChartGrouping.Month];

        // Assert
        months.Should().HaveCount(3);
        months[1].PeriodStart.Should().Be(new DateTime(2024, 2, 1));
        months[1].DistinctAuthors.Should().Be(0);
        months[1].MessagesCount.Should().Be(0);
    }

    [Fact]
    public void Timeline_RollsUpDistinctAuthors_AtCoarserGrouping()
    {
        // Arrange
        var messages = new List<Message>
        {
            Msg("u1", new DateTime(2024, 1, 5, 9, 0, 0)),
            Msg("u2", new DateTime(2024, 7, 5, 9, 0, 0)),
        };

        // Act
        var years = new ActiveAuthorsTimeline(messages, DayBoundary.Default).PointsByGrouping[ActivityChartGrouping.Year];

        // Assert
        years.Should().ContainSingle();
        years[0].PeriodStart.Should().Be(new DateTime(2024, 1, 1));
        years[0].DistinctAuthors.Should().Be(2);
    }

    [Fact]
    public void Timeline_IsEmpty_WhenNoAuthoredMessages()
    {
        // Service messages carry an empty FromId, so they never count as active authors.

        // Arrange
        var messages = new List<Message>
        {
            Msg(string.Empty, new DateTime(2024, 1, 5, 9, 0, 0)),
            Msg(string.Empty, new DateTime(2024, 1, 5, 9, 1, 0)),
        };

        // Act
        var timeline = new ActiveAuthorsTimeline(messages, DayBoundary.Default);

        // Assert
        timeline.PointsByGrouping[ActivityChartGrouping.Month].Should().BeEmpty();
        timeline.PeaksByGrouping.Should().BeEmpty();
    }

    [Fact]
    public void DayPeak_MatchesHighlightsLiveliestDay()
    {
        // Day 1 is biggest by volume (one author); day 2 is liveliest (three authors).

        // Arrange
        var day1 = new DateTime(2024, 1, 1);
        var day2 = new DateTime(2024, 1, 2);
        var messages = new List<Message>
        {
            Msg("u1", day1.AddHours(9)),
            Msg("u1", day1.AddHours(10)),
            Msg("u1", day1.AddHours(11)),
            Msg("u1", day1.AddHours(12)),
            Msg("u1", day2.AddHours(9)),
            Msg("u2", day2.AddHours(10)),
            Msg("u3", day2.AddHours(11)),
        };
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Alice" },
            new() { Id = "u2", FirstName = "Bob" },
            new() { Id = "u3", FirstName = "Cara" },
        };

        var dayPeak = new ActiveAuthorsTimeline(messages, DayBoundary.Default).PeaksByGrouping[ActivityChartGrouping.Day];

        // Act
        var highlights = Analyses.Highlights(messages, users);

        // Assert
        highlights.LiveliestDay.Should().NotBeNull();
        dayPeak.PeriodStart.Should().Be(highlights.LiveliestDay!.Date);
        dayPeak.DistinctAuthors.Should().Be(highlights.LiveliestDay.DistinctAuthors);
        dayPeak.MessagesCount.Should().Be(highlights.LiveliestDay.MessagesCount);
        dayPeak.PeriodStart.Should().Be(day2);
    }

    private static Message Msg(string fromId, DateTime date) => new()
    {
        MessageId = $"{fromId}-{date.Ticks}",
        FromId = fromId,
        Date = date,
        Text = "x",
    };
}

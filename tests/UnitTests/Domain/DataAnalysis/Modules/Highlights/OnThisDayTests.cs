using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Highlights;

public class OnThisDayTests
{
    private static readonly DayBoundary Boundary = DayBoundary.Midnight;

    [Fact]
    public void LastActiveDay_IsTheDayOfTheLatestAuthoredMessage()
    {
        var messages = new[]
        {
            Message("1", "a", new DateTime(2024, 5, 1, 10, 0, 0)),
            Message("2", "b", new DateTime(2025, 3, 2, 3, 0, 0)),
            new Message { MessageId = "3", Date = new DateTime(2025, 6, 1) },
        };

        OnThisDay.LastActiveDay(messages, new DayBoundary(4)).Should().Be(new DateTime(2025, 3, 1));
        OnThisDay.LastActiveDay([], Boundary).Should().BeNull();
    }

    [Fact]
    public void Before_TakesThisYearsDayOnlyOnceItHasPassed()
    {
        var messages = new[]
        {
            Message("1", "a", new DateTime(2023, 3, 1, 9, 0, 0)),
            Message("2", "a", new DateTime(2025, 3, 1, 9, 0, 0)),
            Message("3", "a", new DateTime(2025, 8, 10, 9, 0, 0)),
            Message("4", "a", new DateTime(2025, 10, 5, 9, 0, 0)),
        };
        var anchor = new DateTime(2025, 10, 5);

        OnThisDay.Before(messages, Boundary, anchor, 3, 1).Select(year => year.Day.Year).Should().Equal(2025, 2023);
        OnThisDay.Before(messages, Boundary, anchor, 10, 5).Should().BeEmpty();
        OnThisDay.Before(messages, Boundary, new DateTime(2025, 8, 1), 8, 10).Should().BeEmpty();
    }

    [Fact]
    public void Before_MatchesTwentyNinthOfFebruaryOnlyInLeapYears()
    {
        var messages = new[]
        {
            Message("1", "a", new DateTime(2024, 2, 29, 9, 0, 0)),
            Message("2", "a", new DateTime(2023, 3, 1, 9, 0, 0)),
        };

        OnThisDay.Before(messages, Boundary, new DateTime(2026, 1, 1), 2, 29)
            .Should().ContainSingle().Which.Day.Should().Be(new DateTime(2024, 2, 29));
    }

    [Fact]
    public void Before_CountsByStatisticalDays()
    {
        var messages = new[] { Message("1", "a", new DateTime(2024, 3, 2, 2, 0, 0)) };

        OnThisDay.Before(messages, new DayBoundary(4), new DateTime(2026, 1, 1), 3, 1)
            .Should().ContainSingle().Which.MessagesCount.Should().Be(1);
    }

    [Fact]
    public void Before_KeepsTheOrderOfMessagesSentWithinOneSecond()
    {
        var second = new DateTime(2024, 3, 1, 9, 0, 0);
        var messages = new[]
        {
            Message("12", "b", second, "second"),
            Message("11", "a", second, "first"),
        };

        var year = OnThisDay.Before(messages, Boundary, new DateTime(2026, 1, 1), 3, 1).Single();

        year.FirstRuns.Select(run => run.First.Text).Should().Equal("first", "second");
    }

    [Fact]
    public void Before_FoldsIdenticalShortMessagesInARow()
    {
        var day = new DateTime(2024, 3, 1, 9, 0, 0);
        var messages = new[]
        {
            Message("1", "a", day, "Who comes?"),
            Message("2", "b", day.AddMinutes(1), "+"),
            Message("3", "c", day.AddMinutes(2), " + "),
            Message("4", "c", day.AddMinutes(3), "+"),
            Message("5", "d", day.AddMinutes(4), "OK"),
            Message("6", "e", day.AddMinutes(5), "ok"),
            Message("7", "f", day.AddMinutes(6), "later"),
        };

        var year = OnThisDay.Before(messages, Boundary, new DateTime(2026, 1, 1), 3, 1).Single();

        year.MessagesCount.Should().Be(7);
        year.FirstRuns.Should().HaveCount(OnThisDay.ShownRuns);
        year.FirstRuns[0].Should().Be(new OnThisDayRun(messages[0], 1));
        year.FirstRuns[1].Should().Be(new OnThisDayRun(messages[1], 2));
        year.FirstRuns[2].Should().Be(new OnThisDayRun(messages[4], 2));
    }

    [Fact]
    public void Before_DoesNotFoldLongTextsOrMedia()
    {
        var day = new DateTime(2024, 3, 1, 9, 0, 0);
        var messages = new[]
        {
            Message("1", "a", day, "hello!"),
            Message("2", "b", day.AddMinutes(1), "hello!"),
            Message("3", "a", day.AddMinutes(2), "+", MediaType.Photo),
            Message("4", "b", day.AddMinutes(3), "+", MediaType.Photo),
        };

        var year = OnThisDay.Before(messages, Boundary, new DateTime(2026, 1, 1), 3, 1).Single();

        year.FirstRuns.Select(run => run.First).Should().Equal(messages.Take(OnThisDay.ShownRuns));
    }

    private static Message Message(string id, string fromId, DateTime date, string text = "text", MediaType media = MediaType.None) => new()
    {
        MessageId = id,
        FromId = fromId,
        Date = date,
        Text = text,
        Media = new() { Type = media },
    };
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class PeriodChangesTests
{
    private static readonly DateTime LastActiveDay = new(2024, 6, 30);

    private static readonly HashSet<string> NoneUnranked = new(StringComparer.Ordinal);

    // A 30-day window: 1–30 June, against 2–31 May.
    private static ChatSummary Chat(string id, int before, int now, bool startsInWindow = false)
    {
        var days = new List<(DateTime Day, int Count)>();
        if (!startsInWindow)
            days.Add((new DateTime(2024, 1, 1), 1));
        if (before > 0)
            days.Add((new DateTime(2024, 5, 10), before));
        if (now > 0)
            days.Add((new DateTime(2024, 6, 10), now));
        return Summaries.FromDays(id, days);
    }

    private static PeriodChanges Changes(int days, params ChatSummary[] chats) => new(chats, NoneUnranked, LastActiveDay, days);

    [Fact]
    public void TheWindow_EndsOnTheLastActiveDay_AndTheOneBeforeIsAsLong()
    {
        // Act
        var changes = Changes(30, Chat("a", 1, 1));

        // Assert
        changes.WindowStart.Should().Be(new DateTime(2024, 6, 1));
        changes.WindowEnd.Should().Be(LastActiveDay);
        changes.PreviousStart.Should().Be(new DateTime(2024, 5, 2));
        changes.PreviousEnd.Should().Be(new DateTime(2024, 5, 31));
    }

    [Fact]
    public void GrowthAndFall_CountOnlyChatsWithTheFloorInOneWindow()
    {
        // Arrange
        var chats = new[]
        {
            Chat("small-rise", 5, 15),
            Chat("rise", 20, 25),
            Chat("small-fall", 19, 0),
            Chat("fall", 30, 10),
        };

        // Act
        var changes = Changes(30, chats);

        // Assert
        changes.Risers.Select(change => change.DialogId).Should().Equal("rise");
        changes.Fallers.Select(change => change.DialogId).Should().Equal("fall");
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(31, true)]
    public void AChatsPercentage_NeedsItsWholeWindowBefore(int firstDayInMay, bool beganInPrevious)
    {
        // Arrange — the window before runs from 2 to 31 May, and the scope is older than it.
        var began = new DateTime(2024, 5, firstDayInMay);
        var chat = Summaries.FromDays("chat", [(began, 20), (new DateTime(2024, 5, 31), 20), (new DateTime(2024, 6, 10), 80)]);

        // Act
        var changes = Changes(30, chat, Chat("old", 1, 1));

        // Assert
        var change = changes.Risers.Should().ContainSingle().Subject;
        change.BeganInPrevious.Should().Be(beganInPrevious ? began : null);
        (change.ChangePercentage is null).Should().Be(beganInPrevious);
        changes.PreviousCoveredFrom.Should().BeNull();
    }

    [Fact]
    public void ANewChat_IsListedAsNew_NotAsGrowth()
    {
        // Act
        var changes = Changes(30, Chat("new", 0, 50, startsInWindow: true), Chat("rise", 20, 30));

        // Assert
        changes.NewChats.Select(change => change.DialogId).Should().Equal("new");
        changes.Risers.Select(change => change.DialogId).Should().Equal("rise");
    }

    [Theory]
    [InlineData(30, 10)]
    [InlineData(90, 13)]
    [InlineData(365, 52)]
    public void TheTrend_SplitsEachWindowIntoParts_OfAboutThreeDaysOrAWeek(int days, int parts)
    {
        // Arrange — a message every day of both windows.
        var everyDay = Enumerable.Range(0, 2 * days).Select(offset => (LastActiveDay.AddDays(-offset), 1));
        var chat = Summaries.FromDays("steady", everyDay);

        // Act
        var changes = Changes(days, chat);
        var trend = changes.TrendOf(chat);

        // Assert — the parts differ in length, the averages do not.
        changes.TrendBucketsPerWindow.Should().Be(parts);
        trend.Should().HaveCount(2 * parts).And.OnlyContain(perDay => Math.Abs(perDay - 1) < 1e-9);
    }

    [Fact]
    public void TheTrend_PutsTheWindowBeforeFirst_AsMessagesPerDay()
    {
        // Arrange — three messages on the first day before, six on the last day.
        var chat = Summaries.FromDays("edges", [(new DateTime(2024, 5, 2), 3), (LastActiveDay, 6), (new DateTime(2024, 3, 1), 9)]);

        // Act
        var trend = Changes(30, chat).TrendOf(chat);

        // Assert
        trend.Should().HaveCount(20);
        trend[0].Should().Be(1);
        trend[^1].Should().Be(2);
        trend.Skip(1).Take(18).Should().OnlyContain(perDay => perDay == 0);
    }
}

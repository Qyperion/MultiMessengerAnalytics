using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class ChatLifelinesTests
{
    private static readonly DateTime Start = new(2020, 1, 1, 12, 0, 0);

    private static readonly DayBoundary FourOClock = new(4);

    [Fact]
    public void Of_PutsTheOldestChatOnTop_AndKeepsTheGivenOrderOnTheSameDay()
    {
        // Arrange — busiest first, as the view hands them over.
        ChatLifespanPoint[] chats = [Chat("Busy", 300, 100, 5_000), Chat("Old", 0, 900, 40), Chat("Twin", 300, 400, 30)];

        // Act
        var lifelines = ChatLifelines.Of(chats, FourOClock, mostLines: null);

        // Assert
        lifelines.Lines.Select(line => line.Name).Should().Equal("Old", "Busy", "Twin");
        lifelines.ChatCount.Should().Be(3);
        lifelines.LeavesChatsOut.Should().BeFalse();
    }

    [Fact]
    public void Of_ShowsOnlyTheBusiestChats_WhenThereAreMoreThanFit_StillOldestOnTop()
    {
        // Arrange
        ChatLifespanPoint[] chats = [Chat("Busy", 300, 100, 5_000), Chat("Second", 100, 100, 900), Chat("Old", 0, 900, 40), Chat("Small", 50, 10, 3)];

        // Act
        var lifelines = ChatLifelines.Of(chats, FourOClock, mostLines: 2);

        // Assert
        lifelines.Lines.Select(line => line.Name).Should().Equal("Second", "Busy");
        lifelines.ChatCount.Should().Be(4);
        lifelines.LeavesChatsOut.Should().BeTrue();
    }

    [Fact]
    public void Of_TakesAMessagesDayFromTheDayBoundary_NotFromTheClock()
    {
        // Arrange — the first message at 03:00 still belongs to the day before.
        ChatLifespanPoint[] chats = [new("Night", new DateTime(2024, 5, 10, 3, 0, 0), new DateTime(2024, 5, 20, 5, 0, 0), 10, RecencyClass.Active)];

        // Act
        var line = ChatLifelines.Of(chats, FourOClock, mostLines: null).Lines.Single();

        // Assert
        line.FirstDay.Should().Be(new DateTime(2024, 5, 9));
        line.LastDay.Should().Be(new DateTime(2024, 5, 20));
        line.DrawnTo.Should().Be(new DateTime(2024, 5, 21), "the bar covers its last day");
    }

    [Fact]
    public void Of_DrawsAChatOfOneDay_WideEnoughToSee()
    {
        // Arrange — an axis of a thousand days.
        ChatLifespanPoint[] chats = [Chat("Long", 0, 999, 100), Chat("Blink", 500, 0, 2)];

        // Act
        var blink = ChatLifelines.Of(chats, FourOClock, mostLines: null).Lines.Single(line => line.Name == "Blink");

        // Assert
        (blink.DrawnTo - blink.FirstDay).TotalDays.Should().BeApproximately(1_000 * MemberLifelines.NarrowestSpanShare, 1e-6);
        blink.LastDay.Should().Be(blink.FirstDay);
    }

    [Fact]
    public void Of_NoChats_IsEmpty()
    {
        // Act & Assert
        ChatLifelines.Of([], FourOClock, mostLines: 30).Should().BeSameAs(ChatLifelines.Empty);
    }

    [Fact]
    public void Rows_NameOnlyTheRecencyClassesDrawn_MostRecentFirst()
    {
        // Arrange
        ChatLifespanPoint[] chats = [Chat("Gone", 0, 10, 5, RecencyClass.Dormant), Chat("Here", 5, 10, 5, RecencyClass.Active)];

        // Act
        var legend = TimelineRows.Of(ChatLifelines.Of(chats, FourOClock, mostLines: null)).Legend;

        // Assert
        legend.Select(entry => entry.Label).Should().Equal(RecencyStyle.Label(RecencyClass.Active), RecencyStyle.Label(RecencyClass.Dormant));
        legend.Select(entry => entry.Color).Should().Equal(RecencyStyle.ChartColor(RecencyClass.Active), RecencyStyle.ChartColor(RecencyClass.Dormant));
    }

    [Fact]
    public void Rows_Tooltip_NamesTheChat_ItsRecencyAndDays_AndItsMessages()
    {
        // Arrange
        var lifelines = ChatLifelines.Of([Chat("Ann", 0, 31, 1_500, RecencyClass.Fading), Chat("Blink", 3, 0, 1)], FourOClock, mostLines: null);

        // Act
        var rows = TimelineRows.Of(lifelines).Rows;
        var ann = rows[0].TooltipLines;
        var blink = rows[1].TooltipLines;

        // Assert
        ann.Should().HaveCount(3);
        ann[0].Should().Be("Ann");
        ann[1].Should().StartWith("Fading: ").And.Contain(" – ").And.Contain("2020");
        ann[2].Should().EndWith("500 messages");
        blink[1].Should().StartWith("Active: ").And.NotContain(" – ");
        blink[2].Should().Be("1 message");
    }

    private static ChatLifespanPoint Chat(string name, int startDay, int days, int messages, RecencyClass recency = RecencyClass.Active) =>
        new(name, Start.AddDays(startDay), Start.AddDays(startDay + days), messages, recency);
}

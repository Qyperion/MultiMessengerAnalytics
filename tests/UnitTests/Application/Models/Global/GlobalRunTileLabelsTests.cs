using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalRunTileLabelsTests
{
    private static readonly GlobalRunChat Chat = new()
    {
        Selection = new GlobalChatSelection { Id = "1" },
        Name = "Group chat",
        PeopleMessagesCount = 120,
    };

    [Fact]
    public void Legend_NamesEveryStateInItsOrder()
    {
        // Arrange
        GlobalRunChatStatus[] chats =
        [
            Status(GlobalRunChatState.Summarized),
            Status(GlobalRunChatState.Summarized),
            Status(GlobalRunChatState.Skipped),
            Status(GlobalRunChatState.Failed),
        ];

        // Act
        var legend = RunView.Legend(chats);

        // Assert
        legend.Should().Equal(
            ("summarized", 2), ("already up to date", 1), ("now", 0), ("queued", 0), ("empty", 0), ("failed", 1));
    }

    [Fact]
    public void FinishedResult_ReadsAsTheStateLabel_WithTheDurationOfASummarizedChat()
    {
        // Act & Assert
        GlobalRunLabels.FinishedResult(Status(GlobalRunChatState.Summarized) with { Duration = TimeSpan.FromSeconds(75) })
            .Should().Be("summarized in 1m 15s");
        GlobalRunLabels.FinishedResult(Status(GlobalRunChatState.Summarized)).Should().Be("summarized");
        GlobalRunLabels.FinishedResult(Status(GlobalRunChatState.Skipped)).Should().Be("already up to date");
        GlobalRunLabels.FinishedResult(Status(GlobalRunChatState.Empty)).Should().Be("empty");
        GlobalRunLabels.FinishedResult(Status(GlobalRunChatState.Removed)).Should().Be("removed");
        GlobalRunLabels.FinishedResult(Status(GlobalRunChatState.Failed)).Should().Be("failed");
    }

    [Fact]
    public void TileTitle_OfAChatThatFailedOrWasRemoved_EndsInItsReason_OrInItsState()
    {
        // Act & Assert
        GlobalRunLabels.TileTitle(Status(GlobalRunChatState.Failed) with { Reason = "flood wait" })
            .Should().Be("Group chat · 120 messages · flood wait");
        GlobalRunLabels.TileTitle(Status(GlobalRunChatState.Failed)).Should().Be("Group chat · 120 messages · failed");
        GlobalRunLabels.TileTitle(Status(GlobalRunChatState.Removed) with { Reason = "out of the list" })
            .Should().Be("Group chat · 120 messages · out of the list");
        GlobalRunLabels.TileTitle(Status(GlobalRunChatState.Summarized)).Should().Be("Group chat · 120 messages");
    }

    private static GlobalRunChatStatus Status(GlobalRunChatState state) => new() { Chat = Chat, State = state };

    private sealed class RunView : GlobalRunViewComponent
    {
        public static IReadOnlyList<(string Label, int Count)> Legend(IReadOnlyList<GlobalRunChatStatus> chats) =>
            [.. TileLegend(chats).Select(entry => (entry.Label, entry.Count))];
    }
}

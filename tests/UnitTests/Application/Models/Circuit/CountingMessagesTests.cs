using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class CountingMessagesTests
{
    [Fact]
    public void AListStillCounts_WhileAScoutRunsOrWaits_OrARefreshGoes()
    {
        // Arrange
        var queued = new ScopedAppState();
        queued.DialogScoutingQueue.AddLast(new DtoDialog { Id = "1" });

        // Act & Assert
        queued.IsCountingMessages.Should().BeTrue("the scout of the private chats has not begun");
        new ScopedAppState { IsScouting = true }.IsCountingMessages.Should().BeTrue();
        new ScopedAppState { IsGroupScouting = true }.IsCountingMessages.Should().BeTrue();
        new ScopedAppState { IsRefreshingConversations = true }.IsCountingMessages.Should().BeTrue();
        new ScopedAppState().IsCountingMessages.Should().BeFalse();
    }
}

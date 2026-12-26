using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.TestData.Worlds;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Worlds;

public class CrowdedListsTests
{
    [Fact]
    public async Task EveryChat_IsImported_AndEachKindFillsMoreThanAListsPage()
    {
        // Arrange
        var world = CrowdedLists.Create();

        // Act
        var imported = await ImportedTelegramExport.OfAsync(world);

        // Assert
        imported.Summary.Skipped.Should().BeEmpty();
        imported.Conversations.Should().HaveCount(world.Chats.Count);
        imported.Conversations.Count(conversation => conversation.Conversation.Kind == ConversationKind.Group).Should().Be(CrowdedLists.ChatsOfEachKind);
        imported.Conversations.Count(conversation => conversation.Conversation.Kind == ConversationKind.Channel).Should().Be(CrowdedLists.ChatsOfEachKind);
        imported.Conversations.Count(conversation => conversation.Conversation.Kind == ConversationKind.Private)
            .Should().Be(2 * CrowdedLists.ChatsOfEachKind, "the people's chats and the bots' both");
    }
}

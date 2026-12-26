using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalChatOutcomeTests
{
    private static readonly GlobalChatSelection Selection = new() { Kind = ConversationKind.Group, Id = TestPeople.GroupChatId };

    [Fact]
    public void For_TakesTheSelectionsKindAndId_AndTheConversationsTitle()
    {
        // Arrange
        var conversation = ConversationDescriptor.FromChat(new DtoChat { Id = TestPeople.GroupChatId, Title = "Group One" });

        // Act
        var outcome = GlobalChatOutcome.For(Selection, conversation, GlobalChatResult.Summarized);

        // Assert
        outcome.Should().Be(new GlobalChatOutcome
        {
            Kind = ConversationKind.Group,
            Id = TestPeople.GroupChatId,
            Name = "Group One",
            Result = GlobalChatResult.Summarized,
            Reason = null,
        });
    }

    [Fact]
    public void Failed_WithoutAConversation_HasNoName()
    {
        // Act
        var outcome = GlobalChatOutcome.Failed(Selection, null, GlobalChatOutcomeReasons.NotInConversationLists);

        // Assert
        outcome.Name.Should().BeEmpty();
        outcome.Result.Should().Be(GlobalChatResult.Failed);
        outcome.Reason.Should().Be(GlobalChatOutcomeReasons.NotInConversationLists);
    }
}

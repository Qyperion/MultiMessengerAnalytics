using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

public class ConversationParticipantsTests
{
    [Fact]
    public void Summarize_AGroupAuthorTheProviderNamedByMessage_KeepsThatNameInTheSummary()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var chat = WorkflowTestFactory.Chat("chat-1");
        var conversation = ConversationDescriptor.FromChat(chat);
        var people = new GroupPeople(
            new DtoChatRoster { Users = [WorkflowTestFactory.User("alice")] },
            [new DtoUser { Id = "left", FirstName = "Остап", LastName = "Вигаданий" }]);
        Message[] messages = [Written("me", "1"), Written("alice", "2"), Written("left", "3"), Written("ghost", "4")];

        // Act
        var summary = ConversationParticipants.Summarize(
            appState, conversation, people, messages, appState.AnalysisConfigurationOf(conversation), ZoneTimeline.Utc, CancellationToken.None);

        // Assert
        summary.Authors.Should().Contain(author => author.Id == "left").Which.Name.Should().Be("Остап Вигаданий");
        summary.Authors.Should().Contain(author => author.Id == "ghost").Which.Name.Should().Be(User.DeletedAccountName);
    }

    private static Message Written(string fromId, string messageId) => new()
    {
        MessageId = messageId,
        FromId = fromId,
        Date = WorkflowTestFactory.BaseDate.AddMinutes(int.Parse(messageId, System.Globalization.CultureInfo.InvariantCulture)),
        Text = "hello there friend",
    };
}

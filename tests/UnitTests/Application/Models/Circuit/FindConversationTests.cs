using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Circuit;

public class FindConversationTests
{
    private const string SharedId = "10";

    private static readonly ScopedAppState AppState = new()
    {
        Dialogs = [new DtoDialog { Id = SharedId, Recipient = new DtoUser { Id = SharedId } }],
        Chats = [new DtoChat { Id = SharedId, Title = "Group" }],
        Channels = [new DtoChannel { Id = SharedId, Title = "Channel", AccessHash = "777" }],
    };

    [Theory]
    [InlineData(ConversationKind.Private, DtoInputPeerType.User)]
    [InlineData(ConversationKind.Group, DtoInputPeerType.Chat)]
    [InlineData(ConversationKind.Channel, DtoInputPeerType.Channel)]
    public void AnIdSharedByAllKinds_FindsTheConversationOfTheKindAskedFor(ConversationKind kind, DtoInputPeerType expectedPeer)
    {
        // Act
        var found = AppState.FindConversation(kind, SharedId);

        // Assert
        found.Should().NotBeNull();
        found!.Kind.Should().Be(kind);
        found.InputPeer.PeerType.Should().Be(expectedPeer);
    }

    [Theory]
    [InlineData(ConversationKind.Private)]
    [InlineData(ConversationKind.Group)]
    [InlineData(ConversationKind.Channel)]
    public void AConversationTheListsDoNotHold_IsNull(ConversationKind kind) =>
        AppState.FindConversation(kind, "404").Should().BeNull();
}

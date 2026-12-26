using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportConversationTests
{
    private static readonly DateTime Last = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly DtoUser Partner = new() { Id = "7", FirstName = "Pat" };

    private static readonly Dictionary<string, int> ByParticipant = new(StringComparer.Ordinal) { ["7"] = 2 };

    [Fact]
    public void Private_ListsTheChatAsADialogWithThePartner_UnderTheChatsId()
    {
        var conversation = ExportConversation.Private("7", Partner, [Partner], ByParticipant, new ExportChatEnd(2, "20", Last), ProviderData.Calls);

        conversation.Should().BeEquivalentTo(
            new { Kind = ConversationKind.Private, Id = "7", Chat = (DtoChat?)null, JoinKey = (string?)null },
            options => options.ExcludingMissingMembers());
        conversation.Dialog.Should().BeEquivalentTo(
            new { Id = new { Id = "7" }, Recipient = Partner, MessagesCount = 2, LastMessageId = "20", LastMessageDate = Last, Data = ProviderData.Calls },
            options => options.ExcludingMissingMembers());
        conversation.Patches.Should().BeSameAs(ExportMessagePatches.None);
    }

    [Fact]
    public void Group_ListsTheChatAsAGroup_WithItsTitleAndMembers()
    {
        var conversation = ExportConversation.Group("g1", "Team", 5, [Partner], ByParticipant, new ExportChatEnd(2, "20", Last));

        conversation.Kind.Should().Be(ConversationKind.Group);
        conversation.Dialog.Should().BeNull();
        conversation.Chat.Should().BeEquivalentTo(
            new { Id = "g1", Title = "Team", MembersCount = 5, MessagesCount = 2, LastMessageId = "20", LastMessageDate = Last, Data = (ProviderData?)null },
            options => options.ExcludingMissingMembers());
    }

    [Fact]
    public void ChatEnd_OfMessages_IsTheirCountAndTheLastOne_AndOfNoneIsEmpty()
    {
        List<DtoMessage> messages = [new() { MessageId = "1", Date = Last.AddDays(-1) }, new() { MessageId = "2", Date = Last }];

        ExportChatEnd.Of(messages).Should().Be(new ExportChatEnd(2, "2", Last));
        ExportChatEnd.Of([]).Should().Be(new ExportChatEnd(0, null, null));
    }

    [Fact]
    public void NoPatches_ChangeNoMessage()
    {
        var message = new DtoMessage { MessageId = "1" };

        ExportMessagePatches.None.ApplyTo(message).Should().BeFalse();
        ExportMessagePatches.None.MessageIds.Should().BeEmpty();
    }
}

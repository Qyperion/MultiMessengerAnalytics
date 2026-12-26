using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Reading;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport.Mapping;

public class TelegramExportChatAssemblerTests
{
    private const long Ann = 11;
    private const long Bo = 12;
    private const long SecondBo = 13;

    private readonly TelegramExportDiagnostics _diagnostics = new();

    private (ExportConversation Conversation, List<DtoMessage> Messages) Assemble(
        string type, long chatId, string? name, DtoUser? owner, params string[] messages)
    {
        var assembler = new TelegramExportChatAssembler(
            new TelegramExportChatHeader(name, type, chatId, IsLeft: false), TelegramExportChatTypes.Parse(type), chatId, _diagnostics);
        var taken = messages.Select(message => assembler.Add(TelegramExportJson.Parse(message))).OfType<DtoMessage>().ToList();
        return (assembler.Complete(owner), taken);
    }

    private (ExportConversation Conversation, List<DtoMessage> Messages) AssembleGroup(params string[] messages) =>
        Assemble("private_group", 3003, "Team", owner: null, messages);

    [Fact]
    public void Complete_MembersNamedOnce_ResolveToTheirIds()
    {
        // Arrange
        var (conversation, messages) = AssembleGroup(
            TelegramExportJson.Service(1, "create_group", Ann, "Ann Author", "\"members\": [ \"Ann Author\", \"Bo Member\" ]"),
            TelegramExportJson.Message(2, Bo, "Bo Member"),
            TelegramExportJson.Service(3, "remove_members", Ann, "Ann Author", "\"members\": [ \"Bo Member\" ]"));

        // Act
        var changed = messages.Select(conversation.Patches.ApplyTo).ToList();

        // Assert
        changed.Should().Equal(true, false, true);
        messages[0].ServiceAction.Should().BeEquivalentTo(
            new DtoServiceAction { Type = DtoMembershipEventType.Joined, ActorUserId = "11", AffectedUserIds = ["11", "12"] });
        messages[2].ServiceAction.Should().BeEquivalentTo(
            new DtoServiceAction { Type = DtoMembershipEventType.Left, ActorUserId = "11", AffectedUserIds = ["12"] });
        conversation.Patches.MessageIds.Should().BeEquivalentTo("1", "3");
    }

    [Fact]
    public void Complete_AnEventOfTheGroupItself_NamesNoOne_AndAddsNoParticipant()
    {
        // Act
        var (conversation, messages) = Assemble("private_supergroup", 5005, "Notes", owner: null,
            TelegramExportJson.Message(1, Ann, "Ann Author"),
            """{ "id": 2, "type": "service", "date_unixtime": "1700000002", "actor": "Notes", "actor_id": "channel5005", "action": "pin_message", "message_id": 1 }""");

        // Assert
        messages[1].ServiceEvent.Should().BeEquivalentTo(new DtoServiceEvent { Kind = DtoServiceEventKind.Pinned, TargetMessageId = "1" });
        conversation.Participants.Select(participant => participant.Id.Id).Should().Equal("11");
        conversation.Patches.PinnedMessageIds.Should().BeEquivalentTo("1");
    }

    [Fact]
    public void Complete_MemberNameSharedOrUnknownOrMissing_StaysAnUnknownMember()
    {
        // Arrange
        var (conversation, messages) = AssembleGroup(
            TelegramExportJson.Message(1, Bo, "Bo Member"),
            TelegramExportJson.Message(2, SecondBo, "Bo Member"),
            TelegramExportJson.Service(3, "invite_members", Ann, "Ann Author", "\"members\": [ \"Bo Member\" ]"),
            TelegramExportJson.Service(4, "invite_members", Ann, "Ann Author", "\"members\": [ \"Silent Stranger\", \"Ann Author\" ]"),
            TelegramExportJson.Service(5, "invite_members", Ann, "Ann Author", "\"members\": [ null ]"),
            TelegramExportJson.Service(6, "remove_members", Bo, "Bo Member", "\"members\": [ \"Bo Member\" ]"));

        // Act
        foreach (var message in messages)
            conversation.Patches.ApplyTo(message);

        // Assert
        // A member who leaves is the actor, whoever else shares the name; an unmatched one is an empty id, never the
        // actor joining themself.
        messages.Skip(2).Select(message => message.ServiceAction?.AffectedUserIds).Should().BeEquivalentTo(
            new List<string>[] { [""], ["", "11"], [""], ["12"] }, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Complete_Pins_MarkTheMessagesTheyPointAt()
    {
        // Arrange
        var (conversation, messages) = AssembleGroup(
            TelegramExportJson.Message(1, Ann),
            TelegramExportJson.Message(2, Ann),
            TelegramExportJson.Service(3, "pin_message", Ann, extra: "\"message_id\": 1"));

        // Act
        var changed = messages.Select(conversation.Patches.ApplyTo).ToList();

        // Assert
        changed.Should().Equal(true, false, false);
        messages.Select(message => message.IsPinned).Should().Equal(true, false, false);
        conversation.Patches.PinnedMessageIds.Should().BeEquivalentTo("1");
    }

    [Fact]
    public void Add_RepeatedMessageId_KeepsTheFirst()
    {
        // Act
        var (conversation, messages) = AssembleGroup(
            TelegramExportJson.Message(1, Ann, extra: "\"text\": \"first\""),
            TelegramExportJson.Message(1, Bo, extra: "\"text\": \"again\""),
            TelegramExportJson.Message(2, Ann));

        // Assert
        messages.Select(message => message.Text).Should().Equal("first", string.Empty);
        conversation.Chat!.MessagesCount.Should().Be(2);
    }

    [Fact]
    public void Complete_Group_ListsEveryoneWhoWroteOrActedUnderTheirLatestName_ButNoOneTheExportNeverNames()
    {
        // Act
        var (conversation, _) = AssembleGroup(
            TelegramExportJson.Message(1, Ann, "Ann"),
            TelegramExportJson.Service(2, "take_screenshot", Bo, "Bo Member"),
            TelegramExportJson.Message(3, Ann, "Ann Author  Jr"),
            TelegramExportJson.Message(4, SecondBo, from: null),
            TelegramExportJson.Message(5, Ann, from: null));

        // Assert
        conversation.Kind.Should().Be(ConversationKind.Group);
        conversation.Dialog.Should().BeNull();
        conversation.Channel.Should().BeNull();
        conversation.Chat.Should().Be(new DtoChat
        {
            Id = "3003",
            Title = "Team",
            MembersCount = 3,
            MessagesCount = 5,
            LastMessageId = "5",
            LastMessageDate = DateTimeOffset.FromUnixTimeSeconds(1_700_000_005).UtcDateTime,
        });
        conversation.Participants.Should().Equal(
            new DtoUser { Id = "11", FirstName = "Ann", LastName = "Author  Jr", UserName = string.Empty },
            new DtoUser { Id = "12", FirstName = "Bo", LastName = "Member", UserName = string.Empty });
        conversation.Participants[0].FullName.Should().Be("Ann Author  Jr");
    }

    [Fact]
    public void Complete_Supergroup_IsAGroupFromBeforeItsUpgradeOn_AndNamesTheChannelsThatWroteWithoutCountingThemAsMembers()
    {
        // Act
        var (conversation, messages) = Assemble("private_supergroup", 5005, "Hikers", owner: null,
            TelegramExportJson.Message(-999_999_999, Ann, "Ann Author"),
            TelegramExportJson.Message(-999_999_998, Bo, "Bo Member", extra: "\"reply_to_message_id\": -999999999"),
            TelegramExportJson.Post(2, 5005, "Hikers"));

        // Assert
        conversation.Kind.Should().Be(ConversationKind.Group);
        (conversation.Chat?.MembersCount, conversation.Chat?.LastMessageId).Should().Be((2, "2"));
        conversation.Participants.Select(author => (author.Id.Id, author.FullName)).Should().Equal(
            ("11", "Ann Author"), ("12", "Bo Member"), ("5005", "Hikers"));
        conversation.MessagesByParticipant.Keys.Should().BeEquivalentTo("11", "12");
        messages.Select(message => (message.FromId, message.ReplyToMessageId, message.IsPost)).Should().Equal(
            ("11", null, false), ("12", "-999999999", false), ("5005", null, false));
    }

    [Fact]
    public void Add_MessageOfATopic_AnswersOnlyTheMessageItNames_NotTheLineThatOpenedTheTopic()
    {
        // Act
        var (_, messages) = Assemble("private_supergroup", 5005, "Hikers", owner: null,
            TelegramExportJson.Service(1, "topic_created", Ann, "Ann Author", "\"title\": \"Routes\""),
            TelegramExportJson.Message(2, Ann, extra: "\"reply_to_message_id\": 1"),
            TelegramExportJson.Message(3, Bo, extra: "\"reply_to_message_id\": 2"));

        // Assert
        messages.Select(message => message.ReplyToMessageId).Should().Equal(null, null, "2");
    }

    [Theory]
    [InlineData("personal_chat", "Pat Partner", false, "Pat", "Partner")]
    [InlineData("bot_chat", "HelperBot", true, "HelperBot", "")]
    [InlineData("personal_chat", null, false, "", "")]
    public void Complete_ChatWithOnePerson_IsADialogNamedAfterThePartner(
        string type, string? name, bool expectedBot, string expectedFirstName, string expectedLastName)
    {
        // Act
        var (conversation, _) = Assemble(type, TelegramExportJson.PartnerId, name, owner: null,
            TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner"),
            TelegramExportJson.Message(2, TelegramExportJson.PartnerId, from: null));

        // Assert
        conversation.Kind.Should().Be(ConversationKind.Private);
        conversation.Id.Should().Be("2002");
        conversation.Dialog.Should().Be(new DtoDialog
        {
            Id = "2002",
            Recipient = new DtoUser { Id = "2002", IsBot = expectedBot, FirstName = expectedFirstName, LastName = expectedLastName, UserName = string.Empty },
            MessagesCount = 2,
            LastMessageId = "2",
            LastMessageDate = DateTimeOffset.FromUnixTimeSeconds(1_700_000_002).UtcDateTime,
        });
    }

    [Fact]
    public void Complete_SavedMessages_IsADialogWithTheOwner()
    {
        // Arrange
        var owner = new DtoUser { Id = "1001", FirstName = "Olive", LastName = "Owner", UserName = "olive", Phone = "0012" };

        // Act
        var (known, _) = Assemble("saved_messages", TelegramExportJson.OwnerId, name: null, owner, TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner"));
        var (unknown, _) = Assemble("saved_messages", TelegramExportJson.OwnerId, name: null, owner: null, TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner"));

        // Assert
        (known.Dialog?.Id.Id).Should().Be("1001");
        (known.Dialog?.Recipient).Should().BeSameAs(owner);
        (unknown.Dialog?.Recipient).Should().Be(new DtoUser { Id = "1001", FirstName = "Olive", LastName = "Owner", UserName = string.Empty });
    }

    [Fact]
    public void Complete_Channel_IsAChannelWithoutSubscriberData()
    {
        // Act
        var (conversation, messages) = Assemble("public_channel", 4004, "Daily News", owner: null,
            """{ "id": 1, "type": "message", "date_unixtime": "1700000001", "from": "Daily News", "from_id": "channel4004", "text": "post" }""",
            """{ "id": 3, "type": "message", "date_unixtime": "1700000003", "from": "Daily News", "from_id": "channel4004", "text": "newest" }""",
            """{ "id": 2, "type": "message", "date_unixtime": "1700000002", "from": "Daily News", "from_id": "channel4004", "text": "late" }""");

        // Assert
        conversation.Kind.Should().Be(ConversationKind.Channel);
        conversation.Channel.Should().Be(new DtoChannel
        {
            Id = "4004",
            Title = "Daily News",
            MessagesCount = 3,
            LastMessageId = "3",
            LastMessageDate = DateTimeOffset.FromUnixTimeSeconds(1_700_000_003).UtcDateTime,
        });
        conversation.Participants.Should().BeEmpty();
        messages.Should().OnlyContain(message => message.IsPost && message.FromId.Length == 0);
    }
}

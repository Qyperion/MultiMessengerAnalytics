using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport;

public class TelegramExportReaderTests
{
    private static readonly string EveryKindOfChat = string.Join(",",
        TelegramExportJson.Chat("saved_messages", TelegramExportJson.OwnerId, name: null, TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner")),
        TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
            TelegramExportJson.Message(2, TelegramExportJson.OwnerId, "Olive Owner"), TelegramExportJson.Message(3, TelegramExportJson.PartnerId, "Pat Partner")),
        TelegramExportJson.Chat("bot_chat", 2500, "HelperBot", TelegramExportJson.Message(4, 2500, "HelperBot")),
        TelegramExportJson.Chat("private_group", 3003, "Team",
            TelegramExportJson.Message(5, TelegramExportJson.OwnerId, "Olive Owner"),
            TelegramExportJson.Message(5, TelegramExportJson.OwnerId, "Olive Owner"),
            TelegramExportJson.Service(6, "summon_dragon", TelegramExportJson.PartnerId, "Pat Partner"),
            """{ "type": "message", "text": "no id" }"""),
        TelegramExportJson.Chat("private_supergroup", 5005, "Hikers", TelegramExportJson.Message(-999, 77), TelegramExportJson.Message(8, 77)),
        TelegramExportJson.Chat("public_channel", 4004, "Daily News",
            """{ "id": 9, "type": "message", "date_unixtime": "1800000000", "from": "Daily News", "from_id": "channel4004", "text": "post" }"""),
        TelegramExportJson.Chat("hologram_room", 6006, "Future", TelegramExportJson.Message(10, 77)),
        """{ "name": "No id", "type": "private_group", "messages": [] }""");

    private static readonly string LeftChats =
        TelegramExportJson.Chat("private_channel", 7007, "Old news", TelegramExportJson.Message(11, TelegramExportJson.OwnerId))
        + "," + TelegramExportJson.Chat("private_supergroup", 7008, "Old crowd");

    private static int? ListedMessagesOf(ExportConversation conversation) =>
        conversation.Dialog?.MessagesCount ?? conversation.Chat?.MessagesCount ?? conversation.Channel?.MessagesCount;

    private static Task<ExportSummary> ReadAsync(string json, RecordingCorpusSink sink, IProgress<ExportReadProgress>? progress = null)
    {
        var stream = new TricklingStream(Encoding.UTF8.GetBytes(json), bytesPerRead: 97);
        return TelegramExportReader.ReadAsync(stream, sink, progress, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ReadAsync_AnExportFromBeforeExactTimes_IsTurnedDownForWhatItIs_NotAsEmptyChats()
    {
        // Arrange — as Telegram Desktop wrote a message until June 2022.
        const string message = """
            { "id": 1, "type": "message", "date": "2021-03-04T10:20:30", "from": "Pat Partner", "from_id": "user2002", "text": "hi" }
            """;
        var export = TelegramExportJson.Full(TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", message));

        // Act
        var act = () => ReadAsync(export, new RecordingCorpusSink());

        // Assert
        var rejection = (await act.Should().ThrowAsync<TelegramExportFormatException>()).Which;
        rejection.Problem.Should().Be(TelegramExportFormatProblem.WithoutExactTimes);
        SignInErrorText.Describe(rejection, new TelegramExportConversationProviderInfo().ImportGuide).Should().Contain("June 2022");
    }

    [Fact]
    public async Task ReadAsync_FullExport_TakesTheSupportedChatsAndSaysWhatItPassedOver()
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(TelegramExportJson.Full(EveryKindOfChat, leftChats: LeftChats), sink);

        // Assert
        summary.Should().BeEquivalentTo(new ExportSummary
        {
            Owner = new DtoUser { Id = "1001", FirstName = "Olive", LastName = "Owner", UserName = "olive", Phone = "00123456789" },
            PrivateChats = 1,
            BotChats = 1,
            HasSavedMessages = true,
            Groups = 2,
            Channels = 1,
            Messages = 9,
            LatestMessageDate = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000).UtcDateTime,
            SkippedLeftChats = 2,
            SkippedUnknownChats = 2,
            UnknownChatTypes = ["hologram_room"],
            UnknownActions = ["summon_dragon"],
        });
        summary.Conversations.Should().Be(6);

        sink.Started.Select(conversation => (conversation.Kind, conversation.Id, conversation.Messages.Count)).Should().Equal(
            (ConversationKind.Private, "1001", 1),
            (ConversationKind.Private, "2002", 2),
            (ConversationKind.Private, "2500", 1),
            (ConversationKind.Group, "3003", 2),
            (ConversationKind.Group, "5005", 2),
            (ConversationKind.Channel, "4004", 1));
        sink.Completed.Select(conversation => (conversation.Kind, conversation.Id, ListedMessagesOf(conversation))).Should().Equal(
            sink.Started.Select(conversation => (conversation.Kind, conversation.Id, (int?)conversation.Messages.Count)));
        (sink.Completed[0].Dialog?.Recipient).Should().Be(summary.Owner);
    }

    [Fact]
    public async Task ReadAsync_ExportWithoutAccountSection_TellsTheOwnerFromTheChatsWithOnePerson()
    {
        // Arrange
        var chats = string.Join(",",
            TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
                TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner"), TelegramExportJson.Message(2, TelegramExportJson.PartnerId, "Pat Partner")),
            TelegramExportJson.Chat("personal_chat", 2100, "Quiet Friend", TelegramExportJson.Message(3, 2100, "Quiet Friend")),
            TelegramExportJson.Chat("bot_chat", 2500, "HelperBot", TelegramExportJson.Message(4, TelegramExportJson.OwnerId, "Olive Owner")));

        // Act
        var summary = await ReadAsync(TelegramExportJson.Full(chats, owner: null), new RecordingCorpusSink());

        // Assert
        summary.IsOwnerDerived.Should().BeTrue();
        summary.Owner.Should().Be(new DtoUser { Id = "1001", FirstName = "Olive", LastName = "Owner", UserName = string.Empty });
    }

    [Fact]
    public async Task ReadAsync_SingleGroupExport_HasNoOwner()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var chat = TelegramExportJson.Chat("private_group", 3003, "Team", TelegramExportJson.Message(1, 11), TelegramExportJson.Message(2, 12));

        // Act
        var summary = await ReadAsync(chat, sink);

        // Assert
        summary.Owner.Should().BeNull();
        summary.IsOwnerDerived.Should().BeFalse();
        summary.Groups.Should().Be(1);
        (sink.Completed.Should().ContainSingle().Which.Chat?.MembersCount).Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_OnlyChatsPassedOver_TakesNoChat_AndCountsThem()
    {
        // Arrange
        var json = TelegramExportJson.Full(
            TelegramExportJson.Chat("public_supergroup", 5005, "Crowd",
                TelegramExportJson.Service(1, "join_group_by_link", TelegramExportJson.OwnerId, "Olive Owner"),
                TelegramExportJson.Message(2, TelegramExportJson.OwnerId, "Olive Owner")),
            leftChats: LeftChats);

        // Act
        var summary = await ReadAsync(json, new RecordingCorpusSink());

        // Assert
        summary.Should().BeEquivalentTo(new ExportSummary
        {
            Owner = new DtoUser { Id = "1001", FirstName = "Olive", LastName = "Owner", UserName = "olive", Phone = "00123456789" },
            SkippedOwnMessagesGroups = 1,
            SkippedLeftChats = 2,
        });
    }

    [Fact]
    public async Task ReadAsync_RepliesAndVerificationCodes_ArePassedOverAsTelegramsOwnChats_NotAsUnknownOnes()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var json = TelegramExportJson.Full(string.Join(",",
            TelegramExportJson.Chat("replies", 1271266957, name: null, TelegramExportJson.Message(1, 11, "Ann Author")),
            TelegramExportJson.Chat("verification_codes", 489000, name: null, TelegramExportJson.Message(2, 489000, "Shop"))));

        // Act
        var summary = await ReadAsync(json, sink);

        // Assert
        summary.Should().BeEquivalentTo(new { SkippedServiceChats = 2, SkippedUnknownChats = 0, PrivateChats = 0, UnknownChatTypes = Array.Empty<string>() });
        sink.Started.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_SupergroupWhereTheOwnerAloneWrote_IsKept_WhenALineIsNotTheirs_OrTheFileIsOfThatChat()
    {
        // Arrange — a group's upgrade is a line of the group itself, which an export cut to one's own messages leaves out.
        const string upgrade = """
            { "id": 1, "type": "service", "date_unixtime": "1700000001", "actor": "Notes", "actor_id": "channel5005", "action": "migrate_from_group" }
            """;
        var ownMessage = TelegramExportJson.Message(2, TelegramExportJson.OwnerId, "Olive Owner");

        // Act
        var upgraded = await ReadAsync(
            TelegramExportJson.Full(TelegramExportJson.Chat("private_supergroup", 5005, "Notes", upgrade, ownMessage)), new RecordingCorpusSink());
        var single = await ReadAsync(TelegramExportJson.Chat("private_supergroup", 5005, "Notes", ownMessage), new RecordingCorpusSink());

        // Assert
        upgraded.Should().BeEquivalentTo(new { Groups = 1, SkippedOwnMessagesGroups = 0 });
        single.Should().BeEquivalentTo(new { Groups = 1, SkippedOwnMessagesGroups = 0 });
    }

    [Fact]
    public async Task ReadAsync_GroupWhoseMessagesNameMoreMembersThanAnalyzed_IsPassedOver_WithTheRowsWrittenOfIt()
    {
        // Arrange — the large group's 52nd author is the 51st member: the lines before and after it are not kept either.
        var sink = new RecordingCorpusSink();
        var largeGroup = Enumerable.Range(1, ProviderLimits.MaxGroupMembers + 1)
            .Select(member => TelegramExportJson.Message(member, 10 + member, $"Member {member}"))
            .Prepend(TelegramExportJson.Service(0, "edit_group_photo", 11, "Member 1"))
            .Append(TelegramExportJson.Message(ProviderLimits.MaxGroupMembers + 2, 11, "Member 1"))
            .ToArray();
        var fullGroup = Enumerable.Range(1, ProviderLimits.MaxGroupMembers)
            .Select(member => TelegramExportJson.Message(member, 10 + member, $"Member {member}"))
            .ToArray();
        var chats = string.Join(",",
            TelegramExportJson.Chat("private_group", 3003, "Crowd", largeGroup),
            TelegramExportJson.Chat("private_supergroup", 5005, "Large crowd", largeGroup),
            TelegramExportJson.Chat("private_group", 3004, "Team", fullGroup),
            TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Message(1, TelegramExportJson.PartnerId, "Pat Partner")));

        // Act
        var summary = await ReadAsync(TelegramExportJson.Full(chats), sink);

        // Assert
        summary.Should().BeEquivalentTo(new
        {
            PrivateChats = 1,
            Groups = 1,
            Messages = ProviderLimits.MaxGroupMembers + 1L,
            SkippedLargeGroups = 2,
            EmptyChats = 0,
        });
        sink.PassedOver.Should().Equal((ConversationKind.Group, "3003"), (ConversationKind.Group, "5005"));
        sink.Started.Select(conversation => conversation.Id).Should().Equal("3004", "2002");
        sink.Completed.Select(conversation => conversation.Id).Should().Equal("3004", "2002");
        (sink.Completed[0].Chat?.MembersCount).Should().Be(ProviderLimits.MaxGroupMembers);
    }

    [Fact]
    public async Task ReadAsync_ChatsWithNoMessageOfAPerson_ArePassedOverAsEmpty_AndTheirLinesCountNowhere()
    {
        // Arrange — the lines of the service carry no author; a channel counts only its posts.
        var sink = new RecordingCorpusSink();
        var chats = string.Join(",",
            TelegramExportJson.Chat("personal_chat", 2003, "Quinn Quiet",
                TelegramExportJson.Service(1, "take_screenshot", 2003, "Quinn Quiet", unixTime: 1_800_000_000),
                TelegramExportJson.Service(2, "pin_message", 2003, "Quinn Quiet", extra: "\"message_id\": 1")),
            TelegramExportJson.Chat("private_group", 4002, "Photo club",
                TelegramExportJson.Service(1, "edit_group_photo", TelegramExportJson.OwnerId, "Olive Owner"),
                TelegramExportJson.Service(2, "pin_message", TelegramExportJson.OwnerId, "Olive Owner", extra: "\"message_id\": 1")),
            TelegramExportJson.Chat("private_group", 4003, "Never used"),
            TelegramExportJson.Chat("private_channel", 5006, "Quiet channel",
                TelegramExportJson.Service(1, "pin_message", null, extra: "\"message_id\": 1")),
            TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
                TelegramExportJson.Service(1, "pin_message", TelegramExportJson.PartnerId, "Pat Partner", extra: "\"message_id\": 2"),
                TelegramExportJson.Message(2, TelegramExportJson.PartnerId, "Pat Partner"),
                TelegramExportJson.Service(3, "take_screenshot", TelegramExportJson.OwnerId, "Olive Owner")));

        // Act
        var summary = await ReadAsync(TelegramExportJson.Full(chats), sink);

        // Assert
        summary.Should().BeEquivalentTo(new
        {
            PrivateChats = 1,
            Groups = 0,
            Channels = 0,
            Messages = 3L,
            LatestMessageDate = DateTimeOffset.FromUnixTimeSeconds(1_700_000_003).UtcDateTime,
            EmptyChats = 4,
        });
        var kept = sink.Started.Should().ContainSingle().Which;
        kept.Id.Should().Be("2002");
        kept.Messages.Select(message => message.MessageId).Should().Equal("1", "2", "3");
        sink.Completed.Select(conversation => conversation.Id).Should().Equal("2002");
    }

    [Fact]
    public async Task ReadAsync_ExportOfOneChatWithNoMessageOfAPerson_TakesNoChat_AndCallsItEmpty()
    {
        // Arrange
        var chat = TelegramExportJson.Chat("personal_chat", 2003, "Quinn Quiet", TelegramExportJson.Service(1, "take_screenshot", 2003, "Quinn Quiet"));

        // Act
        var summary = await ReadAsync(chat, new RecordingCorpusSink());

        // Assert
        summary.Should().BeEquivalentTo(new { EmptyChats = 1, IsSingleChat = true, Conversations = 0 });
    }

    [Fact]
    public async Task ReadAsync_ReportsProgressThroughTheFile()
    {
        // Arrange
        var reports = new List<ExportReadProgress>();
        var json = TelegramExportJson.Full(EveryKindOfChat, leftChats: LeftChats);

        // Act
        await ReadAsync(json, new RecordingCorpusSink(), new SynchronousProgress<ExportReadProgress>(reports.Add));

        // Assert
        reports.Should().NotBeEmpty();
        reports.Select(report => report.BytesRead).Should().BeInAscendingOrder();
        reports[^1].Conversations.Should().Be(6);
        reports[^1].Messages.Should().Be(9);
        reports.Select(report => report.CurrentChatName).Should().Contain(["Pat Partner", "Team", "Daily News"]);
    }
}

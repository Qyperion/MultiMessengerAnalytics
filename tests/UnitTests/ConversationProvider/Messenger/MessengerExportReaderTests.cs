using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.MetaExport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger.MessengerJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.FileImports;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;

public class MessengerExportReaderTests
{
    private const string Cutover = "e2ee_cutover";

    private static readonly string OwnerId = MetaPeople.IdOf(Owner);

    private static async Task<MetaExportFormatException> RejectionOfAsync(MessengerExportArchive archive) =>
        (await FluentActions.Awaiting(() => archive.ReadAsync(new RecordingCorpusSink())).Should().ThrowAsync<MetaExportFormatException>()).Which;

    /// <summary>One chat with the partner, in the inbox.</summary>
    private static async Task<(ExportSummary Summary, List<DtoMessage> Messages)> ReadPrivateAsync(params string[] newestFirst)
    {
        var sink = new RecordingCorpusSink();
        var summary = await new MessengerExportArchive().Chat(PartnerFolder, Private(Partner, newestFirst)).ReadAsync(sink);
        return (summary, sink.Started[0].Messages);
    }

    private static MessengerExportArchive EveryBox() => new MessengerExportArchive()
        .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
        .Photo(PartnerFolder)
        .Chat(OtherFolder, Private(Other, Conversation(2, Other)), box: Cutover)
        .Chat("unavailable_4444444444444444", Private("Account Gone", Conversation(1, "Account Gone")), box: "archived_threads")
        .Chat("oldfriend_7777777777777777", Private("Old Friend", Conversation(1, "Old Friend")), box: "legacy_threads")
        .Chat("stranger_5555555555555555", Private("Sam Stranger", Conversation(1, "Sam Stranger")), box: "filtered_threads")
        .Chat("asker_6666666666666666", Private("Ann Asker", Conversation(1, "Ann Asker")), box: "message_requests");

    [Fact]
    public async Task ReadAsync_Boxes_TakesTheInboxTheCutoverTheArchivedAndTheOldThreads_AndCountsRequestsAndFilteredChatsPassedOver()
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await EveryBox().ReadAsync(sink);

        // Assert
        summary.Should().BeEquivalentTo(new ExportSummary
        {
            Part = MessengerExportParts.Export,
            Owner = new DtoUser { Id = OwnerId, FirstName = "Остап", LastName = "Тестовий", UserName = string.Empty },
            IsOwnerDerived = true,
            PrivateChats = 4,
            Messages = 6,
            LatestMessageDate = At(FirstTimestampMs + 1000),
            SkippedMessageRequests = 2,
        });
        sink.Started.Select(chat => chat.Id).Should().Equal(PartnerChatId, OtherChatId, "4444444444444444", "7777777777777777");
    }

    [Fact]
    public async Task ReadAsync_EveryKindOfChat_ThePartnerTakesTheChatsIdAndTheOwnerTheIdOfTheName()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new MessengerExportArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat(SelfFolder, Thread(Owner, [Owner], [Message(Owner, FirstTimestampMs + 9000, "a note to myself")]))
            .Chat(GroupFolder, Group("Team", [Owner, Partner, Other], Message(Other, FirstTimestampMs + 7000, "hi all")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        summary.Should().BeEquivalentTo(new { PrivateChats = 1, HasSavedMessages = true, Groups = 1, Messages = 4L });
        sink.Started.Select(chat => (chat.Kind, chat.Id)).Should().Equal(
            (ConversationKind.Private, PartnerChatId), (ConversationKind.Private, OwnerId), (ConversationKind.Group, GroupChatId));
        sink.Completed[0].Dialog!.Recipient!.Id.Id.Should().Be(PartnerChatId);
        sink.Started[0].Messages.Select(message => message.FromId).Should().Equal(OwnerId, PartnerChatId);
        sink.Completed[1].Dialog!.Recipient!.Id.Id.Should().Be(OwnerId);
        sink.Completed[2].Chat.Should().BeEquivalentTo(new { Id = GroupChatId, Title = "Team", MembersCount = 3 });
        sink.Started[2].Messages.Single().FromId.Should().Be(MetaPeople.IdOf(Other));
    }

    [Fact]
    public async Task ReadAsync_JoinKeys_NameTheCutoversPartnerOrGroupAndTheOwnerOfTheChatWithOneself()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new MessengerExportArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)), box: Cutover)
            .Chat(OtherFolder, Private(Other, Conversation(2, Other)))
            .Chat(GroupFolder, Group("Team", [Owner, Partner, Other], Message(Other, FirstTimestampMs, "hi")), box: Cutover)
            .Chat("club_7777777777777777", Group("Club", [Owner, Partner, Other], Message(Other, FirstTimestampMs, "hi")))
            .Chat(SelfFolder, Thread(Owner, [Owner], [Message(Owner, FirstTimestampMs, "note")]));

        // Act
        await archive.ReadAsync(sink);

        // Assert
        sink.Completed.Select(chat => chat.JoinKey).Should().Equal(Partner, null, "Team", null, Owner);
    }

    [Fact]
    public async Task ReadAsync_ChatOfMoreThanTwoWithoutTheGroupsLink_IsAGroup()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new MessengerExportArchive().Chat(GroupFolder, Thread("Team", [Owner, Partner, Other], [Message(Other, FirstTimestampMs, "hi")]));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        summary.Groups.Should().Be(1);
        sink.Started.Single().Kind.Should().Be(ConversationKind.Group);
    }

    [Theory]
    [InlineData(ProviderLimits.MaxGroupMembers, 1, 0)]
    [InlineData(ProviderLimits.MaxGroupMembers + 1, 0, 1)]
    public async Task ReadAsync_GroupOfMoreMembersThanTheAppAnalyzes_IsPassedOverAndCounted(int members, int groups, int skipped)
    {
        // Arrange
        string[] participants = [Owner, .. Enumerable.Range(1, members - 1).Select(index => $"Member {Number(index)}")];
        var archive = new MessengerExportArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat(GroupFolder, Group("Crowd", participants, Message(Owner, FirstTimestampMs, "hi")));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Groups.Should().Be(groups);
        summary.SkippedLargeGroups.Should().Be(skipped);
    }

    [Theory]
    [InlineData("Nobody")]
    [InlineData(Owner)]
    public async Task ReadAsync_ChatWithOnePersonWhoseTitleNamesNeitherOrBoth_IsPassedOverAndCounted(string title)
    {
        // Arrange
        var participants = title == Owner ? new[] { Owner, Owner } : [Partner, Owner];
        var archive = new MessengerExportArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat(OtherFolder, Thread(title, participants, Conversation(2, Partner)));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.PrivateChats.Should().Be(1);
        summary.SkippedUnclearChats.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadAsync_OnlyGroups_TheOwnerIsTheOneMemberEveryGroupHas(bool isOwnerInBoth)
    {
        // Arrange
        var archive = new MessengerExportArchive()
            .Chat(GroupFolder, Group("Team", [Owner, Partner, Other], Message(Other, FirstTimestampMs, "hi")))
            .Chat("club_7777777777777777", Group("Club", [isOwnerInBoth ? Owner : "Sam Third", Partner, "Ann Fourth"], Message(Partner, FirstTimestampMs, "hi")));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Owner?.Id.Id.Should().Be(isOwnerInBoth ? OwnerId : MetaPeople.IdOf(Partner));
    }

    [Theory]
    [InlineData("Ви та Мирослава тепер друзі.")]
    [InlineData("Привітайтеся з Мирослава.")]
    [InlineData("Мирослава Приклад надіслав вам запрошення в Messenger.")]
    [InlineData("Мирослава Приклад надіслала вам запрошення в Messenger.")]
    // English, not checked against an archive.
    [InlineData("You and Мирослава are now friends.")]
    [InlineData("You are now friends with Мирослава.")]
    [InlineData("Say hi to your new Facebook friend, Мирослава.")]
    public async Task ReadAsync_LineOfTheServiceNamingSomeoneOfTheChat_IsLeftOutAndCounted(string line)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            Message(Owner, FirstTimestampMs + 2000, "hello"), Message(Partner, FirstTimestampMs + 1000, line), Message(Owner, FirstTimestampMs, "hi"));

        // Assert
        messages.Select(message => message.Text).Should().Equal("hi", "hello");
        summary.ServiceLines.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_ChatOfNothingButLinesOfTheService_IsLeftOutAndCountedAsEmpty()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new MessengerExportArchive()
            .Chat(PartnerFolder, Private(Partner,
                Message(Partner, FirstTimestampMs + 1000, "Привітайтеся з Мирослава."),
                Message(Partner, FirstTimestampMs, "Ви та Мирослава тепер друзі.")))
            .Chat(OtherFolder, Private(Other, Conversation(2, Other)));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started.Select(chat => chat.Id).Should().Equal(OtherChatId);
        summary.EmptyChats.Should().Be(1);
        summary.ServiceLines.Should().Be(2);
        summary.PrivateChats.Should().Be(1);
    }

    [Theory]
    [InlineData("Привіт, Мирослава.")]
    [InlineData("Привітайтеся з мамою.")]
    [InlineData("Ви та Сашко тепер друзі.")]
    public async Task ReadAsync_TextOfTheShapeOfALineOfTheService_StaysAMessage(string text)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(Owner, FirstTimestampMs, text));

        // Assert
        messages.Single().Text.Should().Be(text);
        summary.ServiceLines.Should().Be(0);
    }

    /// <summary>One group of the owner, the partner and another, in the inbox.</summary>
    private static async Task<(ExportSummary Summary, List<DtoMessage> Messages)> ReadGroupAsync(params string[] newestFirst)
    {
        var sink = new RecordingCorpusSink();
        var summary = await new MessengerExportArchive().Chat(GroupFolder, Group("Team", [Owner, Partner, Other], newestFirst)).ReadAsync(sink);
        return (summary, sink.Started[0].Messages);
    }

    [Theory]
    [InlineData(Other, "Pat left the group.")]
    [InlineData(Owner, "You left the group.")]
    [InlineData(Other, "A contact left the group.")]
    [InlineData(Other, "Pat Partner joined the group.")]
    [InlineData(Other, "Pat added Sam Newcomer to the group.")]
    [InlineData(Owner, "You added Sam Newcomer and Ann Second to the group.")]
    [InlineData(Other, "Pat removed Sam Newcomer from the group.")]
    [InlineData(Other, "Pat named the group Weekend crew.")]
    [InlineData(Other, "Pat changed the group photo.")]
    [InlineData(Other, "Pat created the group.")]
    [InlineData(Other, "Pat set the nickname for Мирослава Приклад to Мира.")]
    [InlineData(Other, "Pat set your nickname to Boss.")]
    [InlineData(Other, "Pat set her own nickname to Patty.")]
    [InlineData(Other, "Pat cleared the nickname for Мирослава Приклад.")]
    [InlineData(Other, "Pat changed the theme to Love.")]
    [InlineData(Other, "Pat changed the chat theme.")]
    [InlineData(Other, "Pat set the quick reaction to 😂.")]
    [InlineData(Other, "Pat created a poll: Where shall we go?")]
    [InlineData(Other, "This poll is no longer available.")]
    [InlineData(Other, "Pat joined the video call.")]
    [InlineData(Partner, "Мирослава joined the call.")]
    public async Task ReadAsync_EnglishLineOfWhatWasDoneInAGroup_UnderWhoeverDidIt_IsLeftOutAndCounted(string sender, string line)
    {
        // Act
        var (summary, messages) = await ReadGroupAsync(
            Message(Owner, FirstTimestampMs + 2000, "hello"), Message(sender, FirstTimestampMs + 1000, line), Message(Partner, FirstTimestampMs, "hi"));

        // Assert
        messages.Select(message => message.Text).Should().Equal("hi", "hello");
        summary.ServiceLines.Should().Be(1);
    }

    [Theory]
    [InlineData(Partner, "Pat left the group.")]
    [InlineData(Other, "Pat left the group, sadly.")]
    [InlineData(Other, "Pat named the group Weekend crew\nand then went to sleep.")]
    public async Task ReadAsync_GroupsLineUnderSomeoneWhoDidNotDoIt_OrNotWhollyOfItsShape_StaysAMessage(string sender, string text)
    {
        // Act
        var (summary, messages) = await ReadGroupAsync(Message(sender, FirstTimestampMs, text));

        // Assert
        messages.Single().Text.Should().Be(text);
        summary.ServiceLines.Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_GroupsLineInAChatWithOnePerson_StaysAMessage()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(Partner, FirstTimestampMs, "Мирослава left the group."));

        // Assert
        messages.Single().Text.Should().Be("Мирослава left the group.");
        summary.ServiceLines.Should().Be(0);
    }

    [Theory]
    [InlineData(Partner, "Мирослава set the nickname for Ostap Testovyi to Ostap.")]
    [InlineData(Partner, "Мирослава Приклад set your nickname to Boss.")]
    [InlineData(Owner, "You set the nickname for Мирослава Приклад to Мира.")]
    [InlineData(Owner, "You cleared your nickname.")]
    [InlineData(Partner, "Мирослава changed the theme to Love.")]
    [InlineData(Partner, "A contact set the quick reaction to 😂.")]
    public async Task ReadAsync_EnglishLineOfANicknameThemeOrQuickReaction_InAChatWithOnePerson_IsLeftOutAndCounted(string sender, string line)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(Owner, FirstTimestampMs + 1000, "hi"), Message(sender, FirstTimestampMs, line));

        // Assert
        messages.Select(message => message.Text).Should().Equal("hi");
        summary.ServiceLines.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_NicknameLineUnderSomeoneWhoDidNotSetIt_StaysAMessage()
    {
        // Arrange
        const string text = "Мирослава set the nickname for Ostap Testovyi to Ostap.";

        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(Owner, FirstTimestampMs, text));

        // Assert
        messages.Single().Text.Should().Be(text);
        summary.ServiceLines.Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_LineThatTheTwoAreConnected_IsLeftOutAndCounted()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            Message(Owner, FirstTimestampMs + 1000, "hi"), Message(Partner, FirstTimestampMs, "You are now connected on Messenger"));

        // Assert
        messages.Select(message => message.Text).Should().Equal("hi");
        summary.ServiceLines.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_CallInAGroup_IsTheGroupsCall_NoOneMissed_AndThoseWhoJoinedItAreNoMessages()
    {
        // Act
        var (summary, messages) = await ReadGroupAsync(
            Message(Partner, FirstTimestampMs + 2000, "Мирослава joined the video call."),
            Message(Other, FirstTimestampMs + 1000, "Pat started a video call.", """ "call_duration": 0 """),
            Message(Owner, FirstTimestampMs, "call?"));

        // Assert
        messages.Select(message => (message.Text, message.Call.Type, message.Call.Duration, message.Call.DiscardReason)).Should().Equal(
            ("call?", DtoCallType.None, 0, DtoCallDiscardReason.None),
            (string.Empty, DtoCallType.GroupCall, 0, DtoCallDiscardReason.None));
        summary.ServiceLines.Should().Be(1);
    }

    [Theory]
    [InlineData(Partner, "Мирослава надіслала вкладення.")]
    [InlineData(Partner, "Мирослава надіслав посилання.")]
    [InlineData(Partner, "Мирослава Приклад надіслав вкладення.")]
    [InlineData(Partner, "Мирослава sent an attachment.")]
    [InlineData(Owner, "Ви надіслали вкладення.")]
    [InlineData(Owner, "You sent a link.")]
    public async Task ReadAsync_LineAboutAnAttachmentAlone_IsAnAttachmentTheExportLeftOut(string sender, string line)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(sender, FirstTimestampMs, line));

        // Assert
        messages.Single().Should().BeEquivalentTo(new { Text = string.Empty, Media = new { Type = DtoMediaType.Other } });
    }

    [Fact]
    public async Task ReadAsync_LineAboutAnAttachmentOfSomeoneElse_StaysAMessage()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(Message(Owner, FirstTimestampMs, "Мирослава надіслала вкладення."));

        // Assert
        messages.Single().Text.Should().Be("Мирослава надіслала вкладення.");
    }

    [Fact]
    public async Task ReadAsync_LineAboutAnAttachmentBesideASharedLink_IsLeftOutAndTheLinkKept()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(Partner, FirstTimestampMs, "Мирослава надіслала вкладення.",
            """ "share": { "link": "https://example.com/post", "share_text": "The page's own words" } """));

        // Assert
        messages.Single().Should().BeEquivalentTo(new
        {
            Text = string.Empty,
            Media = new { Type = DtoMediaType.WebLink, Url = "https://example.com/post" },
        });
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public async Task ReadAsync_EndingAfterTheAuthorsNameBesideSharedLinksTwice_IsLearnedAsALineAboutAnAttachment(int shares, bool isLearned)
    {
        // Arrange
        const string line = "Мирослава поділилася дописом.";
        var beside = Enumerable.Range(1, shares)
            .Select(index => Message(Partner, FirstTimestampMs + index, line, """ "share": { "link": "https://example.com/post" } """));

        // Act
        var (_, messages) = await ReadPrivateAsync([Message(Partner, FirstTimestampMs + 9000, line), .. beside.Reverse()]);

        // Assert
        messages[^1].Text.Should().Be(isLearned ? string.Empty : line);
        messages[^1].Media.Type.Should().Be(isLearned ? DtoMediaType.Other : DtoMediaType.None);
    }

    [Fact]
    public async Task ReadAsync_SharedLinkWithTheSendersWords_KeepsThemButNeverTheLinkedPagesCaption()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(
            Message(Partner, FirstTimestampMs + 1000, "https://example.com/a", """ "share": { "link": "https://example.com/a", "share_text": "caption" } """),
            Message(Partner, FirstTimestampMs, extra: """ "share": { "link": "https://example.com/b", "share_text": "caption" } """));

        // Assert
        messages.Select(message => (message.Text, message.Media.Type, message.Media.Url)).Should().Equal(
            (string.Empty, DtoMediaType.WebLink, "https://example.com/b"), ("https://example.com/a", DtoMediaType.WebLink, "https://example.com/a"));
    }

    [Fact]
    public async Task ReadAsync_Calls_AreAudioCallsMissedWhenTheyLastedNothing_WithoutMetasLine()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(
            Message(Partner, FirstTimestampMs + 1000, "Відеовиклик завершився.", """ "call_duration": 65 """),
            Message(Partner, FirstTimestampMs, "Ви пропустили виклик від Мирослава.", """ "call_duration": 0 """));

        // Assert
        messages.Select(message => (message.Text, message.Call.Type, message.Call.Duration, message.Call.DiscardReason)).Should().Equal(
            (string.Empty, DtoCallType.AudioCall, 0, DtoCallDiscardReason.Missed),
            (string.Empty, DtoCallType.AudioCall, 65, DtoCallDiscardReason.Hangup));
        messages.Should().OnlyContain(message => message.Media.Type == DtoMediaType.None);
    }

    [Theory]
    [InlineData(""" "photos": [ { "uri": "a.jpg", "creation_timestamp": 1 }, { "uri": "b.jpg", "creation_timestamp": 1 } ] """, DtoMediaType.Photo)]
    [InlineData(""" "videos": [ { "uri": "a.mp4", "creation_timestamp": 1 } ] """, DtoMediaType.Video)]
    [InlineData(""" "audio_files": [ { "uri": "a.ogg", "creation_timestamp": 1 } ] """, DtoMediaType.VoiceMsg)]
    [InlineData(""" "gifs": [ { "uri": "a.gif" } ] """, DtoMediaType.Gif)]
    [InlineData(""" "sticker": { "uri": "messages/stickers_used/a.png", "ai_stickers": [] } """, DtoMediaType.Sticker)]
    [InlineData(""" "files": [ { "uri": "a.pdf", "creation_timestamp": 1 } ] """, DtoMediaType.File)]
    [InlineData(""" "share": { "link": "https://example.com" } """, DtoMediaType.WebLink)]
    public async Task ReadAsync_EachKindOfAttachment_IsOneMessageOfItsMediaType(string attachment, DtoMediaType type)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(Partner, FirstTimestampMs, extra: attachment));

        // Assert
        messages.Single().Media.Type.Should().Be(type);
        summary.UnknownKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_FilesSent_AreOneFileNamedAsTheFirstOneInTheArchive()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(Message(Partner, FirstTimestampMs, extra: """
            "files": [ { "uri": "your_facebook_activity/messages/inbox/a_1/files/123.pdf", "creation_timestamp": 1 }, { "uri": "your_facebook_activity/messages/inbox/a_1/files/456.docx", "creation_timestamp": 1 } ]
            """));

        // Assert
        messages.Single().Media.Should().BeEquivalentTo(new { Type = DtoMediaType.File, FileName = "123.pdf" });
    }

    [Fact]
    public async Task ReadAsync_MessageTakenBackForEveryone_StaysAsWhoTookItBackAndWhen_NoOnesMessage()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            Message(Partner, FirstTimestampMs + 2000, extra: """ "is_unsent": true """), Message(Partner, FirstTimestampMs + 1000, "hey"),
            Message(Owner, FirstTimestampMs, "hi"));

        // Assert
        messages.Select(message => message.ServiceEvent?.ActorUserId).Should().Equal(null, null, messages[1].FromId);
        messages[2].Should().BeEquivalentTo(
            new { FromId = string.Empty, Text = string.Empty, ServiceEvent = new { Kind = DtoServiceEventKind.MessageUnsent } },
            options => options.ExcludingMissingMembers());
        summary.UnsentMessages.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_ChatOfOnlyMessagesTakenBack_IsAnEmptyChat()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new MessengerExportArchive()
            .Chat(PartnerFolder, Private(Partner, Message(Partner, FirstTimestampMs, extra: """ "is_unsent": true """)));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started.Should().BeEmpty();
        summary.Should().BeEquivalentTo(new { EmptyChats = 1, UnsentMessages = 0 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ReadAsync_MessageWithNothingButItsAuthorAndTime_IsAnAttachmentTheExportLeftOut()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(Message(Partner, FirstTimestampMs));

        // Assert
        messages.Single().Media.Type.Should().Be(DtoMediaType.Other);
    }

    [Fact]
    public async Task ReadAsync_Reactions_NameWhoLeftThemAndJoinTheEmojiWithAndWithoutItsPresentationSelector()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(Message(Owner, FirstTimestampMs, "hi", $$"""
            "reactions": [ { "reaction": {{Quote("❤️")}}, "actor": {{Quote(Partner)}} }, { "reaction": {{Quote("❤")}}, "actor": {{Quote(Owner)}}, "timestamp": 1700000001 } ]
            """));

        // Assert
        var message = messages.Single();
        message.Reactions.Should().BeEquivalentTo([new DtoReaction { Emoji = "❤", Count = 2, ReactorUserIds = [PartnerChatId, OwnerId] }]);
        message.ReactorsFetched.Should().BeTrue();
    }

    [Fact]
    public async Task ReadAsync_SendersAddress_IsReadNowhere()
    {
        // Arrange
        const string address = "203.0.113.77";
        var sink = new RecordingCorpusSink();
        var archive = new MessengerExportArchive().Chat(PartnerFolder, Private(Partner, Message(Partner, FirstTimestampMs, "hi", $""" "ip": "{address}" """)));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        JsonSerializer.Serialize(sink.Started[0].Messages).Should().NotContain(address);
        JsonSerializer.Serialize(sink.Completed).Should().NotContain(address);
        JsonSerializer.Serialize(summary).Should().NotContain(address);
        summary.UnknownKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_Messages_ComeOldestFirstWithIdsFromTheirMillisecond()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(
            Message(Partner, FirstTimestampMs + 1000, "c"), Message(Partner, FirstTimestampMs, "b"), Message(Owner, FirstTimestampMs, "a"));

        // Assert
        messages.Select(message => (message.Text, message.MessageId)).Should().Equal(
            ("a", Number(FirstTimestampMs * 1000)), ("b", Number((FirstTimestampMs * 1000) + 1)), ("c", Number((FirstTimestampMs + 1000) * 1000)));
    }

    [Fact]
    public async Task ReadAsync_HtmlExport_RefusesItToBeMadeAgainAsJson()
    {
        // Act
        var rejection = await RejectionOfAsync(new MessengerExportArchive()
            .Entry($"{MessengerExportArchive.MessagesRoot}/inbox/{PartnerFolder}/message_1.html", "<html></html>"));

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.HtmlExport);
        rejection.Reason.Should().Be(FileImportRejection.OtherExportFormat);
    }

    [Fact]
    public async Task ReadAsync_ExportOfAnInstagramAccount_SendsItToInstagram()
    {
        // Arrange
        var archive = new MessengerExportArchive()
            .Entry($"{InstagramArchive.MessagesRoot}/inbox/{PartnerFolder}/message_1.json", Private(Partner, Conversation(2, Partner)));

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.OtherMessenger);
        rejection.Reason.Should().Be(FileImportRejection.OtherMessenger);
    }

    [Fact]
    public async Task ReadAsync_ArchiveWithoutChats_RefusesIt()
    {
        // Act
        var rejection = await RejectionOfAsync(new MessengerExportArchive().Entry("connections/friends/your_friends.json", "{}"));

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.NoChats);
        rejection.Reason.Should().Be(FileImportRejection.UnknownContent);
    }

    [Fact]
    public async Task ReadAsync_ChatFileThatIsNoJson_RefusesTheArchiveAsDamaged()
    {
        // Act
        var rejection = await RejectionOfAsync(new MessengerExportArchive().Chat(PartnerFolder, """{ "participants": [ """));

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.Damaged);
        rejection.Message.Should().Contain(PartnerFolder);
    }

    [Fact]
    public async Task ReadAsync_EveryChatPassedOver_TakesNoChat_AndTellsWhatItHeld()
    {
        // Act
        var summary = await new MessengerExportArchive()
            .Chat("stranger_5555555555555555", Private("Sam Stranger", Conversation(1, "Sam Stranger")), box: "filtered_threads")
            .ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Conversations.Should().Be(0);
        summary.SkippedMessageRequests.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_ArchiveCutOff_RefusesItAsDamaged()
    {
        // Arrange
        var whole = new MessengerExportArchive().Chat(PartnerFolder, Private(Partner, Conversation(40, Partner))).Photo(PartnerFolder).Build();

        // Act
        var rejection = await FluentActions
            .Awaiting(() => MessengerArchives.ReadAsync(whole[..(whole.Length / 2)], new RecordingCorpusSink()))
            .Should().ThrowAsync<ZipFormatException>();

        // Assert
        rejection.Which.Problem.Should().Be(ZipFormatProblem.Truncated);
    }
}

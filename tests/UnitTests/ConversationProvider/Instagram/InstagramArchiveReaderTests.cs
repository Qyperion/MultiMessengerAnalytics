using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.MetaExport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.IO.Compression;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram.InstagramJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.FileImports;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;

public class InstagramArchiveReaderTests
{
    private const string Member = "Мирослава Приклад";

    private static readonly string OwnerId = MetaPeople.IdOf(Owner);

    private static InstagramArchive EveryKindOfChat() => new InstagramArchive()
        .Chat(PartnerFolder, Private(Partner, Conversation(4, Partner)))
        .Photo(PartnerFolder)
        .Chat(SelfFolder, Thread(Owner, [Owner], [Message(Owner, FirstTimestampMs + 9000, "a note to myself")]))
        .Chat(GroupFolder, Group("Team", [Owner, Partner, Member],
            Message(Member, FirstTimestampMs + 7000, "hi all"), Message(Owner, FirstTimestampMs + 6000, "hello")))
        .Owner();

    private static async Task<MetaExportFormatException> RejectionOfAsync(InstagramArchive archive) =>
        (await FluentActions.Awaiting(() => archive.ReadAsync(new RecordingCorpusSink())).Should().ThrowAsync<MetaExportFormatException>()).Which;

    [Fact]
    public async Task ReadAsync_Inbox_TakesChatsWithOnePersonWithOneselfAndGroups()
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await EveryKindOfChat().ReadAsync(sink);

        // Assert
        summary.Should().BeEquivalentTo(new ExportSummary
        {
            Owner = new DtoUser { Id = OwnerId, FirstName = "Остап", LastName = "Тестовий", UserName = OwnerUsername },
            PrivateChats = 1,
            HasSavedMessages = true,
            Groups = 1,
            Messages = 7,
            LatestMessageDate = At(FirstTimestampMs + 9000),
        });
        sink.Started.Select(chat => (chat.Kind, chat.Id)).Should().Equal(
            (ConversationKind.Private, PartnerChatId), (ConversationKind.Private, OwnerId), (ConversationKind.Group, GroupChatId));
        sink.Completed[0].Dialog!.Recipient.Should().BeEquivalentTo(new DtoUser { Id = PartnerChatId, FirstName = "Pat", LastName = "Partner", UserName = string.Empty });
        sink.Completed[1].Dialog!.Recipient!.Id.Id.Should().Be(OwnerId);
        sink.Completed[2].Chat.Should().BeEquivalentTo(new DtoChat
        {
            Id = GroupChatId,
            Title = "Team",
            MembersCount = 3,
            MessagesCount = 2,
            LastMessageId = Number(((FirstTimestampMs + 7000) * 1000) + 0),
            LastMessageDate = At(FirstTimestampMs + 7000),
        });
    }

    [Fact]
    public async Task ReadAsync_ChatWithOnePerson_ThePartnerTakesTheChatsIdAndTheOwnerTheIdOfTheName()
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        await EveryKindOfChat().ReadAsync(sink);

        // Assert
        var (_, _, messages) = sink.Started[0];
        messages.Select(message => message.FromId).Should().Equal(OwnerId, PartnerChatId, OwnerId, PartnerChatId);
        sink.Completed[0].Participants.Select(user => user.Id.Id).Should().BeEquivalentTo([PartnerChatId, OwnerId]);
        sink.Completed[0].MessagesByParticipant.Should().BeEquivalentTo(new Dictionary<string, int> { [OwnerId] = 2, [PartnerChatId] = 2 });
        sink.Started[2].Messages.Select(message => message.FromId).Should().Equal(OwnerId, MetaPeople.IdOf(Member));
    }

    [Fact]
    public async Task ReadAsync_TextsWrittenByteByByte_ComeOutAsTheyWereWritten()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive().Chat(PartnerFolder, Private(Partner,
            Message(Partner, FirstTimestampMs + 2000, extra: """ "content": "caf\u00e9" """),
            Message(Partner, FirstTimestampMs + 1000, extra: """ "content": "\u0416" """),
            Message(Owner, FirstTimestampMs, "Привіт 👋")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started[0].Messages.Select(message => message.Text).Should().Equal("Привіт 👋", "Ж", "café");
        sink.Completed[0].Participants.Should().Contain(user => user.FirstName == "Остап" && user.LastName == "Тестовий");
    }

    [Fact]
    public async Task ReadAsync_Messages_ComeOldestFirstWithIdsFromTheirMillisecond()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        const long second = FirstTimestampMs + 1000;
        var archive = new InstagramArchive().Chat(PartnerFolder, Private(Partner,
            Message(Partner, second, "d"), Message(Owner, second, "c"), Message(Partner, FirstTimestampMs, "b"), Message(Owner, FirstTimestampMs, "a")));

        // Act
        await archive.ReadAsync(sink);

        // Assert
        var messages = sink.Started[0].Messages;
        messages.Select(message => message.Text).Should().Equal("a", "b", "c", "d");
        messages.Select(message => message.MessageId).Should().Equal(
            Number(FirstTimestampMs * 1000), Number((FirstTimestampMs * 1000) + 1),
            Number(second * 1000), Number((second * 1000) + 1));
        messages[0].Date.Should().Be(At(FirstTimestampMs));
        messages[0].Date.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadAsync_ChatInSeveralFiles_JoinsThemOldestFirst_WhicheverFileComesFirst(bool isSecondFileFirst)
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var messages = Conversation(4, Partner);
        var newest = Private(Partner, messages[..2]);
        var oldest = Private(Partner, messages[2..]);
        var archive = isSecondFileFirst
            ? new InstagramArchive().Chat(PartnerFolder, oldest, part: 2).Photo(PartnerFolder).Chat(PartnerFolder, newest, part: 1)
            : new InstagramArchive().Chat(PartnerFolder, newest, part: 1).Photo(PartnerFolder).Chat(PartnerFolder, oldest, part: 2);

        // Act
        await archive.ReadAsync(sink);

        // Assert
        sink.Started.Should().ContainSingle()
            .Which.Messages.Select(message => message.Text).Should().Equal("message 0", "message 1", "message 2", "message 3");
        sink.Completed.Single().Dialog!.MessagesCount.Should().Be(4);
    }

    [Fact]
    public async Task ReadAsync_FilesWhoseTimesOverlap_PutTheChatInTimeOrder()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Message(Owner, FirstTimestampMs + 3000, "late"), Message(Owner, FirstTimestampMs + 1000, "early")), part: 1)
            .Chat(PartnerFolder, Private(Partner, Message(Partner, FirstTimestampMs + 2000, "middle")), part: 2);

        // Act
        await archive.ReadAsync(sink);

        // Assert
        sink.Started[0].Messages.Select(message => message.Text).Should().Equal("early", "middle", "late");
    }

    [Fact]
    public async Task ReadAsync_ChatFolderComingBackAfterAnother_RefusesTheArchive()
    {
        // Arrange
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)), part: 1)
            .Chat(SelfFolder, Thread(Owner, [Owner], [Message(Owner, FirstTimestampMs, "note")]))
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner, firstTimestampMs: 1)), part: 2);

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.ChatSplitApart);
        rejection.Reason.Should().Be(FileImportRejection.Repacked);
        rejection.Message.Should().Contain(PartnerFolder);
    }

    [Fact]
    public async Task ReadAsync_MessageRequests_ArePassedOverAndCounted()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat("stranger_3333333333333333", Private("Stranger", Message("Stranger", FirstTimestampMs, "buy now")), box: "message_requests");

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        summary.SkippedMessageRequests.Should().Be(1);
        summary.PrivateChats.Should().Be(1);
        sink.Started.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadAsync_GroupOfMoreMembersThanTheAppAnalyzes_IsPassedOverAndCounted()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var crowd = Enumerable.Range(0, ProviderLimits.MaxGroupMembers + 1).Select(index => $"Member {Number(index)}");
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat(GroupFolder, Group("Crowd", crowd, Message("Member 1", FirstTimestampMs, "hi")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        summary.SkippedLargeGroups.Should().Be(1);
        summary.Groups.Should().Be(0);
        sink.Started.Should().ContainSingle();
    }

    [Theory]
    [InlineData("Someone Else", Partner)]
    [InlineData(Partner, Partner)]
    public async Task ReadAsync_ChatWithOnePersonWhoseTitleNamesNeitherOrBoth_IsPassedOverAndCounted(string title, string partner)
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var unclear = Thread(title, [partner, title == partner ? partner : Owner], [Message(partner, FirstTimestampMs, "hi")]);
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat("unclear_4444444444444444", unclear);

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        summary.SkippedUnclearChats.Should().Be(1);
        sink.Started.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadAsync_PartnersOfTheSameName_StayApart()
    {
        // Arrange
        const string unavailable = "Instagram User";
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive()
            .Chat("instagramuser_5555555555555555", Private(unavailable, Conversation(2, unavailable)))
            .Chat("instagramuser_6666666666666666", Private(unavailable, Conversation(2, unavailable)));

        // Act
        await archive.ReadAsync(sink);

        // Assert
        sink.Completed.Select(chat => chat.Dialog!.Recipient!.Id.Id).Should().Equal("5555555555555555", "6666666666666666");
        sink.Completed.Select(chat => chat.Dialog!.Recipient!.FullName).Should().AllBe(unavailable);
    }

    [Fact]
    public async Task ReadAsync_WithoutTheProfile_TheOwnerIsTheOtherOfEveryChatWithOnePerson()
    {
        // Arrange
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat("mira_7777777777777777", Private(Member, Conversation(2, Member)));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.IsOwnerDerived.Should().BeTrue();
        summary.Owner.Should().BeEquivalentTo(new DtoUser { Id = OwnerId, FirstName = "Остап", LastName = "Тестовий", UserName = string.Empty });
    }

    [Fact]
    public async Task ReadAsync_ProfileNamingNoOneTheChatsTellOf_TheOwnerComesFromTheChats()
    {
        // Arrange
        var archive = new InstagramArchive().Chat(PartnerFolder, Private(Partner, Conversation(2, Partner))).Owner("Someone Else");

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.IsOwnerDerived.Should().BeTrue();
        summary.Owner!.Id.Id.Should().Be(OwnerId);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task ReadAsync_OnlyGroups_TheOwnerIsTheProfilesMemberOrLeftToBeAsked(bool hasProfile, bool isOwnerKnown)
    {
        // Arrange
        var archive = new InstagramArchive().Chat(GroupFolder, Group("Team", [Owner, Partner], Message(Partner, FirstTimestampMs, "hi")));
        if (hasProfile)
            archive.Owner();

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Owner?.Id.Id.Should().Be(OwnerId);
        summary.Owner.Should().Match<DtoUser?>(owner => (owner != null) == isOwnerKnown);
        summary.IsOwnerDerived.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ReadAsync_OnlyGroupsWithoutTheProfile_TheOwnerIsTheOnePersonEveryGroupHas(bool doGroupsShareThePartner, bool isOwnerKnown)
    {
        // Arrange
        var archive = new InstagramArchive()
            .Chat(GroupFolder, Group("Team", [Owner, Partner, Member], Message(Partner, FirstTimestampMs, "hi")))
            .Chat("club_8888888888888888", Group("Club", doGroupsShareThePartner ? [Owner, Partner] : [Owner, "Lev Inshyi"],
                Message(Owner, FirstTimestampMs + 1000, "hello")));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Owner?.Id.Id.Should().Be(OwnerId);
        summary.Owner.Should().Match<DtoUser?>(owner => (owner != null) == isOwnerKnown);
        summary.IsOwnerDerived.Should().Be(isOwnerKnown);
    }

    [Fact]
    public async Task ReadAsync_AuthorTheParticipantsDoNotList_InAGroup_IsAPersonOfTheirOwn()
    {
        // Arrange
        const string gone = "Gone Member";
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive().Chat(GroupFolder, Group("Team", [Owner, Partner], Message(gone, FirstTimestampMs, "bye")));

        // Act
        await archive.ReadAsync(sink);

        // Assert
        var group = sink.Completed.Single();
        group.Participants.Select(user => user.FullName).Should().Equal(Owner, Partner, gone);
        group.Chat!.MembersCount.Should().Be(3);
        sink.Started[0].Messages.Single().FromId.Should().Be(MetaPeople.IdOf(gone));
    }

    [Fact]
    public async Task ReadAsync_ChatsWithNoMessageOfAPerson_AreLeftOut_AndCounted()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat("liked_3333333333333333", Private("Mira Member", Message("Mira Member", FirstTimestampMs, "Liked a message")))
            .Chat("theme_4444444444444444", Private("Lee Long", Message("Lee Long", FirstTimestampMs, "You changed the theme to Love")))
            .Chat("unsent_5555555555555555", Private("Sam Sample", Message("Sam Sample", FirstTimestampMs, extra: """ "is_unsent": true """)))
            .Chat(GroupFolder, Group("Team", [Owner, Partner, Member], Message(Member, FirstTimestampMs, "A contact left the group.")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started.Select(chat => chat.Id).Should().Equal(PartnerChatId);
        summary.Should().BeEquivalentTo(
            new { EmptyChats = 4, PrivateChats = 1, Groups = 0, Messages = 2L, UnsentMessages = 0 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ReadAsync_UnknownKeys_AreNamedInTheSummary()
    {
        // Arrange
        var archive = new InstagramArchive().Chat(PartnerFolder, Thread(
            Partner, [Partner, Owner], [Message(Partner, FirstTimestampMs, "hi", """ "poll": { "question": "q" } """)], """ "theme": "blue" """));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.UnknownKeys.Should().Equal("messages[].poll", "theme");
        summary.Messages.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_KeysOnlyMessengerWrites_AreNamedInTheSummary()
    {
        // Arrange
        var archive = new InstagramArchive().Chat(PartnerFolder, Private(Partner,
            Message(Partner, FirstTimestampMs + 1000, extra: """ "files": [ { "uri": "a.pdf" } ] """),
            Message(Owner, FirstTimestampMs, extra: """ "ip": "203.0.113.7" """)));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.UnknownKeys.Should().Equal("messages[].files", "messages[].ip");
    }

    [Fact]
    public async Task ReadAsync_AGroupsPhotoAndItsInvitationLink_AreKnownAndPassedOver()
    {
        // Arrange
        var archive = new InstagramArchive().Chat(GroupFolder, Thread(
            "Team", [Owner, Partner, "Mira Member"], [Message(Partner, FirstTimestampMs, "hi")],
            """ "joinable_mode": { "mode": 2, "link": "https://ig.me/j/AbC123/" }, "image": { "uri": "messages/photos/1.jpg", "creation_timestamp": 1700000000 } """));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.UnknownKeys.Should().BeEmpty();
        summary.Groups.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_MessageWithoutAuthorOrTime_IsLeftOut()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive().Chat(PartnerFolder, Private(Partner,
            """{ "sender_name": "Pat Partner", "content": "no time" }""", Message(Owner, FirstTimestampMs, "fine")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started[0].Messages.Select(message => message.Text).Should().Equal("fine");
    }

    [Fact]
    public async Task ReadAsync_HtmlExport_RefusesItToBeMadeAgainAsJson()
    {
        // Arrange
        var archive = new InstagramArchive()
            .Entry($"{InstagramArchive.MessagesRoot}/inbox/{PartnerFolder}/message_1.html", "<html></html>")
            .Owner();

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.HtmlExport);
        rejection.Reason.Should().Be(FileImportRejection.OtherExportFormat);
    }

    [Theory]
    [InlineData(MessengerExportArchive.MessagesRoot)]
    [InlineData("your_activity_across_facebook/messages")]
    public async Task ReadAsync_ExportOfAFacebookAccount_SendsItToMessenger(string messagesRoot)
    {
        // Arrange
        var archive = new InstagramArchive()
            .Entry($"{messagesRoot}/inbox/{PartnerFolder}/message_1.json", Private(Partner, Conversation(2, Partner)));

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
        var rejection = await RejectionOfAsync(new InstagramArchive().Owner());

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.NoChats);
        rejection.Reason.Should().Be(FileImportRejection.UnknownContent);
    }

    [Fact]
    public async Task ReadAsync_ChatFileThatIsNoJson_RefusesTheArchiveAsDamaged()
    {
        // Act
        var rejection = await RejectionOfAsync(new InstagramArchive().Chat(PartnerFolder, """{ "participants": [ """));

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.Damaged);
        rejection.Reason.Should().Be(FileImportRejection.Damaged);
        rejection.Message.Should().Contain(PartnerFolder);
        rejection.ConversationName.Should().BeNull("a folder is not the name of the chat");
    }

    [Fact]
    public async Task ReadAsync_EveryChatPassedOver_TakesNoChat_AndTellsWhatItHeld()
    {
        // Arrange
        var archive = new InstagramArchive().Chat("unclear_4444444444444444", Thread("Nobody", [Partner, Owner], Conversation(2, Partner)));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Conversations.Should().Be(0);
        summary.SkippedUnclearChats.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_ReportsProgressInBytesOfTheArchive_ToItsEnd()
    {
        // Arrange
        var archive = EveryKindOfChat();
        var reports = new List<ExportReadProgress>();

        // Act
        await archive.ReadAsync(new RecordingCorpusSink(), progress: new SynchronousProgress<ExportReadProgress>(reports.Add));

        // Assert
        reports.Should().NotBeEmpty();
        reports[^1].BytesRead.Should().Be(archive.Build().Length);
        reports[^1].Conversations.Should().Be(3);
        reports[^1].Messages.Should().Be(7);
        reports.Should().Contain(report => report.CurrentChatName == "Team");
    }

    [Fact]
    public async Task ReadAsync_DeflatedArchive_ReadsAsAStoredOne()
    {
        // Arrange
        var stored = new RecordingCorpusSink();
        var deflated = new RecordingCorpusSink();
        var archive = EveryKindOfChat();

        // Act
        var storedSummary = await archive.ReadAsync(stored);
        var deflatedSummary = await InstagramArchiveReader.ReadAsync(
            ZipArchives.Upload(archive.Build(CompressionLevel.Optimal)), deflated, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        deflatedSummary.Should().BeEquivalentTo(storedSummary);
        deflated.Started.SelectMany(chat => chat.Messages).Select(message => message.Text)
            .Should().Equal(stored.Started.SelectMany(chat => chat.Messages).Select(message => message.Text));
    }

    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Optimal)]
    public async Task ReadAsync_ArchiveWithSizesAfterEachEntrysData_ReadsAsOneWithSizesBefore(CompressionLevel level)
    {
        // Arrange
        var plain = new RecordingCorpusSink();
        var streamed = new RecordingCorpusSink();
        var archive = EveryKindOfChat();

        // Act
        var plainSummary = await archive.ReadAsync(plain);
        var streamedSummary = await InstagramArchiveReader.ReadAsync(
            ZipArchives.Upload(archive.BuildUnseekable(level)), streamed, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        streamedSummary.Should().BeEquivalentTo(plainSummary);
        streamed.Started.SelectMany(chat => chat.Messages).Select(message => message.Text)
            .Should().Equal(plain.Started.SelectMany(chat => chat.Messages).Select(message => message.Text));
    }
}

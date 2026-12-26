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
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger.MessengerJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.FileImports;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger.Reading;

public class MessengerSecureStorageReaderTests
{
    private const string UnsentLine = "User unsent a message";

    private static readonly string OwnerId = MetaPeople.IdOf(Owner);
    private static readonly string PartnerId = MetaPeople.IdOf(Partner);

    private static async Task<MetaExportFormatException> RejectionOfAsync(SecureStorageArchive archive) =>
        (await FluentActions.Awaiting(() => archive.ReadAsync(new RecordingCorpusSink())).Should().ThrowAsync<MetaExportFormatException>()).Which;

    private static string WithPartner(params string[] oldestFirst) => SecureStorageJson.Thread($"{Partner}_2", [Owner, Partner], oldestFirst);

    /// <summary>One chat with the partner.</summary>
    private static async Task<(ExportSummary Summary, List<DtoMessage> Messages)> ReadPrivateAsync(params string[] oldestFirst)
    {
        var sink = new RecordingCorpusSink();
        var summary = await new SecureStorageArchive().Chat($"{Partner}_2", WithPartner(oldestFirst)).ReadAsync(sink);
        return (summary, sink.Started.Single().Messages);
    }

    private static SecureStorageArchive EveryKindOfChat() => new SecureStorageArchive()
        .Chat($"{Owner}_1", SecureStorageJson.Thread($"{Owner}_1", [Owner, Owner], SecureStorageJson.Message(Owner, FirstTimestampMs + 9000, text: "a note to myself")))
        .Chat($"{Partner}_2", WithPartner(
            SecureStorageJson.Message(Owner, FirstTimestampMs, text: "hi"), SecureStorageJson.Message(Partner, FirstTimestampMs + 1000, text: "hello")))
        .Chat("Team_3", SecureStorageJson.Thread("Team_3", [Owner, Partner, Other], SecureStorageJson.Message(Other, FirstTimestampMs + 5000, text: "hi all")))
        .Media("voice.ogg");

    [Fact]
    public async Task ReadAsync_EveryKindOfChat_IsTheSecondPart_WithIdsFromNames()
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await EveryKindOfChat().ReadAsync(sink);

        // Assert
        summary.Should().BeEquivalentTo(new ExportSummary
        {
            Part = MessengerExportParts.SecureStorage,
            Owner = new DtoUser { Id = OwnerId, FirstName = "Остап", LastName = "Тестовий", UserName = string.Empty },
            IsOwnerDerived = true,
            PrivateChats = 1,
            HasSavedMessages = true,
            Groups = 1,
            Messages = 4,
            LatestMessageDate = At(FirstTimestampMs + 9000),
        });
        sink.Started.Select(chat => (chat.Kind, chat.Id)).Should().Equal(
            (ConversationKind.Private, OwnerId), (ConversationKind.Private, PartnerId), (ConversationKind.Group, MetaPeople.IdOf("Team")));
        sink.Completed[1].Dialog!.Recipient!.Id.Id.Should().Be(PartnerId);
        sink.Started[1].Messages.Select(message => message.FromId).Should().Equal(OwnerId, PartnerId);
        sink.Completed[2].Chat.Should().BeEquivalentTo(new { Title = "Team", MembersCount = 3 });
        sink.Completed.Select(chat => chat.JoinKey).Should().Equal(Owner, Partner, "Team");
    }

    [Fact]
    public async Task ReadAsync_ChatsOfTheSameName_StayApart_EachAfterTheFirstByItsPlace()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new SecureStorageArchive()
            .Chat($"{Partner}_3", SecureStorageJson.Thread($"{Partner}_3", [Owner, Partner], SecureStorageJson.Message(Partner, FirstTimestampMs, text: "first")))
            .Chat($"{Partner}_5", SecureStorageJson.Thread($"{Partner}_5", [Owner, Partner], SecureStorageJson.Message(Partner, FirstTimestampMs, text: "second")));

        // Act
        await archive.ReadAsync(sink);

        // Assert
        sink.Started.Select(chat => chat.Id).Should().Equal(PartnerId, MetaPeople.IdOf($"{Partner}\n2"));
        sink.Started[1].Messages.Single().FromId.Should().Be(sink.Started[1].Id);
        sink.Completed.Select(chat => chat.JoinKey).Should().Equal(Partner, Partner);
    }

    [Fact]
    public async Task ReadAsync_NumberThatEndsTheChatsName_TellsNothingOfTheChat()
    {
        // Arrange
        var first = new RecordingCorpusSink();
        var later = new RecordingCorpusSink();

        // Act
        await new SecureStorageArchive().Chat($"{Partner}_0", SecureStorageJson.Thread($"{Partner}_0", [Owner, Partner], SecureStorageJson.Message(Partner, FirstTimestampMs, text: "hi"))).ReadAsync(first);
        await new SecureStorageArchive().Chat($"{Partner}_41", SecureStorageJson.Thread($"{Partner}_41", [Owner, Partner], SecureStorageJson.Message(Partner, FirstTimestampMs, text: "hi"))).ReadAsync(later);

        // Assert
        later.Started.Single().Id.Should().Be(first.Started.Single().Id).And.Be(PartnerId);
        later.Completed.Single().JoinKey.Should().Be(Partner);
    }

    [Theory]
    [InlineData("messages/")]
    [InlineData("My download/")]
    [InlineData("My download/messages/")]
    public async Task ReadAsync_ChatsInTheFolderOfChats_OrOfAnArchivePackedAnew_AreReadAsThoseAtTheRoot(string folder)
    {
        // Arrange
        var atRoot = new RecordingCorpusSink();
        var inFolder = new RecordingCorpusSink();
        var chat = WithPartner(SecureStorageJson.Message(Owner, FirstTimestampMs, text: "hi"), SecureStorageJson.Message(Partner, FirstTimestampMs + 1000, "media", media: ["./media/a.jpeg"]));

        // Act
        var rootSummary = await new SecureStorageArchive().Chat($"{Partner}_2", chat).Media("a.jpeg").ReadAsync(atRoot);
        var folderSummary = await new SecureStorageArchive().Entry($"{folder}{Partner}_2.json", chat).Entry($"{folder}media/a.jpeg", "jpeg").ReadAsync(inFolder);

        // Assert
        folderSummary.Should().BeEquivalentTo(rootSummary);
        inFolder.Started.Should().BeEquivalentTo(atRoot.Started);
    }

    [Theory]
    [InlineData("")]
    [InlineData("messages/")]
    public async Task ReadAsync_ArchivePackedAnewOnAMac_PassesOverTheFileTheMacAddsForEachChat(string folder)
    {
        // Arrange
        var archive = new SecureStorageArchive()
            .Entry($"{folder}{Partner}_2.json", WithPartner(SecureStorageJson.Message(Partner, FirstTimestampMs, text: "hi")))
            .Entry($"__MACOSX/{folder}._{Partner}_2.json", "no JSON of any kind");

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Should().BeEquivalentTo(new { PrivateChats = 1, Messages = 1L });
    }

    [Theory]
    [InlineData("media/")]
    [InlineData("messages/media/")]
    [InlineData("messages/old/")]
    [InlineData("My download/media/")]
    public async Task ReadAsync_ChatFileInAnyOtherFolder_IsNoChat(string folder)
    {
        // Act
        var rejection = await RejectionOfAsync(new SecureStorageArchive()
            .Entry($"{folder}{Partner}_2.json", WithPartner(SecureStorageJson.Message(Partner, FirstTimestampMs, text: "hi"))));

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.NoChats);
    }

    [Fact]
    public async Task ReadAsync_ChatWhoseNameIsNeitherParticipants_IsPassedOverAndCounted()
    {
        // Arrange
        var archive = new SecureStorageArchive()
            .Chat($"{Partner}_2", WithPartner(SecureStorageJson.Message(Partner, FirstTimestampMs, text: "hi")))
            .Chat("Nobody_4", SecureStorageJson.Thread("Nobody_4", [Owner, Other], SecureStorageJson.Message(Other, FirstTimestampMs, text: "hi")));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.PrivateChats.Should().Be(1);
        summary.SkippedUnclearChats.Should().Be(1);
    }

    [Theory]
    [InlineData(ProviderLimits.MaxGroupMembers, 1, 0)]
    [InlineData(ProviderLimits.MaxGroupMembers + 1, 0, 1)]
    public async Task ReadAsync_GroupOfMoreMembersThanTheAppAnalyzes_IsPassedOverAndCounted(int members, int groups, int skipped)
    {
        // Arrange
        string[] participants = [Owner, .. Enumerable.Range(1, members - 1).Select(index => $"Member {Number(index)}")];
        var archive = new SecureStorageArchive()
            .Chat($"{Partner}_2", WithPartner(SecureStorageJson.Message(Partner, FirstTimestampMs, text: "hi")))
            .Chat("Crowd_1", SecureStorageJson.Thread("Crowd_1", participants, SecureStorageJson.Message(Owner, FirstTimestampMs, text: "hi")));

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Groups.Should().Be(groups);
        summary.SkippedLargeGroups.Should().Be(skipped);
    }

    [Fact]
    public async Task ReadAsync_ChatWithNoMessageToKeep_IsNoChat_AndIsCounted()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new SecureStorageArchive()
            .Chat($"{Partner}_2", WithPartner())
            .Chat($"{Other}_7", SecureStorageJson.Thread($"{Other}_7", [Owner, Other],
                SecureStorageJson.Message(Other, FirstTimestampMs, "placeholder", UnsentLine, isUnsent: true)))
            .Chat($"{Owner}_1", SecureStorageJson.Thread($"{Owner}_1", [Owner, Owner], SecureStorageJson.Message(Owner, FirstTimestampMs, text: "note")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started.Select(chat => chat.Id).Should().Equal(OwnerId);
        summary.Should().BeEquivalentTo(new { EmptyChats = 2, UnsentMessages = 0, PrivateChats = 0, HasSavedMessages = true });
        summary.Owner!.Id.Id.Should().Be(OwnerId, "a chat with no message still tells whose the account is");
    }

    [Theory]
    [InlineData("webp", DtoMediaType.Sticker)]
    [InlineData("gif", DtoMediaType.Gif)]
    [InlineData("ogg", DtoMediaType.VoiceMsg)]
    [InlineData("wav", DtoMediaType.VoiceMsg)]
    [InlineData("mp3", DtoMediaType.VoiceMsg)]
    [InlineData("m4a", DtoMediaType.VoiceMsg)]
    [InlineData("aac", DtoMediaType.VoiceMsg)]
    [InlineData("opus", DtoMediaType.VoiceMsg)]
    [InlineData("mp4", DtoMediaType.Video)]
    [InlineData("MOV", DtoMediaType.Video)]
    [InlineData("webm", DtoMediaType.Video)]
    [InlineData("jpeg", DtoMediaType.Photo)]
    [InlineData("jpg", DtoMediaType.Photo)]
    [InlineData("png", DtoMediaType.Photo)]
    [InlineData("heic", DtoMediaType.Photo)]
    [InlineData("pdf", DtoMediaType.File)]
    public async Task ReadAsync_FileSent_IsMediaOfTheKindItsExtensionTells(string extension, DtoMediaType type)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(SecureStorageJson.Message(Partner, FirstTimestampMs, "media", media: [$"./media/a1b2.{extension}"]));

        // Assert
        messages.Single().Should().BeEquivalentTo(new { Text = string.Empty, Media = new { Type = type } });
    }

    [Fact]
    public async Task ReadAsync_SeveralFilesSentTogether_AreOneMessageOfTheFirstOnesKind()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(SecureStorageJson.Message(Partner, FirstTimestampMs, "media", media: ["./media/a.jpeg", "./media/b.mp4"]));

        // Assert
        messages.Single().Media.Type.Should().Be(DtoMediaType.Photo);
    }

    [Theory]
    [InlineData("./media/a1b2.pdf", DtoMediaType.File, "a1b2.pdf")]
    [InlineData("./media/a1b2", DtoMediaType.File, "a1b2")]
    [InlineData("./media/a1b2.jpeg", DtoMediaType.Photo, null)]
    public async Task ReadAsync_OnlyAFileOfNoKindOfMedia_KeepsItsName(string uri, DtoMediaType type, string? fileName)
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(SecureStorageJson.Message(Partner, FirstTimestampMs, "media", media: [uri]));

        // Assert
        messages.Single().Media.Should().BeEquivalentTo(new { Type = type, FileName = fileName });
    }

    [Fact]
    public async Task ReadAsync_TextsAndLinks_AreTextsAsWritten_WithoutTheRepairOfTheRegularExport()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Partner, FirstTimestampMs, text: "café — Привіт 👋 Ã©"),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 1000, "link", "https://example.com/a"));

        // Assert
        messages.Select(message => (message.Text, message.Media.Type)).Should().Equal(
            ("café — Привіт 👋 Ã©", DtoMediaType.None), ("https://example.com/a", DtoMediaType.None));
    }

    [Theory]
    [InlineData("")]
    [InlineData("look")]
    public async Task ReadAsync_FileMetaDidNotPutInTheDownload_IsAnAttachmentTheExportLeftOut(string text)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(SecureStorageJson.Message(Partner, FirstTimestampMs, "media", text, media: ["Failed to download media"]));

        // Assert
        messages.Single().Should().BeEquivalentTo(new { Text = text, Media = new { Type = DtoMediaType.Other, FileName = (string?)null } });
    }

    [Fact]
    public async Task ReadAsync_SharedLocation_IsALocationWithoutItsCoordinatesInTheText()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Partner, FirstTimestampMs, "link", "messenger://location_share?lat=50.45&long=30.52"));

        // Assert
        messages.Single().Should().BeEquivalentTo(new { Text = string.Empty, Media = new { Type = DtoMediaType.Geo } });
    }

    [Fact]
    public async Task ReadAsync_MessageWithNeitherTextNorFile_IsAnAttachmentTheExportLeftOut()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(SecureStorageJson.Message(Partner, FirstTimestampMs, "media"));

        // Assert
        messages.Single().Media.Type.Should().Be(DtoMediaType.Other);
    }

    [Theory]
    [InlineData("placeholder")]
    [InlineData("text")]
    public async Task ReadAsync_MessageTakenBackForEveryone_StaysAsWhoTookItBackAndWhen_ItsLineNeverAText(string type)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Owner, FirstTimestampMs, text: "hi"),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 1000, text: "hey"),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 2000, type, UnsentLine, isUnsent: true));

        // Assert
        messages.Select(message => message.Text).Should().Equal("hi", "hey", string.Empty);
        messages[2].Should().BeEquivalentTo(
            new { FromId = string.Empty, ServiceEvent = new { Kind = DtoServiceEventKind.MessageUnsent, ActorUserId = messages[1].FromId } },
            options => options.ExcludingMissingMembers());
        summary.UnsentMessages.Should().Be(1);
        summary.ServiceLines.Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_LineOfMetasNotTakenBack_IsLeftOutAsALineOfTheService()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Owner, FirstTimestampMs, text: "hi"), SecureStorageJson.Message(Partner, FirstTimestampMs + 1000, "placeholder", "Some line"));

        // Assert
        messages.Select(message => message.Text).Should().Equal("hi");
        summary.ServiceLines.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_Reactions_NameWhoLeftThemAndJoinTheEmojiWithAndWithoutItsPresentationSelector()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Owner, FirstTimestampMs, text: "hi", reactions: [(Partner, "❤️"), (Owner, "❤"), (Partner, "😂")]));

        // Assert
        var message = messages.Single();
        message.Reactions.Should().BeEquivalentTo(
        [
            new DtoReaction { Emoji = "❤", Count = 2, ReactorUserIds = [PartnerId, OwnerId] },
            new DtoReaction { Emoji = "😂", Count = 1, ReactorUserIds = [PartnerId] },
        ]);
        message.ReactorsFetched.Should().BeTrue();
    }

    [Theory]
    [InlineData("call")]
    [InlineData("missed_call")]
    [InlineData("groupCall")]
    public async Task ReadAsync_Call_IsNoMessageOfWhoCalled_AndItsTypeIsNamed(string type)
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Owner, FirstTimestampMs, text: "hi"),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 1000, type, "Some line", extra: """ "callDuration": 12 """));

        // Assert
        messages.Select(message => message.Text).Should().Equal("hi");
        summary.ServiceLines.Should().Be(1);
        summary.UnknownMessageTypes.Should().Equal(type);
        summary.UnknownKeys.Should().Equal("messages[].callDuration");
    }

    [Fact]
    public async Task ReadAsync_UnknownTypeAndKey_AreReadByWhatTheMessageHoldsAndNamed()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Partner, FirstTimestampMs, "event", extra: """ "eventPlace": 12 """),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 1000, "poll", "What for dinner?"),
            SecureStorageJson.Message(Partner, FirstTimestampMs + 2000, "sticker", media: ["./media/s.webp"]));

        // Assert
        messages.Select(message => (message.Text, message.Media.Type)).Should().Equal(
            (string.Empty, DtoMediaType.Other), ("What for dinner?", DtoMediaType.None), (string.Empty, DtoMediaType.Sticker));
        summary.UnknownMessageTypes.Should().Equal("event", "poll", "sticker");
        summary.UnknownKeys.Should().Equal("messages[].eventPlace");
    }

    [Fact]
    public async Task ReadAsync_MessagesOutOfTimeOrder_ComeOldestFirst()
    {
        // Act
        var (_, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Partner, FirstTimestampMs + 2000, text: "c"),
            SecureStorageJson.Message(Partner, FirstTimestampMs, text: "a"),
            SecureStorageJson.Message(Owner, FirstTimestampMs, text: "b"));

        // Assert
        messages.Select(message => (message.Text, message.MessageId)).Should().Equal(
            ("a", Number(FirstTimestampMs * 1000)), ("b", Number((FirstTimestampMs * 1000) + 1)), ("c", Number((FirstTimestampMs + 2000) * 1000)));
    }

    [Fact]
    public async Task ReadAsync_MessageWithoutAuthorOrTime_IsLeftOut()
    {
        // Act
        var (summary, messages) = await ReadPrivateAsync(
            SecureStorageJson.Message(Partner, FirstTimestampMs, text: "fine"), SecureStorageJson.Message(string.Empty, FirstTimestampMs + 1000, text: "lost"));

        // Assert
        messages.Select(message => message.Text).Should().Equal("fine");
    }

    [Fact]
    public async Task ReadAsync_JsonAtTheRootThatIsNoChat_AndTheFilesSent_ArePassedOver()
    {
        // Arrange
        var archive = new SecureStorageArchive()
            .Entry("settings.json", """{ "version": 1 }""")
            .Chat($"{Partner}_2", WithPartner(SecureStorageJson.Message(Partner, FirstTimestampMs, "media", media: ["./media/a.json"])))
            .Entry("media/a.json", "not json at all");

        // Act
        var summary = await archive.ReadAsync(new RecordingCorpusSink());

        // Assert
        summary.Should().BeEquivalentTo(new { PrivateChats = 1, Messages = 1L });
        summary.UnknownKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_ArchiveOfJsonThatIsNoChat_RefusesIt()
    {
        // Act
        var rejection = await RejectionOfAsync(new SecureStorageArchive().Entry("settings.json", """{ "version": 1 }""").Media("a.jpeg"));

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.NoChats);
    }

    [Fact]
    public async Task ReadAsync_ChatFileThatIsNoJson_RefusesTheArchiveAsDamaged_WithoutNamingThePerson()
    {
        // Act
        var rejection = await RejectionOfAsync(new SecureStorageArchive().Chat($"{Partner}_2", """{ "participants": [ """));

        // Assert
        rejection.Problem.Should().Be(MetaExportFormatProblem.Damaged);
        rejection.Reason.Should().Be(FileImportRejection.Damaged);
        rejection.Message.Should().NotContain(Partner);
    }

    [Fact]
    public async Task ReadAsync_ArchiveCutOff_RefusesItAsDamaged()
    {
        // Arrange
        var whole = EveryKindOfChat().Build();

        // Act
        var rejection = await FluentActions
            .Awaiting(() => MessengerArchives.ReadAsync(whole[..(whole.Length / 2)], new RecordingCorpusSink()))
            .Should().ThrowAsync<ZipFormatException>();

        // Assert
        rejection.Which.Problem.Should().Be(ZipFormatProblem.Truncated);
    }
}

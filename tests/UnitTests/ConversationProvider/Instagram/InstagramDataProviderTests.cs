using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram.InstagramJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;

public class InstagramDataProviderTests
{
    private const string SecondPartner = "Sam Second";
    private const string SecondPartnerFolder = "samsecond_3333333333333333";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static InstagramArchive OneChat(int messages = 3) =>
        new InstagramArchive().Chat(PartnerFolder, Private(Partner, Conversation(messages, Partner))).Owner();

    private static FileImportAuthProvider FileOf(InstagramArchive archive) => new() { Content = ZipArchives.Upload(archive.Build()) };

    private static Task<InstagramDataProvider> OpenAsync(RecordingConversationProviderCache? cache = null) =>
        FileImports.OpenAsync(new InstagramDataProvider(cache ?? new RecordingConversationProviderCache()));

    private static async Task<InstagramDataProvider> ImportedAsync(InstagramArchive archive) =>
        await FileImports.ImportedAsync(await OpenAsync(), FileOf(archive));

    [Fact]
    public void TheProvider_IsOfferedAsAnArchiveToImport_NotAsAnAccountToSignInTo()
    {
        // Act
        var info = new InstagramConversationProvider().GetConversationProviderInfo();

        // Assert
        info.ProviderName.Should().Be("Instagram export");
        info.MessengerName.Should().Be("Instagram");
        info.ImageSrc.Should().StartWith("data:image/png;base64,", "the first screen of sign-in shows the messenger's logo");
        info.ImportsFile.Should().BeTrue();
        info.AcceptsOwnApiCredentials.Should().BeFalse();
        info.ImportGuide!.Extensions.Should().Equal(".zip");
    }

    [Fact]
    public async Task Profile_AnArchiveCanBeAskedForNothingMore_AndNamesItsSource()
    {
        // Act
        var profile = (await OpenAsync()).Profile;

        // Assert
        profile.SourceName.Should().Be("An Instagram export");
        profile.Capabilities.Should().Be(ProviderCapabilities.None);
        profile.Data.Should().Be(ProviderData.Forwards | ProviderData.ForwardSources | ProviderData.CallDurations | ProviderData.Reactions | ProviderData.Seconds
            | ProviderData.Calls | ProviderData.CallKinds | ProviderData.MemberEvents);
        profile.ConversationKinds.Should().Be(ConversationKinds.Private | ConversationKinds.Groups);
        profile.MessengerName.Should().Be("Instagram");
        profile.UnattributedReactions.Should().BeNull("every reaction in an export names who left it");
    }

    [Fact]
    public async Task Profile_SaysInItsOwnWordsWhatTheGeneralSentencesWouldGetWrong()
    {
        // Act
        var profile = (await OpenAsync()).Profile;

        // Assert
        profile.OwnNotes.Keys.Should().BeEquivalentTo([ProviderData.Roster, ProviderData.Albums, ProviderData.ForwardDates]);
        profile.OwnNotes.Values.Should().OnlyContain(note => note.Contains("Instagram export", StringComparison.Ordinal));
        profile.Data.HasFlag(ProviderData.Roster).Should().BeFalse("the note is shown for what the export lacks");
    }

    [Fact]
    public async Task Profile_RosterNote_SaysJoinsAreKnownOnlyWhereTheHistoryShowsThem_AsItsMemberEventsTellThem()
    {
        // Act
        var profile = (await OpenAsync()).Profile;

        // Assert
        profile.Data.HasFlag(ProviderData.MemberEvents).Should().BeTrue();
        profile.OwnNotes[ProviderData.Roster].Should().Be(
            "An Instagram export lists the members of a group without their ranks; when someone joined and who added them is known only "
            + "for those the history shows joining, so ranks and earlier joins are left out.");
    }

    [Fact]
    public async Task GetNextAuthProvider_WithAnArchive_TellsWhatItTookAndWhatItPassedOverAndWhy()
    {
        // Arrange
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(3, Partner)))
            .Chat(SelfFolder, Thread(Owner, [Owner], [Message(Owner, FirstTimestampMs, "note")]))
            .Chat(GroupFolder, Group("Team", [Owner, Partner, SecondPartner], Conversation(2, Partner)))
            .Chat(SecondPartnerFolder, Private(SecondPartner, Conversation(1, SecondPartner)), box: "message_requests")
            .Chat("big_4444444444444444", Group("Big", Enumerable.Range(0, ProviderLimits.MaxGroupMembers + 1).Select(index => $"Member {Number(index)}"), Conversation(1, Partner)))
            .Chat("unclear_5555555555555555", Thread("Nobody", [Partner, Owner], Conversation(1, Partner)))
            .Owner();
        var provider = await OpenAsync();

        // Act
        var step = await provider.GetNextAuthProvider(FileOf(archive), Cancellation);

        // Assert
        var summary = step.Should().BeOfType<FileImportedAuthProvider>().Subject.Summary;
        summary.PrivateChats.Should().Be(2, "the chat with oneself is among the private chats");
        summary.Groups.Should().Be(1);
        summary.Channels.Should().Be(0);
        summary.Messages.Should().Be(6);
        summary.IsSingleChat.Should().BeFalse();
        summary.Skipped.Select(skip => (skip.Count, skip.Singular)).Should().Equal(
            (1, "message request"), (1, "group over 100 members"), (1, "chat with an unclear partner"));
        summary.Skipped.Should().OnlyContain(skip => skip.Reason.Length > 0);
    }

    [Fact]
    public async Task GetUserInfo_AfterAnImport_IsTheOwnerTheArchiveNames()
    {
        // Arrange
        var provider = await ImportedAsync(OneChat());

        // Act
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        provider.IsAuthorized.Should().BeTrue();
        owner.Id.Id.Should().Be(MetaPeople.IdOf(Owner));
        owner.FullName.Should().Be(Owner);
        owner.UserName.Should().Be(OwnerUsername);
    }

    [Fact]
    public async Task GetNextAuthProvider_ArchiveOfGroupsThatDoesNotTellItsOwner_AsksForIt()
    {
        // Arrange
        var archive = new InstagramArchive().Chat(GroupFolder, Group("Team", [Owner, Partner], Conversation(2, Partner)));
        var provider = await OpenAsync();

        // Act
        var question = await provider.GetNextAuthProvider(FileOf(archive), Cancellation);

        // Assert
        question.Should().BeOfType<FileImportOwnerAuthProvider>()
            .Which.Authors.Select(author => author.Name).Should().BeEquivalentTo(Owner, Partner);
    }

    // Nothing in the group tells who the owner is, and the archive names the owner only after it.
    private static string GroupThatAddedTheOwner() => Group("Team", [Owner, Partner, "Mira Member"],
        Message(Owner, FirstTimestampMs + 2000, "hi all"),
        Message(Partner, FirstTimestampMs + 1000, "hi"),
        Message(Partner, FirstTimestampMs, "Pat Partner added you to the group."));

    private static async Task<DtoServiceAction> AdditionInTheGroupAsync(InstagramDataProvider provider)
    {
        var group = (await provider.GetUserConversations(Cancellation)).Chats.Single();
        var messages = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = group.Id, PeerType = DtoInputPeerType.Chat } }, Cancellation);
        return messages.Single(message => message.ServiceAction is not null).ServiceAction!;
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupReadBeforeTheArchiveTellsTheOwner_GivesTheOwnerTheirAddition_AMemberOnce()
    {
        // Arrange
        var archive = new InstagramArchive()
            .Chat(GroupFolder, GroupThatAddedTheOwner())
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Owner();

        // Act
        var provider = await ImportedAsync(archive);

        // Assert
        (await AdditionInTheGroupAsync(provider)).AffectedUserIds.Should().Equal(MetaPeople.IdOf(Owner));
        var group = (await provider.GetUserConversations(Cancellation)).Chats.Single();
        (await provider.GetChatRoster(group.Id, Cancellation)).Users.Select(user => user.Id.Id).Should().Equal(
            MetaPeople.IdOf(Owner), MetaPeople.IdOf(Partner), MetaPeople.IdOf("Mira Member"));
        group.MembersCount.Should().Be(3);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetNextAuthProvider_ProfileUnderANewNameTheChatsDoNotUse_GivesTheOwnerTheirAddition_WhicheverChatComesFirst(bool isGroupFirst)
    {
        // Arrange
        var archive = new InstagramArchive().Owner("Остап Перейменований");
        archive = isGroupFirst
            ? archive.Chat(GroupFolder, GroupThatAddedTheOwner()).Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            : archive.Chat(PartnerFolder, Private(Partner, Conversation(2, Partner))).Chat(GroupFolder, GroupThatAddedTheOwner());

        // Act
        var provider = await ImportedAsync(archive);

        // Assert
        var owner = await provider.GetUserInfo(Cancellation);
        owner.Id.Id.Should().Be(MetaPeople.IdOf(Owner), "the private chat names the owner as the chats do");
        (await AdditionInTheGroupAsync(provider)).AffectedUserIds.Should().Equal(owner.Id.Id);
        var group = (await provider.GetUserConversations(Cancellation)).Chats.Single();
        (await provider.GetChatRoster(group.Id, Cancellation)).Users.Select(user => user.Id.Id).Should().Equal(
            owner.Id.Id, MetaPeople.IdOf(Partner), MetaPeople.IdOf("Mira Member"));
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupOfAnArchiveThatDoesNotTellItsOwner_GivesTheOwnerTheirAddition_AsTheAuthorPicked()
    {
        // Arrange
        var provider = await OpenAsync();
        var question = (FileImportOwnerAuthProvider)(await provider.GetNextAuthProvider(FileOf(new InstagramArchive().Chat(GroupFolder, GroupThatAddedTheOwner())), Cancellation))!;

        // Act
        var imported = await provider.GetNextAuthProvider(
            question with { OwnerUserId = question.Authors.Single(author => author.Name == Owner).UserId }, Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Messages.Should().Be(2, "the addition is no one's message");
        (await AdditionInTheGroupAsync(provider)).AffectedUserIds.Should().Equal(MetaPeople.IdOf(Owner));
    }

    [Fact]
    public async Task GetNextAuthProvider_ArchiveWithNothingToImport_SaysWhatItHeld()
    {
        // Arrange
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)), box: "message_requests")
            .Owner();
        var provider = await OpenAsync();

        // Act
        var act = () => provider.GetNextAuthProvider(FileOf(archive), Cancellation);

        // Assert
        var rejection = (await act.Should().ThrowAsync<FileImportRejectedException>()).Which;
        rejection.Reason.Should().Be(FileImportRejection.NothingToImport);
        rejection.Contents!.Skipped.Should().ContainSingle().Which.Singular.Should().Be("message request");
        provider.IsAuthorized.Should().BeFalse();
    }

    [Fact]
    public async Task GetNextAuthProvider_NewArchiveOverTheImport_IsReviewedAndAppliedOnlyWhenAsked()
    {
        // Arrange
        var provider = await ImportedAsync(OneChat());
        var newer = OneChat().Chat(SecondPartnerFolder, Private(SecondPartner, Conversation(2, SecondPartner)));

        // Act
        var review = (await provider.GetNextAuthProvider(FileOf(newer), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        var dialogsBeforeApplying = (await provider.GetUserConversations(Cancellation)).Dialogs.Count;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        review.Changes.Added.Should().ContainSingle().Which.Name.Should().Be(SecondPartner);
        dialogsBeforeApplying.Should().Be(1);
        (await provider.GetUserConversations(Cancellation)).Dialogs.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetNextAuthProvider_ArchiveOfAnotherAccount_IsTurnedDownWithItsOwner()
    {
        // Arrange
        const string stranger = "Sam Stranger";
        var provider = await ImportedAsync(OneChat());
        var foreign = new InstagramArchive()
            .Chat(PartnerFolder, Thread(Partner, [Partner, stranger], [Message(stranger, FirstTimestampMs, "hi")]))
            .Owner(stranger);

        // Act
        var act = () => provider.GetNextAuthProvider(FileOf(foreign), Cancellation);

        // Assert
        (await act.Should().ThrowAsync<FileImportRejectedException>()).Which.Should().BeEquivalentTo(
            new { Reason = FileImportRejection.AnotherAccount, AccountName = stranger }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task JoinAsync_RepeatSignIn_ReplacesTheChatsOfTheEarlierImport()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        var signingIn = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(FileOf(OneChat(3)), Cancellation);
        await (await OpenAsync(signingIn)).GetNextAuthProvider(FileOf(OneChat(5)), Cancellation);

        // Act
        await new InstagramProviderFactory().JoinAsync(signingIn, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        var joined = await (await OpenAsync(earlier)).GetUserConversations(Cancellation);
        joined.Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(5);
    }
}

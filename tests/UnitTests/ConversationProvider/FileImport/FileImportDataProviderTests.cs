using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using ProtoBuf;

using System.Globalization;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

/// <summary>Over a format of the tests' own: whatever a file-import provider does besides reading its format, it gets
/// from the shared base.</summary>
public class FileImportDataProviderTests
{
    private const string Team = "team";

    private static readonly DtoInputPeer TeamPeer = new() { Id = Team, PeerType = DtoInputPeerType.Chat };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static FileImportAuthProvider File(params string[] lines) =>
        new() { Content = new MemoryStream(Encoding.UTF8.GetBytes(string.Join('\n', lines))) };

    private static async Task<LinesProvider> OpenAsync(RecordingConversationProviderCache cache) =>
        (LinesProvider)await new LinesProviderFactory().Create("session", cache, Cancellation);

    [Fact]
    public async Task AFileThatTellsItsOwner_IsKeptAtOnce_AndServedNewestFirst()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());

        // Act
        var imported = await provider.GetNextAuthProvider(
            File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first", $"{Team};2;Pat Partner;second", $"{Team};1;Olive Owner;third"),
            Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Should().BeEquivalentTo(new { Groups = 1, Messages = 3L });
        provider.IsAuthorized.Should().BeTrue();
        (await provider.GetUserInfo(Cancellation)).FirstName.Should().Be("Olive Owner");
        (await provider.GetUserConversations(Cancellation)).Chats.Should().ContainSingle().Which.Title.Should().Be(Team);
        var page = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = TeamPeer }, Cancellation);
        page.Select(message => message.Text).Should().Equal("third", "second", "first");
    }

    [Fact]
    public async Task TheFilesName_LengthAndTheSessionsZone_ReachTheReader()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test +05:30", TimeSpan.FromMinutes(330), "Test +05:30", "Test +05:30");

        // Act
        await provider.GetNextAuthProvider(
            File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first") with { FileName = "Team chat.zip", Length = 40, TimeZone = zone },
            Cancellation);

        // Assert
        provider.LastFile.Should().BeEquivalentTo(new ExportFile("Team chat.zip", zone));
    }

    [Fact]
    public async Task AFileTheStepSaysNothingAbout_ReachesTheReaderWithNoNameAndNoZone_NotTheServersOwn()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());

        // Act
        await provider.GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first"), Cancellation);

        // Assert
        provider.LastFile.Should().BeEquivalentTo(new ExportFile(Name: null, TimeZone: null));
    }

    [Fact]
    public async Task AFileWhoseBytesAreAlreadyHere_IsReadOutsideTheContextOfThePageThatSentIt()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var outer = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());

        // Act
        Task<IAuthProvider?> import;
        try
        {
            import = provider.GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first"), Cancellation);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(outer);
        }

        // Assert
        (await import).Should().BeOfType<FileImportedAuthProvider>();
        provider.ReadIn.Should().BeNull("a page that reads in its own context answers no click until the import is over");
    }

    [Fact]
    public async Task AFileThatDoesNotTellItsOwner_AsksWhichAuthorIsTheUser_AndNamesThemAsTheFileDoes()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());

        // Act
        var question = await provider.GetNextAuthProvider(File($"{Team};1;Olive Owner;first", $"{Team};2;Pat Partner;second"), Cancellation);
        var authorized = provider.IsAuthorized;
        var imported = await provider.GetNextAuthProvider(((FileImportOwnerAuthProvider)question!) with { OwnerUserId = "2" }, Cancellation);

        // Assert
        question.Should().BeOfType<FileImportOwnerAuthProvider>().Which.Authors.Select(author => author.UserId).Should().BeEquivalentTo("1", "2");
        authorized.Should().BeFalse();
        imported.Should().BeOfType<FileImportedAuthProvider>();
        (await provider.GetUserInfo(Cancellation)).Should().BeEquivalentTo(new { Id = new { Id = "2" }, FirstName = "Pat", LastName = "Partner" });
    }

    [Fact]
    public async Task AnOwnerQuestionAnsweredWithNoOne_SignsInUnderTheFormatsOwnerlessName()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());

        // Act — two groups, so no single title can stand for the account.
        await provider.GetNextAuthProvider(File($"{Team};1;Olive Owner;first", "other;2;Pat Partner;second"), Cancellation);
        await provider.GetNextAuthProvider(new FileImportOwnerAuthProvider([]) { OwnerUserId = null }, Cancellation);

        // Assert
        (await provider.GetUserInfo(Cancellation)).Should().BeEquivalentTo(
            new { Id = new { Id = string.Empty }, FirstName = LinesProvider.OwnerlessAccount }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task EventsOfTheOwnerAFileDoesNotTell_TakeTheAuthorPicked_WhoIsAMemberOnce()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var question = await provider.GetNextAuthProvider(
            File($"{Team};1;Olive Owner;first", $"{Team};2;Pat Partner;second", $"{Team};+;2;you", $"{Team};+;you;3"), Cancellation);

        // Act
        await provider.GetNextAuthProvider(((FileImportOwnerAuthProvider)question!) with { OwnerUserId = "1" }, Cancellation);

        // Assert
        var events = (await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = TeamPeer }, Cancellation))
            .Where(message => message.ServiceAction is not null)
            .Select(message => (message.ServiceAction!.ActorUserId, string.Join(",", message.ServiceAction.AffectedUserIds!)));
        events.Should().Equal(("1", "3"), ("2", "1"));
        (await provider.GetChatRoster(Team, Cancellation)).Users.Select(user => user.Id.Id).Should().Equal("1", "2", "3");
        (await provider.GetUserConversations(Cancellation)).Chats.Single().MembersCount.Should().Be(3, "the owner the stand-in became was a member already");
    }

    [Fact]
    public async Task EventsOfTheOwnerAFileDoesNotTell_WithNoAuthorTheUsers_LoseTheOwner_AndAnEventOfNoOneElseIsLeftOut()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var question = await provider.GetNextAuthProvider(
            File($"{Team};1;Olive Owner;first", $"{Team};+;you;3", $"{Team};2;Pat Partner;second", $"{Team};+;2;you"), Cancellation);

        // Act
        var imported = await provider.GetNextAuthProvider(((FileImportOwnerAuthProvider)question!) with { OwnerUserId = null }, Cancellation);

        // Assert
        var messages = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = TeamPeer }, Cancellation);
        messages.Select(message => message.MessageId).Should().Equal("3", "2", "1");
        messages.Single(message => message.ServiceAction is not null).ServiceAction.Should().BeEquivalentTo(
            new { ActorUserId = string.Empty, AffectedUserIds = new[] { "3" } }, options => options.ExcludingMissingMembers());
        (await provider.GetChatRoster(Team, Cancellation)).Users.Select(user => user.Id.Id).Should().Equal("1", "2", "3");
        var chat = (await provider.GetUserConversations(Cancellation)).Chats.Single();
        chat.Should().BeEquivalentTo(
            new { MessagesCount = 3, ServiceMessagesCount = 1, LastMessageId = "3", MembersCount = 3 }, options => options.ExcludingMissingMembers());
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Should().BeEquivalentTo(
            new { Messages = 2L, MemberEvents = 1L }, options => options.ExcludingMissingMembers(), "the event kept is no one's message");
    }

    [Fact]
    public async Task EventsOfTheOwner_ReadBeforeTheFileToldTheOwner_TakeTheOwnerItTells_WithoutAQuestion()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());

        // Act
        var imported = await provider.GetNextAuthProvider(
            File($"{Team};2;Pat Partner;second", $"{Team};+;2;you", "owner;1;Olive Owner"), Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>();
        var added = (await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = TeamPeer }, Cancellation))
            .Single(message => message.ServiceAction is not null);
        added.ServiceAction!.AffectedUserIds.Should().Equal("1");
        (await provider.GetChatRoster(Team, Cancellation)).Users.Select(user => user.Id.Id).Should().Equal("2", "1");
    }

    [Fact]
    public async Task EventsOfTheOwner_InALaterFileThatDoesNotTellTheOwner_TakeTheCorpussOwner()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        await provider.GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first"), Cancellation);

        // Act
        var review = await provider.GetNextAuthProvider(File("other;2;Pat Partner;hi", "other;+;2;you"), Cancellation);
        await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)review!) with { Apply = true }, Cancellation);

        // Assert
        var added = (await provider.GetRequestedMessages(
                new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = "other", PeerType = DtoInputPeerType.Chat } }, Cancellation))
            .Single(message => message.ServiceAction is not null);
        added.ServiceAction!.AffectedUserIds.Should().Equal("1");
    }

    [Fact]
    public async Task ANewFileOverTheCorpus_ChangesNothingUntilItsReviewComesBackApplied()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        await provider.GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first"), Cancellation);
        string[] longer = ["owner;1;Olive Owner", $"{Team};1;Olive Owner;first", $"{Team};1;Olive Owner;second"];

        // Act
        var review = await provider.GetNextAuthProvider(File(longer), Cancellation);
        var countWhileReviewed = await provider.GetMessagesCount(TeamPeer, Cancellation);
        var dropped = await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)review!) with { Apply = false }, Cancellation);
        var countAfterDrop = await provider.GetMessagesCount(TeamPeer, Cancellation);
        var again = await provider.GetNextAuthProvider(File(longer), Cancellation);
        var applied = await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)again!) with { Apply = true }, Cancellation);

        // Assert
        review.Should().BeOfType<FileImportReviewAuthProvider>().Which.Changes.Updated.Should().ContainSingle();
        countWhileReviewed.Should().Be(1);
        dropped.Should().BeNull();
        countAfterDrop.Should().Be(1);
        applied.Should().BeOfType<FileImportedAuthProvider>().Which.Changes!.Updated.Should().ContainSingle();
        (await provider.GetMessagesCount(TeamPeer, Cancellation)).Should().Be(2);
        (await OpenAsync(cache)).IsAuthorized.Should().BeTrue();
    }

    private static readonly string[] OneMessage = ["owner;1;Olive Owner", $"{Team};1;Olive Owner;first"];

    private static readonly string[] FourMessages = [.. OneMessage, $"{Team};2;Pat Partner;second", $"{Team};1;Olive Owner;third", $"{Team};2;Pat Partner;fourth"];

    private static async Task<IEnumerable<string?>> TeamTextsAsync(FileImportDataProvider provider) =>
        (await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = TeamPeer }, Cancellation)).Select(message => message.Text);

    /// <returns>The provider with the chat of one message, and the review of the file of four.</returns>
    private static async Task<(LinesProvider Provider, FileImportReviewAuthProvider Review)> ReviewedAsync(RecordingConversationProviderCache cache)
    {
        var provider = await OpenAsync(cache);
        await provider.GetNextAuthProvider(File(OneMessage), Cancellation);
        var review = (await provider.GetNextAuthProvider(File(FourMessages), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        return (provider, review);
    }

    [Fact]
    public async Task AnApplyWhoseDropOfTheReplacedRowsFails_KeepsWhatItCommitted_ForTheOpenProviderAndANewOne()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var (provider, review) = await ReviewedAsync(cache);
        var deletions = 0;
        cache.BeforeDataDelete = _ =>
        {
            if (deletions++ == 0)
                throw new IOException("The rows cannot be deleted.");
        };

        // Act
        var applied = await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        applied.Should().BeOfType<FileImportedAuthProvider>();
        deletions.Should().BeGreaterThan(0);
        (await TeamTextsAsync(provider)).Should().Equal("fourth", "third", "second", "first");
        (await TeamTextsAsync(await OpenAsync(cache))).Should().Equal("fourth", "third", "second", "first");
    }

    [Fact]
    public async Task AReadThatFailsRightAfterTheCommit_TakesNothingFromIt()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var (provider, review) = await ReviewedAsync(cache);
        cache.BeforeDataWrite = key =>
        {
            if (key == ExportCorpusKeys.Meta)
                cache.BeforeDataRead = read => throw new IOException($"The row '{read}' cannot be read.");
        };

        // Act
        var applied = await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        cache.BeforeDataRead = null;

        // Assert
        applied.Should().BeOfType<FileImportedAuthProvider>();
        (await TeamTextsAsync(provider)).Should().Equal("fourth", "third", "second", "first");
        (await TeamTextsAsync(await OpenAsync(cache))).Should().Equal("fourth", "third", "second", "first");
    }

    [Fact]
    public async Task AnApplyTheStoreRefuses_LeavesTheCorpusBefore_AndNoRowOfTheFile()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        await provider.GetNextAuthProvider(File(OneMessage), Cancellation);
        var rowsBefore = cache.Data.Keys.ToList();
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(File(FourMessages), Cancellation))!;
        cache.RefusedDataKey = ExportCorpusKeys.Meta;

        // Act
        var apply = () => provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        await apply.Should().ThrowAsync<IOException>();
        cache.RefusedDataKey = null;
        cache.Data.Keys.Should().Equal(rowsBefore);
        (await TeamTextsAsync(provider)).Should().Equal("first");
        (await TeamTextsAsync(await OpenAsync(cache))).Should().Equal("first");
    }

    [Fact]
    public async Task AnApplyCancelledBeforeItsCommit_LeavesTheCorpusBefore_AndNoRowOfTheFile()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        await provider.GetNextAuthProvider(File(OneMessage), Cancellation);
        var rowsBefore = cache.Data.Keys.ToList();
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(File(FourMessages), Cancellation))!;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        cache.BeforeDataRead = key =>
        {
            if (key == ExportCorpusKeys.Meta)
                cancellation.Cancel();
        };

        // Act
        var apply = () => provider.GetNextAuthProvider(review with { Apply = true }, cancellation.Token);

        // Assert
        await apply.Should().ThrowAsync<OperationCanceledException>();
        cache.BeforeDataRead = null;
        cache.Data.Keys.Should().Equal(rowsBefore);
        (await TeamTextsAsync(provider)).Should().Equal("first");
        (await TeamTextsAsync(await OpenAsync(cache))).Should().Equal("first");
    }

    [Fact]
    public async Task AnApplyCancelledAsItsCommitIsWritten_KeepsTheCommit()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var (provider, review) = await ReviewedAsync(cache);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        cache.BeforeDataWrite = key =>
        {
            if (key == ExportCorpusKeys.Meta)
                cancellation.Cancel();
        };

        // Act
        var applied = await provider.GetNextAuthProvider(review with { Apply = true }, cancellation.Token);

        // Assert
        applied.Should().BeOfType<FileImportedAuthProvider>();
        (await TeamTextsAsync(provider)).Should().Equal("fourth", "third", "second", "first");
        (await TeamTextsAsync(await OpenAsync(cache))).Should().Equal("fourth", "third", "second", "first");
    }

    [Fact]
    public async Task ASignInWhoseSummaryFailsAfterTheCommit_KeepsTheChatsItCommitted()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        provider.FailsToDescribe = true;

        // Act
        var signIn = () => provider.GetNextAuthProvider(File(FourMessages), Cancellation);

        // Assert
        await signIn.Should().ThrowAsync<InvalidOperationException>();
        (await TeamTextsAsync(await OpenAsync(cache))).Should().Equal("fourth", "third", "second", "first");
    }

    [Fact]
    public async Task AFileWithNoChatTheReaderKeeps_IsNothingToImport_ToldTheFormatsWay_AndLeavesNoRowsBehind()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        var rowsBefore = cache.Data.Keys.ToList();

        // Act
        var act = () => provider.GetNextAuthProvider(File("owner;1;Olive Owner"), Cancellation);

        // Assert
        var rejection = (await act.Should().ThrowAsync<FileImportRejectedException>()).Which;
        rejection.Reason.Should().Be(FileImportRejection.NothingToImport);
        rejection.Contents.Should().BeEquivalentTo(new FileImportSummary { Groups = 0, Messages = 0 });
        cache.Data.Keys.Should().Equal(rowsBefore);
        provider.IsAuthorized.Should().BeFalse();
    }

    [Fact]
    public async Task AFileOfAnotherAccount_IsTurnedDownWithWhoseItIs_AndLeavesNoRowsBehind()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        await provider.GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first"), Cancellation);
        var rowsBefore = cache.Data.Keys.ToList();

        // Act
        var act = () => provider.GetNextAuthProvider(File("owner;2;Pat Partner", $"{Team};2;Pat Partner;hello"), Cancellation);

        // Assert
        (await act.Should().ThrowAsync<FileImportRejectedException>())
            .Which.Should().BeEquivalentTo(new { Reason = FileImportRejection.AnotherAccount, AccountName = "Pat Partner" });
        cache.Data.Keys.Should().Equal(rowsBefore);
    }

    [Fact]
    public async Task Create_WithoutASession_IsRefused()
    {
        // Act
        var act = () => new LinesProviderFactory().Create(string.Empty, new RecordingConversationProviderCache(), Cancellation);

        // Assert
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task JoinAsync_BringsTheCorpusOfARepeatSignIn_IntoTheEarlierOne()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first"), Cancellation);
        var joining = new RecordingConversationProviderCache();
        await (await OpenAsync(joining)).GetNextAuthProvider(
            File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first", $"{Team};1;Olive Owner;second"), Cancellation);

        // Act
        var changes = (await new LinesProviderFactory().JoinAsync(joining, earlier, TimeZoneInfo.Utc, Cancellation)).Changes;

        // Assert
        changes.Updated.Should().ContainSingle();
        (await (await OpenAsync(earlier)).GetMessagesCount(TeamPeer, Cancellation)).Should().Be(2);
    }

    [Fact]
    public async Task ACorpusNoFileToldTheOwnerOf_TakesTheOwnerOfTheFirstFileThatTells()
    {
        // Arrange — a chat in which only the partner wrote: no group to ask about, no owner told.
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        await provider.GetNextAuthProvider(File("@pat;2;Pat Partner;hello"), Cancellation);
        var ownerBefore = await provider.GetUserInfo(Cancellation);

        // Act
        var review = await provider.GetNextAuthProvider(File("owner;1;Olive Owner", "@ann;3;Ann Other;hi", "@ann;1;Olive Owner;hey"), Cancellation);
        var knownToTheReader = provider.LastFile!.KnownOwner;
        await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)review!) with { Apply = true }, Cancellation);

        // Assert
        ownerBefore.Id.Id.Should().BeEmpty();
        knownToTheReader.Should().BeNull();
        (await provider.GetUserInfo(Cancellation)).Should().BeEquivalentTo(
            new { Id = new { Id = "1" }, FirstName = "Olive Owner" }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ACorpusTheUserSaidNoAuthorIsTheirs_StaysWithoutAnOwner_WhateverALaterFileTells()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var question = await provider.GetNextAuthProvider(File($"{Team};1;Olive Owner;first", $"{Team};2;Pat Partner;second"), Cancellation);
        await provider.GetNextAuthProvider(((FileImportOwnerAuthProvider)question!) with { OwnerUserId = null }, Cancellation);

        // Act
        var review = await provider.GetNextAuthProvider(
            File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first", $"{Team};1;Olive Owner;third"), Cancellation);
        var knownToTheReader = provider.LastFile!.KnownOwner;
        await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)review!) with { Apply = true }, Cancellation);

        // Assert
        knownToTheReader!.Id.Id.Should().BeEmpty();
        (await provider.GetUserInfo(Cancellation)).Id.Id.Should().BeEmpty();
    }

    [Fact]
    public async Task TheOwnerTheUserPicked_ReachesTheReaderAsPicked_UntilAFileTellsTheOwner()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var question = await provider.GetNextAuthProvider(File($"{Team};1;Olive Owner;first", $"{Team};2;Pat Partner;second"), Cancellation);
        await provider.GetNextAuthProvider(((FileImportOwnerAuthProvider)question!) with { OwnerUserId = "1" }, Cancellation);

        // Act
        var review = await provider.GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first"), Cancellation);
        var whilePicked = provider.LastFile;
        await provider.GetNextAuthProvider(((FileImportReviewAuthProvider)review!) with { Apply = true }, Cancellation);
        await provider.GetNextAuthProvider(File($"{Team};1;Olive Owner;first", $"{Team};1;Olive Owner;fourth"), Cancellation);

        // Assert
        whilePicked.Should().BeEquivalentTo(
            new { KnownOwner = new { Id = new { Id = "1" }, FirstName = "Olive", LastName = "Owner" }, IsKnownOwnerPicked = true },
            options => options.ExcludingMissingMembers());
        provider.LastFile.Should().BeEquivalentTo(
            new { KnownOwner = new { Id = new { Id = "1" }, FirstName = "Olive Owner" }, IsKnownOwnerPicked = false },
            options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task JoinAsync_IntoACorpusNoFileToldTheOwnerOf_TakesTheJoiningOwnerAndWhereItCameFrom()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(File("@pat;2;Pat Partner;hello"), Cancellation);
        var joining = new RecordingConversationProviderCache();
        var joiningProvider = await OpenAsync(joining);
        var question = await joiningProvider.GetNextAuthProvider(File($"{Team};1;Olive Owner;first", $"{Team};2;Pat Partner;second"), Cancellation);
        await joiningProvider.GetNextAuthProvider(((FileImportOwnerAuthProvider)question!) with { OwnerUserId = "1" }, Cancellation);

        // Act
        await new LinesProviderFactory().JoinAsync(joining, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        (await new ExportCorpusStore(earlier).ReadMetaAsync(Cancellation)).Should().BeEquivalentTo(
            new { Owner = new { Id = new { Id = "1" } }, OwnerSource = ExportOwnerSource.Picked }, options => options.ExcludingMissingMembers());
    }

    /// <summary>A file of lines: an optional <c>owner;id;name</c>, then <c>group;authorId;authorName;text</c>, the lines
    /// of a group together; a group named <c>@id</c> is a chat with one person, whose first author is the partner.</summary>
    [Fact]
    public void ExportSummary_WhetherAuthorsGoByProfileNames_SurvivesTheStore()
    {
        // Act
        var restored = Serializer.Deserialize<ExportSummary>(ExportCorpusWriter.Serialize(new ExportSummary { Messages = 3, AuthorsGoByProfileNames = true }).AsSpan());

        // Assert
        restored.AuthorsGoByProfileNames.Should().BeTrue();
    }

    [Fact]
    public async Task ChangeZoneAsync_OfAFormatWhoseTimesCarryTheirZone_ChangesNoRow()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        await provider.GetNextAuthProvider(File("owner;1;Olive Owner", $"{Team};1;Olive Owner;first", $"{Team};2;Pat Partner;second"), Cancellation);
        var rows = cache.Data.ToDictionary(row => row.Key, row => row.Value.ToArray());

        // Act
        var changes = await provider.ChangeZoneAsync(TestTimeZones.Kyiv, Cancellation);

        // Assert
        changes.Should().BeEquivalentTo(new ConversationChanges());
        cache.Data.Should().BeEquivalentTo(rows);
    }

    private sealed class LinesProvider(IConversationProviderCache cache) : FileImportDataProvider(cache, clock: null)
    {
        public const string OwnerlessAccount = "Lines file";

        private const string PrivatePrefix = "@";

        // A line "chat;+;actor;member,member" is a join; "you" (the stand-in) names the owner the file does not tell.
        private const string EventMark = "+";

        public override ProviderProfile Profile { get; } = new("A lines file", ProviderCapabilities.None, ProviderData.None, ProviderMediaTypes.Attachments, ConversationKinds.Private);

        protected override string OwnerlessName => OwnerlessAccount;

        public ExportFile? LastFile { get; private set; }

        public SynchronizationContext? ReadIn { get; private set; }

        protected override Task<ExportSummary> ReadAsync(
            Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
        {
            LastFile = file;
            ReadIn = SynchronizationContext.Current;
            return ReadLinesAsync(stream, sink, cancellationToken);
        }

        private static async Task<ExportSummary> ReadLinesAsync(Stream stream, IExportCorpusSink sink, CancellationToken cancellationToken)
        {
            var lines = await FileImports.LinesOfAsync(stream, cancellationToken);

            DtoUser? owner = null;
            var messages = 0L;
            var groups = 0;
            var privateChats = 0;
            foreach (var group in lines.Select(line => line.Split(';')).GroupBy(parts => parts[0], StringComparer.Ordinal))
            {
                if (group.Key == "owner")
                {
                    var parts = group.Single();
                    owner = new DtoUser { Id = parts[1], FirstName = parts[2] };
                    continue;
                }

                var isPrivate = group.Key.StartsWith(PrivatePrefix, StringComparison.Ordinal);
                var chatId = isPrivate ? group.Key[PrivatePrefix.Length..] : group.Key;
                var kind = isPrivate ? ConversationKind.Private : ConversationKind.Group;
                await sink.BeginConversationAsync(kind, chatId, cancellationToken);
                var authors = new Dictionary<string, (string Name, int Messages)>(StringComparer.Ordinal);
                var named = new List<string>();
                var number = 0;
                foreach (var parts in group)
                {
                    number++;
                    var message = new DtoMessage
                    {
                        MessageId = number.ToString(CultureInfo.InvariantCulture),
                        Date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(number),
                    };
                    if (parts[1] == EventMark)
                    {
                        List<string> affected = [.. parts[3].Split(',')];
                        message.ServiceAction = new DtoServiceAction { Type = DtoMembershipEventType.Joined, ActorUserId = parts[2], AffectedUserIds = affected };
                        named.AddRange(affected.Prepend(parts[2]));
                    }
                    else
                    {
                        authors[parts[1]] = (parts[2], authors.GetValueOrDefault(parts[1]).Messages + 1);
                        message.FromId = parts[1];
                        message.Text = parts[3];
                    }

                    await sink.MessageAsync(message, cancellationToken);
                }

                await sink.CompleteConversationAsync(ConversationOf(kind, chatId, number, authors, named), cancellationToken);
                groups += isPrivate ? 0 : 1;
                privateChats += isPrivate ? 1 : 0;
                messages += number;
            }

            return new ExportSummary { Owner = owner, Groups = groups, PrivateChats = privateChats, Messages = messages };
        }

        // The people only events name are members, as a reader of a format with events writes them; the owner a file
        // does not tell among them is the stand-in.
        private static ExportConversation ConversationOf(
            ConversationKind kind, string chatId, int messagesCount, Dictionary<string, (string Name, int Messages)> authors, List<string> named)
        {
            var end = new ExportChatEnd(
                messagesCount,
                messagesCount.ToString(CultureInfo.InvariantCulture),
                new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(messagesCount));
            List<DtoUser> participants =
            [
                .. authors.Select(author => new DtoUser { Id = author.Key, FirstName = author.Value.Name }),
                .. named
                    .Where(id => id.Length > 0 && !authors.ContainsKey(id))
                    .Distinct(StringComparer.Ordinal)
                    .Select(id => id == ExportOwnerPlaceholder.UserId ? ExportOwnerPlaceholder.User : new DtoUser { Id = id, FirstName = id }),
            ];
            var messagesByParticipant = authors.ToDictionary(author => author.Key, author => author.Value.Messages, StringComparer.Ordinal);
            return kind == ConversationKind.Private
                ? ExportConversation.Private(chatId, participants[0], participants, messagesByParticipant, end)
                : ExportConversation.Group(chatId, chatId, participants.Count, participants, messagesByParticipant, end);
        }

        public bool FailsToDescribe { get; set; }

        protected override FileImportSummary Describe(ExportSummary summary) =>
            FailsToDescribe
                ? throw new InvalidOperationException("The summary cannot be told.")
                : new() { Groups = summary.Groups, Messages = summary.Messages };
    }

    private sealed class LinesProviderFactory : FileImportProviderFactory
    {
        public override string ProviderName => "Lines";

        protected override FileImportDataProvider Open(IConversationProviderCache cache) => new LinesProvider(cache);
    }
}

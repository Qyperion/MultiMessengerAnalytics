using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

/// <summary>Files chosen together, over a format of the tests' own whose every file is one group.</summary>
public class FileImportChosenFilesTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static (string Name, byte[] Content) File(string name, params string[] lines) =>
        (name, Encoding.UTF8.GetBytes(string.Join('\n', lines)));

    private static FileImportAuthProvider Chosen(InMemoryChosenFiles files) => new() { Files = files };

    private static async Task<ChatProvider> OpenAsync(RecordingConversationProviderCache cache) =>
        (ChatProvider)await new ChatProviderFactory().Create("session", cache, Cancellation);

    private static DtoInputPeer Peer(string chat) => new() { Id = chat, PeerType = DtoInputPeerType.Chat };

    [Fact]
    public async Task ChosenFiles_AreSentOneAtATimeInTheirOrder_AndKeptTogether_WithOneSummary()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(
            File("hike.txt", "owner;1;Olive", "hike;1;Olive;up", "hike;2;Pat;down"),
            File("book club.txt", "book club;3;Rae;read"),
            File("chess.txt", "chess;1;Olive;e4", "chess;3;Rae;e5", "chess;1;Olive;Nf3"));

        // Act
        var imported = await provider.GetNextAuthProvider(Chosen(files), Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Should().BeEquivalentTo(
            new { Groups = 3, Messages = 6L, LeftOut = Array.Empty<FileImportLeftOut>() });
        files.Sent.Should().Equal(0, 1, 2);
        files.Overlaps.Should().Be(0, "a file is let go before the next one is asked for");
        provider.Read.Select(file => file.Name).Should().Equal("hike.txt", "book club.txt", "chess.txt");
        (await provider.GetUserConversations(Cancellation)).Chats.Select(chat => chat.Title).Should().BeEquivalentTo("hike", "book club", "chess");
        (await provider.GetUserInfo(Cancellation)).Id.Id.Should().Be("1");
    }

    [Fact]
    public async Task ALaterFile_IsToldTheOwnerAnEarlierFileOfTheSameChoiceTold()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"), File("chess.txt", "chess;1;Olive;e4"));

        // Act
        await provider.GetNextAuthProvider(Chosen(files), Cancellation);

        // Assert
        provider.Read.Select(file => file.KnownOwner?.Id.Id).Should().Equal(null, "1");
    }

    [Fact]
    public async Task AFileTurnedDownInTheMiddle_LeavesTheOthersToBeTaken_AndIsNamedInTheSummary()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(
            File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"),
            File("notes.txt", "reject"),
            File("chess.txt", "chess;1;Olive;e4"));

        // Act
        var imported = (FileImportedAuthProvider)(await provider.GetNextAuthProvider(Chosen(files), Cancellation))!;

        // Assert
        imported.Summary.Groups.Should().Be(2);
        imported.Summary.LeftOut.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { FileName = "notes.txt", Reason = new { Reason = FileImportRejection.UnknownContent } });
        files.Sent.Should().Equal(0, 1, 2);
    }

    [Fact]
    public async Task AFileOfAKindTheProviderDoesNotRead_IsLeftOutWithoutStoppingTheRest()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(File("photo.jpg", "hike;1;Olive;up"), File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"))
        {
            OfAnotherKind = new HashSet<string> { "photo.jpg" },
        };

        // Act
        var imported = (FileImportedAuthProvider)(await provider.GetNextAuthProvider(Chosen(files), Cancellation))!;

        // Assert
        imported.Summary.LeftOut.Should().ContainSingle().Which.Reason.Reason.Should().Be(FileImportRejection.WrongFileType);
        imported.Summary.Groups.Should().Be(1);
    }

    [Fact]
    public async Task TwoFilesOfOneChat_TakeTheLaterOne_AndLeaveOutTheEarlierSoTheUserSeesIt()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(
            File("hike (old).txt", "owner;1;Olive", "hike;1;Olive;up"),
            File("hike.txt", "owner;1;Olive", "hike;1;Olive;up", "hike;2;Pat;down", "hike;1;Olive;again"));

        // Act
        var imported = (FileImportedAuthProvider)(await provider.GetNextAuthProvider(Chosen(files), Cancellation))!;

        // Assert
        imported.Summary.LeftOut.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { FileName = "hike (old).txt", Reason = new { Reason = FileImportRejection.SameChatLater } });
        (await provider.GetMessagesCount(Peer("hike"), Cancellation)).Should().Be(3);
    }

    [Fact]
    public async Task AGroupReadBeforeTheOwnerWasTold_IsReadAgainOnceALaterFileTellsIt_AndNobodyIsAsked()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(File("hike.txt", "hike;1;Olive;up", "hike;2;Pat;down"), File("chess.txt", "owner;1;Olive", "chess;1;Olive;e4"));

        // Act
        var imported = await provider.GetNextAuthProvider(Chosen(files), Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Groups.Should().Be(2);
        files.Sent.Should().Equal(0, 1, 0);
        provider.Read.Select(file => (file.Name, file.KnownOwner?.Id.Id)).Should().Equal(("hike.txt", null), ("chess.txt", null), ("hike.txt", "1"));
    }

    [Fact]
    public async Task GroupsNoneOfWhichTellsTheOwner_AskOnce_AboutTheAuthorsOfThemAll()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(
            File("hike.txt", "hike;1;Olive;up", "hike;2;Pat;down"),
            File("chess.txt", "chess;1;Olive;e4", "chess;3;Rae;e5", "chess;1;Olive;Nf3"));

        // Act
        var question = (await provider.GetNextAuthProvider(Chosen(files), Cancellation)).Should().BeOfType<FileImportOwnerAuthProvider>().Subject;
        var imported = await provider.GetNextAuthProvider(question with { OwnerUserId = "1" }, Cancellation);

        // Assert
        question.Authors.Should().BeEquivalentTo(
            [new FileImportAuthor("1", "Olive", 3, 2), new FileImportAuthor("2", "Pat", 1, 1), new FileImportAuthor("3", "Rae", 1, 1)],
            options => options.WithStrictOrdering());
        files.Sent.Should().Equal(0, 1);
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Groups.Should().Be(2);
        (await provider.GetUserInfo(Cancellation)).FirstName.Should().Be("Olive");
    }

    [Fact]
    public async Task TwoFilesOfOneGroup_CountItOnce_InTheQuestionAboutTheOwner()
    {
        // Arrange — the later file of the group holds one more message of Pat's.
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(
            File("hike.txt", "hike;1;Olive;up", "hike;2;Pat;down"),
            File("hike later.txt", "hike;1;Olive;up", "hike;2;Pat;down", "hike;2;Pat;home"),
            File("chess.txt", "chess;1;Olive;e4"));

        // Act
        var question = (await provider.GetNextAuthProvider(Chosen(files), Cancellation)).Should().BeOfType<FileImportOwnerAuthProvider>().Subject;

        // Assert
        question.Authors.Should().Equal(new FileImportAuthor("1", "Olive", 2, 2), new FileImportAuthor("2", "Pat", 2, 1));
    }

    [Fact]
    public async Task FilesOfAnotherAccountThanTheFirstToTellIt_AreLeftOut_AndTheRestTaken()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"), File("chess.txt", "owner;2;Pat", "chess;2;Pat;e4"));

        // Act
        var imported = (FileImportedAuthProvider)(await provider.GetNextAuthProvider(Chosen(files), Cancellation))!;

        // Assert
        imported.Summary.LeftOut.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { FileName = "chess.txt", Reason = new { Reason = FileImportRejection.AnotherAccount, AccountName = "Pat" } });
        (await provider.GetUserConversations(Cancellation)).Chats.Should().ContainSingle().Which.Title.Should().Be("hike");
    }

    [Fact]
    public async Task ALeftOutFile_WhoseNameAnotherChosenFileHas_IsPlacedAmongThem_AndOneOfItsOwnNameIsNot()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        var files = new InMemoryChosenFiles(
            File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"),
            File("camp.txt", "reject"),
            File("hike.txt", "owner;1;Olive", "hike;1;Olive;up", "hike;2;Pat;down"));

        // Act
        var imported = (FileImportedAuthProvider)(await provider.GetNextAuthProvider(Chosen(files), Cancellation))!;

        // Assert
        imported.Summary.LeftOut.Select(file => file.FileName).Should().Equal("hike.txt", "camp.txt");
        imported.Summary.LeftOut.Select(file => file.Place).Should().Equal(new ChosenFilePlace(1, 3), null);
    }

    [Fact]
    public async Task NoFileTaken_FailsWithWhyForEachFile_AndLeavesNoRowsBehind()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        var rowsBefore = cache.Data.Keys.ToList();
        var files = new InMemoryChosenFiles(File("a.txt", "reject"), File("b.txt", "reject"));

        // Act
        var act = () => provider.GetNextAuthProvider(Chosen(files), Cancellation);

        // Assert
        (await act.Should().ThrowAsync<NoFileTakenException>()).Which.LeftOut.Select(file => file.FileName).Should().Equal("a.txt", "b.txt");
        provider.IsAuthorized.Should().BeFalse();
        cache.Data.Keys.Should().Equal(rowsBefore);
    }

    [Fact]
    public async Task OneChosenFileTurnedDown_FailsWithItsOwnReason_AsAFileAloneWould()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());

        // Act
        var act = () => provider.GetNextAuthProvider(Chosen(new InMemoryChosenFiles(File("a.txt", "reject"))), Cancellation);

        // Assert
        (await act.Should().ThrowAsync<FileImportRejectedException>()).Which.Reason.Should().Be(FileImportRejection.UnknownContent);
    }

    [Fact]
    public async Task CallingOffInTheMiddle_OfASignIn_KeepsNothing()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        var rowsBefore = cache.Data.Keys.ToList();
        var files = new InMemoryChosenFiles(File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"), File("chess.txt", "chess;1;Olive;e4"))
        {
            CanceledAt = 1,
        };

        // Act
        var act = () => provider.GetNextAuthProvider(Chosen(files), Cancellation);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        provider.IsAuthorized.Should().BeFalse();
        cache.Data.Keys.Should().Equal(rowsBefore);
    }

    [Fact]
    public async Task CallingOffInTheMiddle_OfAnUpdate_LeavesTheCorpusAsItWas()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        await provider.GetNextAuthProvider(Chosen(new InMemoryChosenFiles(File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"))), Cancellation);
        var rowsBefore = cache.Data.Keys.ToList();
        var files = new InMemoryChosenFiles(File("hike.txt", "hike;1;Olive;up", "hike;1;Olive;again"), File("chess.txt", "chess;1;Olive;e4"))
        {
            CanceledAt = 1,
        };

        // Act
        var act = () => provider.GetNextAuthProvider(Chosen(files), Cancellation);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        cache.Data.Keys.Should().Equal(rowsBefore);
        (await provider.GetMessagesCount(Peer("hike"), Cancellation)).Should().Be(1);
    }

    [Fact]
    public async Task ChosenFilesOverTheCorpus_ComeAsOneReview_AndAreAppliedTogether()
    {
        // Arrange
        var provider = await OpenAsync(new RecordingConversationProviderCache());
        await provider.GetNextAuthProvider(Chosen(new InMemoryChosenFiles(File("hike.txt", "owner;1;Olive", "hike;1;Olive;up"))), Cancellation);
        var files = new InMemoryChosenFiles(
            File("hike.txt", "hike;1;Olive;up", "hike;2;Pat;down"),
            File("chess.txt", "chess;1;Olive;e4"),
            File("notes.txt", "reject"));

        // Act
        var review = (await provider.GetNextAuthProvider(Chosen(files), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        var countWhileReviewed = await provider.GetMessagesCount(Peer("hike"), Cancellation);
        var applied = await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        review.Changes.Updated.Select(chat => chat.Name).Should().Equal("hike");
        review.Changes.Added.Select(chat => chat.Name).Should().Equal("chess");
        review.Summary.LeftOut.Select(file => file.FileName).Should().Equal("notes.txt");
        review.Summary.Groups.Should().Be(2);
        countWhileReviewed.Should().Be(1);
        applied.Should().BeOfType<FileImportedAuthProvider>().Which.Changes!.Added.Should().ContainSingle();
        (await provider.GetMessagesCount(Peer("hike"), Cancellation)).Should().Be(2);
        (await provider.GetMessagesCount(Peer("chess"), Cancellation)).Should().Be(1);
        provider.Read.Skip(1).Select(file => file.KnownOwner?.Id.Id).Should().Equal("1", "1", "1");
    }

    /// <summary>A file of one group: an optional <c>owner;id;name</c>, then <c>group;authorId;authorName;text</c>; a
    /// file of <c>reject</c> alone is turned down. An author with the known owner's id is the owner.</summary>
    private sealed class ChatProvider(IConversationProviderCache cache) : FileImportDataProvider(cache, clock: null)
    {
        public override ProviderProfile Profile { get; } =
            new("A chat file", ProviderCapabilities.None, ProviderData.None, ProviderMediaTypes.Attachments, ConversationKinds.Groups);

        protected override string OwnerlessName => "Chat files";

        public List<ExportFile> Read { get; } = [];

        protected override async Task<ExportSummary> ReadAsync(
            Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
        {
            Read.Add(file);
            var lines = await FileImports.LinesOfAsync(stream, cancellationToken);
            if (lines is ["reject"])
                throw new FileImportRejectedException(FileImportRejection.UnknownContent, "Not a chat file.");

            DtoUser? owner = null;
            var chat = string.Empty;
            var authors = new Dictionary<string, (string Name, int Messages)>(StringComparer.Ordinal);
            var number = 0;
            foreach (var parts in lines.Select(line => line.Split(';')))
            {
                if (parts[0] == "owner")
                {
                    owner = new DtoUser { Id = parts[1], FirstName = parts[2] };
                    continue;
                }

                if (number == 0)
                {
                    chat = parts[0];
                    await sink.BeginConversationAsync(ConversationKind.Group, chat, cancellationToken);
                }

                number++;
                authors[parts[1]] = (parts[2], authors.GetValueOrDefault(parts[1]).Messages + 1);
                await sink.MessageAsync(
                    new DtoMessage
                    {
                        MessageId = number.ToString(CultureInfo.InvariantCulture),
                        FromId = parts[1],
                        Date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(number),
                        Text = parts[3],
                    },
                    cancellationToken);
            }

            await sink.CompleteConversationAsync(ConversationOf(chat, number, authors), cancellationToken);

            var told = owner ?? (file.KnownOwner is { Id.Id: { Length: > 0 } knownId } known && authors.ContainsKey(knownId) ? known : null);
            return new ExportSummary { Owner = told, IsOwnerDerived = owner is null, Groups = 1, Messages = number, IsSingleChat = true };
        }

        private static ExportConversation ConversationOf(string chat, int messages, Dictionary<string, (string Name, int Messages)> authors) =>
            ExportConversation.Group(
                chat,
                chat,
                authors.Count,
                [.. authors.Select(author => new DtoUser { Id = author.Key, FirstName = author.Value.Name })],
                authors.ToDictionary(author => author.Key, author => author.Value.Messages, StringComparer.Ordinal),
                new ExportChatEnd(
                    messages,
                    messages.ToString(CultureInfo.InvariantCulture),
                    new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(messages)));

        protected override FileImportSummary Describe(ExportSummary summary) =>
            new() { Groups = summary.Groups, Messages = summary.Messages, IsSingleChat = summary.IsSingleChat };
    }

    private sealed class ChatProviderFactory : FileImportProviderFactory
    {
        public override string ProviderName => "Chats";

        protected override FileImportDataProvider Open(IConversationProviderCache cache) => new ChatProvider(cache);
    }
}

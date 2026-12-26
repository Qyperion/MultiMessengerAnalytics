using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

public class ExportCorpusStoreTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static ExportCorpusMeta Meta(int schemaVersion = ExportCorpusMeta.CurrentSchemaVersion) => new()
    {
        SchemaVersion = schemaVersion,
        ImportedAtUtc = new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc),
        Summary = new ExportSummary { Groups = 1, Messages = 2 },
        Chats = [new ExportCorpusChat { Kind = ConversationKind.Group, Id = "team", Token = "token" }],
    };

    private static DtoUserConversations Team() => new()
    {
        Chats = [new DtoChat { Id = "team", Title = "Team", MessagesCount = 2, LastMessageId = "2" }],
    };

    [Fact]
    public async Task ReadCorpusAsync_OfASessionThatNeverImported_IsNull()
    {
        // Act
        var corpus = await new ExportCorpusStore(new RecordingConversationProviderCache()).ReadCorpusAsync(Cancellation);

        // Assert
        corpus.Should().BeNull();
    }

    [Fact]
    public async Task ReadCorpusAsync_OfAMetaWithoutItsListOfChats_Throws()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var store = new ExportCorpusStore(cache);
        await store.CommitAsync(Meta(), Team(), corpus => corpus, Cancellation);
        cache.HidesData = key => key == ExportCorpusKeys.Conversations;

        // Act
        var read = () => store.ReadCorpusAsync(Cancellation);

        // Assert
        await read.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task ReadCorpusAsync_OfAnEmptyListOfChats_IsACorpusOfNoChats()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var store = new ExportCorpusStore(cache);
        await store.CommitAsync(Meta() with { Chats = [] }, new DtoUserConversations(), corpus => corpus, Cancellation);

        // Act
        var corpus = await store.ReadCorpusAsync(Cancellation);

        // Assert
        cache.Data[ExportCorpusKeys.Conversations].Should().BeEmpty("a list of no chats is written as no bytes");
        corpus.Should().NotBeNull();
        ExportCorpus.ConversationsOf(corpus!.Conversations).Should().BeEmpty();
    }

    [Fact]
    public async Task ReadCorpusAsync_OfAnotherSchema_IsNull_AsBefore()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        await cache.SetData(
            [(ExportCorpusKeys.Meta, ExportCorpusWriter.Serialize(Meta(ExportCorpusMeta.CurrentSchemaVersion - 1)))], Cancellation);

        // Act
        var corpus = await new ExportCorpusStore(cache).ReadCorpusAsync(Cancellation);

        // Assert
        corpus.Should().BeNull();
    }

    [Fact]
    public async Task ReadCorpusAsync_OfARowTheStoreCannotRead_Throws()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var store = new ExportCorpusStore(cache);
        await store.CommitAsync(Meta(), Team(), corpus => corpus, Cancellation);
        cache.BeforeDataRead = key => throw new IOException($"The row '{key}' cannot be read.");

        // Act
        var read = () => store.ReadCorpusAsync(Cancellation);

        // Assert
        await read.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task CommitAsync_ServesTheCorpusAsAReadOfTheStoreGivesIt()
    {
        // Arrange
        var store = new ExportCorpusStore(new RecordingConversationProviderCache());

        // Act
        var served = await store.CommitAsync(Meta(), Team(), corpus => corpus, Cancellation);

        // Assert
        served.Should().BeEquivalentTo(await store.ReadCorpusAsync(Cancellation));
    }

    [Fact]
    public async Task CommitAsync_OfACorpusThatCannotBeServed_WritesNothing()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var store = new ExportCorpusStore(cache);

        // Act — the list names a chat the meta tells no rows of.
        var commit = () => store.CommitAsync(Meta() with { Chats = [] }, Team(), corpus => new ImportedCorpus(corpus, "Lines file"), Cancellation);

        // Assert
        await commit.Should().ThrowAsync<KeyNotFoundException>();
        cache.DataWrites.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(201, 3)]
    public async Task CopyChatRowsAsync_CopiesThePagesTheChatsCountCallsFor_AndItsRoster(int messages, int pages)
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var team = await StoredTeamAsync(cache, messages);
        var store = new ExportCorpusStore(cache);

        // Act
        await store.CopyChatRowsAsync([team], store.OpenWriter("copy"), Cancellation);

        // Assert
        cache.Data.Keys.Where(key => key.StartsWith(ExportCorpusKeys.Import("copy"), StringComparison.Ordinal))
            .Should().HaveCount(pages + 1);
        for (var page = 0; page < pages; page++)
        {
            cache.Data[ExportCorpusKeys.Page("copy", ConversationKind.Group, "team", page)]
                .Should().Equal(cache.Data[ExportCorpusKeys.Page("from", ConversationKind.Group, "team", page)]);
        }

        (await store.ReadRosterAsync((team.Chat with { Token = "copy" }).Key, Cancellation)).Users.Should().ContainSingle();
    }

    [Theory]
    [InlineData(101, 1)]
    [InlineData(201, 0)]
    [InlineData(201, 1)]
    [InlineData(201, 2)]
    public async Task CopyChatRowsAsync_OfAChatWithoutAPageItsCountCallsFor_Throws(int messages, int missingPage)
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var team = await StoredTeamAsync(cache, messages);
        var missing = ExportCorpusKeys.Page("from", ConversationKind.Group, "team", missingPage);
        cache.HidesData = key => key == missing;
        var store = new ExportCorpusStore(cache);

        // Act
        var copy = () => store.CopyChatRowsAsync([team], store.OpenWriter("copy"), Cancellation);

        // Assert
        await copy.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task CopyChatRowsAsync_OfAPageRowOfNoBytes_Throws()
    {
        // Arrange — a page holds a message at least.
        var cache = new RecordingConversationProviderCache();
        var team = await StoredTeamAsync(cache, 150);
        await cache.SetData([(ExportCorpusKeys.Page("from", ConversationKind.Group, "team", 1), [])], Cancellation);
        var store = new ExportCorpusStore(cache);

        // Act
        var copy = () => store.CopyChatRowsAsync([team], store.OpenWriter("copy"), Cancellation);

        // Assert
        await copy.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task CopyChatRowsAsync_OfAChatThatDoesNotTellItsCount_Throws()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var team = await StoredTeamAsync(cache, 3);
        var store = new ExportCorpusStore(cache);

        // Act
        var copy = () => store.CopyChatRowsAsync(
            [team with { Source = ((DtoChat)team.Source) with { MessagesCount = null } }], store.OpenWriter("copy"), Cancellation);

        // Assert
        await copy.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task CopyChatRowsAsync_OfAGroupWithoutARoster_CopiesItsPages()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var team = await StoredTeamAsync(cache, 3, withRoster: false);
        var store = new ExportCorpusStore(cache);

        // Act
        await store.CopyChatRowsAsync([team], store.OpenWriter("copy"), Cancellation);

        // Assert
        cache.Data.Keys.Where(key => key.StartsWith(ExportCorpusKeys.Import("copy"), StringComparison.Ordinal))
            .Should().Equal(ExportCorpusKeys.Page("copy", ConversationKind.Group, "team", 0));
    }

    [Fact]
    public async Task CopyChatRowsAsync_OfARosterTheStoreCannotRead_Throws()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var team = await StoredTeamAsync(cache, 3);
        var roster = ExportCorpusKeys.Roster("from", "team");
        cache.BeforeDataRead = key =>
        {
            if (key == roster)
                throw new IOException($"The row '{key}' cannot be read.");
        };
        var store = new ExportCorpusStore(cache);

        // Act
        var copy = () => store.CopyChatRowsAsync([team], store.OpenWriter("copy"), Cancellation);

        // Assert
        await copy.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public void Every_OfAChatTheListDoesNotName_OrARowOfNoChat_Throws()
    {
        // Arrange
        ExportCorpusChat[] chats = [new() { Kind = ConversationKind.Group, Id = "team", Token = "from" }];
        var other = new DtoUserConversations { Chats = [new DtoChat { Id = "other", Title = "Other", MessagesCount = 1 }] };
        var both = new DtoUserConversations { Chats = [.. Team().Chats, .. other.Chats] };

        // Act
        Action ofAChatWithoutItsRow = () => ExportCorpusEntry.Every(chats, other);
        Action ofARowWithoutItsChat = () => ExportCorpusEntry.Every(chats, both);

        // Assert
        ofAChatWithoutItsRow.Should().Throw<IOException>();
        ofARowWithoutItsChat.Should().Throw<IOException>();
        ExportCorpusEntry.Every(chats, Team()).Should().ContainSingle();
    }

    // Pages of the chat "team" under the token "from", one message to a row and the roster of one member.
    private static async Task<ExportCorpusEntry> StoredTeamAsync(RecordingConversationProviderCache cache, int messages, bool withRoster = true)
    {
        var writer = new ExportCorpusStore(cache).OpenWriter("from");
        for (var start = 0; start < messages; start += ExportCorpusKeys.MessagesPerPage)
        {
            List<DtoMessage> page =
            [
                .. Enumerable.Range(start + 1, Math.Min(ExportCorpusKeys.MessagesPerPage, messages - start))
                    .Select(id => new DtoMessage { MessageId = id.ToString(CultureInfo.InvariantCulture), FromId = "1", Text = "hi" }),
            ];
            await writer.WritePageAsync(ConversationKind.Group, "team", start / ExportCorpusKeys.MessagesPerPage, page, Cancellation);
        }

        if (withRoster)
            await writer.WriteRosterAsync("team", new DtoChatRoster { Users = [new DtoUser { Id = "1", FirstName = "Olive" }] }, Cancellation);

        await writer.FlushAsync(Cancellation);
        return new ExportCorpusEntry(
            new ExportCorpusChat { Kind = ConversationKind.Group, Id = "team", Token = "from" },
            new DtoChat { Id = "team", Title = "Team", MessagesCount = messages });
    }
}

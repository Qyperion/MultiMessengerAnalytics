using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

/// <summary>Over a format whose chats interleave: each chat open on its own leaves the rows it would leave read whole.</summary>
public class ExportCorpusInterleavingTests
{
    private const string Team = "3003";
    private const string Partner = "2002";
    private const int PageSize = ExportCorpusKeys.MessagesPerPage;

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static Task<StagedExport> StageAsync(RecordingConversationProviderCache cache, Func<IExportCorpusSink, CancellationToken, Task> write) =>
        new ExportCorpusImporter(
                new ExportCorpusStore(cache),
                async (_, sink, _, cancellationToken) =>
                {
                    await write(sink, cancellationToken);
                    return new ExportSummary();
                },
                new FakeTimeProvider(new DateTimeOffset(Start)))
            .StageAsync(Stream.Null, progress: null, Cancellation);

    private static DtoMessage MessageOf(long number, string fromId = "1") => new()
    {
        MessageId = number.ToString(CultureInfo.InvariantCulture),
        FromId = fromId,
        Date = Start.AddMinutes(number),
        Text = string.Create(CultureInfo.InvariantCulture, $"message {number}"),
    };

    private static ExportConversation ConversationOf(ConversationKind kind, string id, int count, IReadOnlySet<string>? pinned = null)
    {
        var last = MessageOf(count);
        return new ExportConversation
        {
            Kind = kind,
            Id = id,
            Dialog = kind == ConversationKind.Private
                ? new DtoDialog
                {
                    Id = id,
                    Recipient = new DtoUser { Id = id, FirstName = "Pat" },
                    MessagesCount = count,
                    LastMessageId = last.MessageId,
                    LastMessageDate = last.Date,
                }
                : null,
            Chat = kind == ConversationKind.Group
                ? new DtoChat { Id = id, Title = "Team", MembersCount = 1, MessagesCount = count, LastMessageId = last.MessageId, LastMessageDate = last.Date }
                : null,
            Participants = [new DtoUser { Id = "1", FirstName = "Olive" }],
            MessagesByParticipant = new Dictionary<string, int>(StringComparer.Ordinal) { ["1"] = count },
            Patches = pinned is null
                ? ExportMessagePatches.None
                : new ExportMessagePatches(pinned, new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)),
        };
    }

    private static async Task WriteWholeAsync(IExportCorpusSink sink, ConversationKind kind, string id, int count, CancellationToken cancellationToken)
    {
        await sink.BeginConversationAsync(kind, id, cancellationToken);
        for (var number = 1; number <= count; number++)
            await sink.MessageAsync(MessageOf(number), cancellationToken);

        await sink.CompleteConversationAsync(ConversationOf(kind, id, count), cancellationToken);
    }

    /// <summary>Both chats open; the group's messages and the partner's take turns while both last.</summary>
    private static async Task<(IExportConversationSink Group, IExportConversationSink Partner)> WriteInTurnsAsync(
        IExportCorpusSink sink, int groupCount, int partnerCount, CancellationToken cancellationToken)
    {
        var group = await sink.OpenConversationAsync(ConversationKind.Group, Team, cancellationToken);
        var partner = await sink.OpenConversationAsync(ConversationKind.Private, Partner, cancellationToken);
        for (var number = 1; number <= Math.Max(groupCount, partnerCount); number++)
        {
            if (number <= groupCount)
                await group.MessageAsync(MessageOf(number), cancellationToken);

            if (number <= partnerCount)
                await partner.MessageAsync(MessageOf(number), cancellationToken);
        }

        return (group, partner);
    }

    private static List<(string Key, string Bytes)> RowsOf(RecordingConversationProviderCache cache, string token) =>
    [
        .. cache.Data
            .OrderBy(row => row.Key, StringComparer.Ordinal)
            .Select(row => (row.Key.Replace(token, "T", StringComparison.Ordinal), Convert.ToHexString(row.Value))),
    ];

    private static async Task<List<string>> PageAsync(RecordingConversationProviderCache cache, string token, ConversationKind kind, string id, int pageIndex) =>
        [.. (await new ExportCorpusStore(cache).ReadPageAsync(new(kind, id, token), pageIndex, Cancellation) ?? []).Select(message => message.MessageId)];

    [Fact]
    public async Task TwoChatsInterleaved_LeaveTheRowsStampsAndCountsOfTheSameChatsReadOneAfterTheOther()
    {
        // Arrange
        var oneAfterTheOther = new RecordingConversationProviderCache();
        var interleaved = new RecordingConversationProviderCache();
        var whole = await StageAsync(oneAfterTheOther, async (sink, cancellationToken) =>
        {
            await WriteWholeAsync(sink, ConversationKind.Group, Team, 250, cancellationToken);
            await WriteWholeAsync(sink, ConversationKind.Private, Partner, 130, cancellationToken);
        });

        // Act
        var staged = await StageAsync(interleaved, async (sink, cancellationToken) =>
        {
            var (group, partner) = await WriteInTurnsAsync(sink, 250, 130, cancellationToken);
            await group.CompleteAsync(ConversationOf(ConversationKind.Group, Team, 250), cancellationToken);
            await partner.CompleteAsync(ConversationOf(ConversationKind.Private, Partner, 130), cancellationToken);
        });

        // Assert
        RowsOf(interleaved, staged.Token).Should().Equal(RowsOf(oneAfterTheOther, whole.Token));
        staged.Chats.Select(chat => (chat.Kind, chat.Id, chat.ContentStamp))
            .Should().Equal(whole.Chats.Select(chat => (chat.Kind, chat.Id, chat.ContentStamp)));
        staged.Conversations.Should().BeEquivalentTo(whole.Conversations);
        staged.GroupAuthors.Should().BeEquivalentTo(whole.GroupAuthors);
    }

    [Fact]
    public async Task TwoChatsFillingAPageTogether_EachKeepsItsOwnPagesFromTheOldest()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var staged = await StageAsync(cache, async (sink, cancellationToken) =>
        {
            var (group, partner) = await WriteInTurnsAsync(sink, (2 * PageSize) + 1, (2 * PageSize) + 1, cancellationToken);
            await partner.CompleteAsync(ConversationOf(ConversationKind.Private, Partner, (2 * PageSize) + 1), cancellationToken);
            await group.CompleteAsync(ConversationOf(ConversationKind.Group, Team, (2 * PageSize) + 1), cancellationToken);
        });

        // Assert
        foreach (var (kind, id) in new[] { (ConversationKind.Group, Team), (ConversationKind.Private, Partner) })
        {
            List<List<string>> pages = [];
            for (var pageIndex = 0; pageIndex < 4; pageIndex++)
                pages.Add(await PageAsync(cache, staged.Token, kind, id, pageIndex));

            pages.Select(page => page.Count).Should().Equal(PageSize, PageSize, 1, 0);
            pages.Take(3).Select(page => page[0]).Should().Equal("1", "101", "201");
        }
    }

    [Fact]
    public async Task ChatsAreListedInTheOrderTheyComplete()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var staged = await StageAsync(cache, async (sink, cancellationToken) =>
        {
            var (group, partner) = await WriteInTurnsAsync(sink, 3, 2, cancellationToken);
            await partner.CompleteAsync(ConversationOf(ConversationKind.Private, Partner, 2), cancellationToken);
            await group.CompleteAsync(ConversationOf(ConversationKind.Group, Team, 3), cancellationToken);
        });

        // Assert
        staged.Chats.Select(chat => (chat.Kind, chat.Id)).Should().Equal((ConversationKind.Private, Partner), (ConversationKind.Group, Team));
    }

    [Fact]
    public async Task APinKnownAtItsChatsEnd_ReachesItsPage_ThoughAnotherChatsPagesWereWrittenBetween()
    {
        // Arrange — message 150 sits on the group's second page, written after the partner's first.
        var cache = new RecordingConversationProviderCache();

        // Act
        var staged = await StageAsync(cache, async (sink, cancellationToken) =>
        {
            var (group, partner) = await WriteInTurnsAsync(sink, 250, 250, cancellationToken);
            await group.CompleteAsync(ConversationOf(ConversationKind.Group, Team, 250, new HashSet<string>(StringComparer.Ordinal) { "150" }), cancellationToken);
            await partner.CompleteAsync(ConversationOf(ConversationKind.Private, Partner, 250), cancellationToken);
        });

        // Assert
        var store = new ExportCorpusStore(cache);
        var groupPage = await store.ReadPageAsync(new(ConversationKind.Group, Team, staged.Token), 1, Cancellation) ?? [];
        groupPage.Where(message => message.IsPinned).Select(message => message.MessageId).Should().Equal("150");
        cache.DataWrites.Count(key => key == ExportCorpusKeys.Page(staged.Token, ConversationKind.Group, Team, 1)).Should().Be(2);
        cache.DataWrites.Count(key => key.Contains(":page:private:", StringComparison.Ordinal)).Should().Be(3, "the partner's pages are written once each");
        for (var pageIndex = 0; pageIndex < 3; pageIndex++)
        {
            var partnerPage = await store.ReadPageAsync(new(ConversationKind.Private, Partner, staged.Token), pageIndex, Cancellation) ?? [];
            partnerPage.Should().NotContain(message => message.IsPinned);
        }
    }

    [Fact]
    public async Task AChatLeftOpenAtTheEndOfTheFile_FailsTheImport_AndLeavesNoRows()
    {
        // Arrange — the open chat runs past a batch, so rows of it reach the store before the end.
        var cache = new RecordingConversationProviderCache();

        // Act
        var act = () => StageAsync(cache, async (sink, cancellationToken) =>
        {
            await WriteWholeAsync(sink, ConversationKind.Private, Partner, 10, cancellationToken);
            var group = await sink.OpenConversationAsync(ConversationKind.Group, Team, cancellationToken);
            for (var number = 1; number <= (ExportCorpusWriter.RowsPerBatch + 1) * PageSize; number++)
                await group.MessageAsync(MessageOf(number), cancellationToken);
        });

        // Assert
        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage($"*'{Team}'*open*");
        cache.DataWrites.Should().Contain(key => key.Contains(":page:group:", StringComparison.Ordinal));
        cache.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task AMessageWhoseIdGoesDown_IsTurnedDown_AndLeavesNoRows()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var act = () => StageAsync(cache, async (sink, cancellationToken) =>
        {
            var partner = await sink.OpenConversationAsync(ConversationKind.Private, Partner, cancellationToken);
            await partner.MessageAsync(MessageOf(5), cancellationToken);
            await partner.MessageAsync(MessageOf(5), cancellationToken);
            await partner.MessageAsync(MessageOf(4), cancellationToken);
        });

        // Assert
        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage($"Message '4' of the Private chat '{Partner}' comes after message 5*");
        cache.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task AChatOpenedTwiceAtOnce_IsTurnedDown()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var act = () => StageAsync(cache, async (sink, cancellationToken) =>
        {
            await sink.OpenConversationAsync(ConversationKind.Group, Team, cancellationToken);
            await sink.OpenConversationAsync(ConversationKind.Group, Team, cancellationToken);
        });

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}

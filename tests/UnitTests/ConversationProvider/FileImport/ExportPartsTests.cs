using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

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

using System.Globalization;
using System.Reflection;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

/// <summary>Over a format of the tests' own whose export comes as two files: whatever a file is a part of, the shared
/// base keeps the parts apart and assembles one corpus of them.</summary>
public class ExportPartsTests
{
    private const string Team = "team";

    private static readonly DateTimeOffset Moment = new(2026, 11, 19, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static DtoInputPeer GroupPeer(string id) => new() { Id = id, PeerType = DtoInputPeerType.Chat };

    /// <summary>A message line: <c>chat;kind;id;joinKey;minute;authorId;text</c>, a key of <c>-</c> joining nothing.</summary>
    private static string Message(string chatId, string? key, int minute, string? text = null, string author = "1", char kind = 'g') =>
        string.Join(';', "chat", kind, chatId, key ?? "-", minute.ToString(CultureInfo.InvariantCulture), author, text ?? Text(chatId, minute));

    private static string Text(string chatId, int minute) => string.Create(CultureInfo.InvariantCulture, $"{chatId} {minute}");

    /// <summary>The author of a line that renames the chat: a service message, no one's.</summary>
    private const string Renamer = "-";

    private static string Rename(string chatId, string key, int minute) => Message(chatId, key, minute, author: Renamer);

    private static string RenameBy(string chatId, string key, int minute, string actorUserId, char kind = 'g') =>
        Message(chatId, key, minute, author: Renamer, kind: kind) + ActorPrefix + actorUserId;

    private static string Forward(string chatId, string key, int minute, string author, string sourceUserId, char kind = 'g') =>
        Message(chatId, key, minute, author: author, kind: kind) + ForwardPrefix + sourceUserId;

    private const string ActorPrefix = ";actor=";

    private const string ForwardPrefix = ";forward=";

    /// <summary>The author of a line of the service that is no event, such as a pin: a row without an author.</summary>
    private const string NoOne = "~";

    private static string Pin(string chatId, string key, int minute) => Message(chatId, key, minute, author: NoOne);

    private static string Member(string chatId, string userId, DtoChatParticipantRank rank = DtoChatParticipantRank.Member) =>
        string.Join(';', "member", chatId, userId, rank);

    private static IEnumerable<(string UserId, DtoChatParticipantRank Rank)> Places(DtoChatRoster roster) =>
        roster.Participants.Select(participant => (participant.UserId, participant.Rank));

    private static IEnumerable<string> Messages(string chatId, string? key, int fromMinute, int toMinute, string author = "1") =>
        Enumerable.Range(fromMinute, toMinute - fromMinute + 1).Select(minute => Message(chatId, key, minute, author: author));

    private static FileImportAuthProvider File(int part, IEnumerable<string> lines, string owner = "1") =>
        new()
        {
            Content = new MemoryStream(Encoding.UTF8.GetBytes(string.Join(
                '\n', [$"owner;{owner};{PartsProvider.NameOf(owner)}", string.Create(CultureInfo.InvariantCulture, $"part;{part}"), .. lines]))),
        };

    private static async Task<PartsProvider> OpenAsync(RecordingConversationProviderCache cache, TimeProvider? clock = null) =>
        (PartsProvider)await new PartsProviderFactory(clock).Create("session", cache, Cancellation);

    private static async Task<PartsProvider> SignedInAsync(RecordingConversationProviderCache cache, FileImportAuthProvider file, TimeProvider? clock = null)
    {
        var provider = await OpenAsync(cache, clock);
        (await provider.GetNextAuthProvider(file, Cancellation)).Should().BeOfType<FileImportedAuthProvider>();
        return provider;
    }

    private static async Task<FileImportReviewAuthProvider> ReviewAsync(PartsProvider provider, FileImportAuthProvider file) =>
        (await provider.GetNextAuthProvider(file, Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;

    private static async Task<FileImportedAuthProvider> UpdateAsync(PartsProvider provider, FileImportAuthProvider file) =>
        (await provider.GetNextAuthProvider(await ReviewAsync(provider, file) with { Apply = true }, Cancellation))
            .Should().BeOfType<FileImportedAuthProvider>().Subject;

    private static async Task<List<(string Id, int? Count)>> ChatsAsync(IDataProvider provider) =>
        [.. (await provider.GetUserConversations(Cancellation)).Chats.Select(chat => (chat.Id, chat.MessagesCount))];

    /// <summary>Oldest first, paged as the app pages a chat.</summary>
    private static async Task<List<string>> TextsAsync(IDataProvider provider, string chatId)
    {
        var texts = new List<string>();
        for (var offset = 0; ; offset += ProviderLimits.MessagePageSize)
        {
            var page = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = GroupPeer(chatId), Offset = offset }, Cancellation);
            if (page.Count == 0)
                break;

            texts.AddRange(page.Select(message => message.Text ?? string.Empty));
        }

        texts.Reverse();
        return texts;
    }

    private static IEnumerable<string> Names(IEnumerable<ChangedConversation> conversations) => conversations.Select(conversation => conversation.Name);

    private static Task<ExportCorpusMeta?> MetaAsync(RecordingConversationProviderCache cache) => new ExportCorpusStore(cache).ReadMetaAsync(Cancellation);

    [Fact]
    public async Task JoinAsync_OfAnExportOfTwoPartsWithAPageGone_StopsBeforeTheCommit_AndJoinsBothPartsOnceItIsBack()
    {
        // Arrange — the first part holds the first messages of a chat the second goes on with, a chat of its own of two
        // pages, and a group of renames alone, with no roster.
        var earlier = new RecordingConversationProviderCache();
        await SignedInAsync(earlier, File(1, Messages("old", null, 1, 2)));
        var rows = earlier.Data.ToDictionary();
        var joining = new RecordingConversationProviderCache();
        var signingIn = await SignedInAsync(joining, File(1, [.. Messages("team1", Team, 1, 150), .. Messages("lone", null, 1, 150), Rename("notes", "notes", 1), Rename("notes", "notes", 2)]));
        await UpdateAsync(signingIn, File(2, Messages("team2", Team, 151, 260)));
        var texts = await TextsAsync(signingIn, "team1");
        var loneTexts = await TextsAsync(signingIn, "lone");
        joining.HidesData = key => key.EndsWith(":page:group:lone:1", StringComparison.Ordinal);
        var factory = new PartsProviderFactory(clock: null);

        // Act
        var broken = await Record.ExceptionAsync(() => factory.JoinAsync(joining, earlier, TimeZoneInfo.Utc, Cancellation));
        var rowsAfterTheBrokenJoin = earlier.Data.ToDictionary();
        joining.HidesData = null;
        await factory.JoinAsync(joining, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        broken.Should().BeOfType<IOException>();
        rowsAfterTheBrokenJoin.Should().BeEquivalentTo(rows);
        texts.Should().HaveCount(260);
        var joined = await OpenAsync(earlier);
        (await TextsAsync(joined, "team1")).Should().Equal(texts);
        loneTexts.Should().HaveCount(150);
        (await TextsAsync(joined, "lone")).Should().Equal(loneTexts);
        (await ChatsAsync(joined)).Should().BeEquivalentTo([("team1", 260), ("lone", 150), ("notes", (int?)2)]);
        (await MetaAsync(earlier))!.Parts!.Select(part => part.Number).Should().Equal(1, 2);
    }

    [Fact]
    public async Task APartAfterTheOther_JoinsTheChatsOfOneKey_UnderTheEarlierPartsId()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [.. Messages("team1", Team, 1, 3), Message("old", null, 2)]));

        // Act
        var review = await ReviewAsync(provider, File(2, [.. Messages("team2", Team, 4, 5), Message("fresh", null, 6)]));
        var imported = await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        Names(review.Changes.Updated).Should().Equal("team1");
        Names(review.Changes.Added).Should().Equal("fresh");
        review.Changes.Removed.Should().BeEmpty();
        review.Summary.Should().BeEquivalentTo(new { Groups = 3, Messages = 7L, Parts = new[] { 1, 2 }, JoinedChats = 1 });
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Should().BeEquivalentTo(review.Summary);
        (await ChatsAsync(provider)).Should().Equal(("team1", 5), ("old", 1), ("fresh", 1));
        (await TextsAsync(provider, "team1")).Should().Equal("team1 1", "team1 2", "team1 3", "team2 4", "team2 5");
        (await provider.GetLastMessageContainer(GroupPeer("team1"), Cancellation)).Messages.Should().ContainSingle().Which.Text.Should().Be("team2 5");
    }

    [Fact]
    public async Task TheEarlierPartAfterTheLater_GivesTheSameCorpus_AndMovesTheJoinedChatToItsId()
    {
        // Arrange
        var inOrder = new RecordingConversationProviderCache();
        var first = await SignedInAsync(inOrder, File(1, [.. Messages("team1", Team, 1, 3), Message("old", null, 2)]));
        await UpdateAsync(first, File(2, [.. Messages("team2", Team, 4, 5), Message("fresh", null, 6)]));
        var reversed = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(reversed, File(2, [.. Messages("team2", Team, 4, 5), Message("fresh", null, 6)]));

        // Act
        var review = await ReviewAsync(provider, File(1, [.. Messages("team1", Team, 1, 3), Message("old", null, 2)]));
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        Names(review.Changes.Removed).Should().Equal("team2");
        Names(review.Changes.Added).Should().Equal("team1", "old");
        (await ChatsAsync(provider)).Should().Equal(await ChatsAsync(first));
        (await TextsAsync(provider, "team1")).Should().Equal(await TextsAsync(first, "team1"));
        (await TextsAsync(provider, "team2")).Should().BeEmpty();
    }

    [Fact]
    public async Task ANewFileOfOnePart_ReplacesThatPartWhole_AndKeepsTheOther()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [.. Messages("team1", Team, 1, 3), Message("old", null, 2)]));
        await UpdateAsync(provider, File(2, [.. Messages("team2", Team, 4, 5), Message("fresh", null, 6)]));
        var partTwoRows = (await MetaAsync(cache))!.Parts![1].Chats.Select(chat => chat.Token).Distinct().ToList();

        // Act
        var review = await ReviewAsync(provider, File(1, [.. Messages("team1", Team, 1, 2)]));
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        Names(review.Changes.Updated).Should().Equal("team1");
        Names(review.Changes.Removed).Should().Equal("old");
        review.Changes.Unchanged.Should().Be(1, "the chat of the other part is the same");
        (await ChatsAsync(provider)).Should().Equal(("team1", 4), ("fresh", 1));
        (await TextsAsync(provider, "team1")).Should().Equal("team1 1", "team1 2", "team2 4", "team2 5");
        (await MetaAsync(cache))!.Parts!.Select(part => part.Number).Should().Equal(1, 2);
        partTwoRows.Should().ContainSingle().And.OnlyContain(token => cache.Data.Keys.Any(key => key.Contains(token!, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AKeyFoundOnceInEachPart_JoinsTheTwo_AndAKeyFoundTwiceOrNotAtAll_JoinsNothing()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [Message("twin1", "twin", 1), Message("twin2", "twin", 2), Message("pair1", "pair", 3)]));

        // Act
        var imported = await UpdateAsync(provider, File(2, [Message("twin3", "twin", 4), Message("pair2", "pair", 5), Message("lone", "lone", 6)]));

        // Assert
        (await ChatsAsync(provider)).Should().Equal(("twin1", 1), ("twin2", 1), ("pair1", 2), ("twin3", 1), ("lone", 1));
        imported.Summary.JoinedChats.Should().Be(1);
        var meta = await MetaAsync(cache);
        meta!.Summary.Should().BeEquivalentTo(new { JoinedChats = 1, SeamDuplicates = 0 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task MessagesOfALaterPartUpToTheEarlierPartsLast_AreLeftOutAsRepeats_AndCounted()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, Messages("team1", Team, 1, 5)));

        // Act
        await UpdateAsync(provider, File(2, Messages("team2", Team, 4, 7)));

        // Assert
        (await TextsAsync(provider, "team1")).Should().Equal("team1 1", "team1 2", "team1 3", "team1 4", "team1 5", "team2 6", "team2 7");
        (await MetaAsync(cache))!.Summary.Should().BeEquivalentTo(new { SeamDuplicates = 2, Messages = 7L }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ServiceMessagesOfJoinedParts_AreNoMessagesOfTheSummary_ARepeatedOneLeftOutOnce()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [.. Messages("team1", Team, 1, 3), Rename("team1", Team, 4), Message("team1", Team, 5)]));

        // Act
        var imported = await UpdateAsync(provider, File(2, [Rename("team2", Team, 4), Message("team2", Team, 5), Message("team2", Team, 6), Rename("team2", Team, 7)]));

        // Assert
        (await ChatsAsync(provider)).Should().Equal(("team1", 7));
        (await provider.GetUserConversations(Cancellation)).Chats.Single().PeopleMessagesCount.Should().Be(5);
        imported.Summary.Messages.Should().Be(5);
        imported.Summary.MemberEvents.Should().Be(2);
        (await MetaAsync(cache))!.Summary.Should().BeEquivalentTo(new { SeamDuplicates = 2, Messages = 5L }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task RowsWithoutAnAuthorOfJoinedParts_AreNoMessages_ButNoGroupEvents_ARepeatedOneLeftOutOnce()
    {
        // Arrange — the rename and the pin of minute 4 come in both parts.
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [.. Messages("team1", Team, 1, 2), Pin("team1", Team, 3), Rename("team1", Team, 4), Pin("team1", Team, 5)]));

        // Act
        var imported = await UpdateAsync(provider, File(2, [Rename("team2", Team, 4), Pin("team2", Team, 5), Message("team2", Team, 6), Pin("team2", Team, 7)]));

        // Assert
        var chat = (await provider.GetUserConversations(Cancellation)).Chats.Single();
        (chat.MessagesCount, chat.ServiceMessagesCount, chat.MemberEventsCount, chat.PeopleMessagesCount).Should().Be((7, 4, 1, 3));
        imported.Summary.Messages.Should().Be(3);
        imported.Summary.MemberEvents.Should().Be(1);
    }

    [Fact]
    public async Task AFileWhoseHalvesDidNotChange_LeavesTheJoinedChatUnchanged_WithItsStampAndRows()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [.. Messages("team1", Team, 1, 3), Message("old", null, 2)]));
        await UpdateAsync(provider, File(2, Messages("team2", Team, 4, 5)));
        var joinedBefore = (await MetaAsync(cache))!.Chats![0];
        var writesBefore = cache.DataWrites.Count;

        // Act
        var review = await ReviewAsync(provider, File(2, Messages("team2", Team, 4, 5)));
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        review.Changes.Should().BeEquivalentTo(new { Updated = Array.Empty<object>(), Added = Array.Empty<object>(), Removed = Array.Empty<object>(), Unchanged = 2 });
        (await MetaAsync(cache))!.Chats![0].Should().Be(joinedBefore);
        cache.DataWrites.Skip(writesBefore).Should().NotContain(key => key.Contains(":page:group:team1:", StringComparison.Ordinal));
        (await TextsAsync(provider, "team1")).Should().HaveCount(5);
    }

    [Fact]
    public async Task APartThatNoLongerHoldsTheChat_LeavesTheOtherPartsHalfAsAChatOfItsOwn()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, Messages("team1", Team, 1, 3)));
        await UpdateAsync(provider, File(2, [.. Messages("team2", Team, 4, 5), Message("fresh", null, 6)]));

        // Act
        var review = await ReviewAsync(provider, File(2, [Message("fresh", null, 6)]));
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        Names(review.Changes.Updated).Should().Equal("team1");
        (await ChatsAsync(provider)).Should().Equal(("team1", 3), ("fresh", 1));
        (await TextsAsync(provider, "team1")).Should().Equal("team1 1", "team1 2", "team1 3");
        (await MetaAsync(cache))!.Summary.JoinedChats.Should().Be(0);
    }

    [Fact]
    public async Task AJoinedGroup_ListsTheMembersOfBothParts()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [Message("team1", Team, 1), Message("team1", Team, 2, author: "2")]));

        // Act
        await UpdateAsync(provider, File(2, [Message("team2", Team, 3, author: "3"), Message("team2", Team, 4, author: "2")]));

        // Assert
        var roster = await provider.GetChatRoster("team1", Cancellation);
        roster.Users.Select(user => user.Id.Id).Should().Equal("1", "2", "3");
        (await provider.GetUserConversations(Cancellation)).Chats.Single().MembersCount.Should().Be(3);
    }

    [Fact]
    public async Task AJoinedGroup_KeepsThePlacesTheRostersOfItsPartsTell_TheEarlierPartsFirst()
    {
        // Arrange — the third member is silent; the later part makes the partner an admin.
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [Message("team1", Team, 1), Member("team1", "1", DtoChatParticipantRank.Creator), Member("team1", "2")]));

        // Act
        await UpdateAsync(provider, File(2, [Message("team2", Team, 2), Member("team2", "2", DtoChatParticipantRank.Admin), Member("team2", "3")]));

        // Assert
        var roster = await provider.GetChatRoster("team1", Cancellation);
        roster.Users.Select(user => user.Id.Id).Should().Equal("1", "2", "3");
        Places(roster).Should().Equal(("1", DtoChatParticipantRank.Creator), ("2", DtoChatParticipantRank.Member), ("3", DtoChatParticipantRank.Member));
    }

    [Fact]
    public async Task AJoinedPrivateChat_IsTheEarlierPartsDialog_CountedAnew()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [Message("pat1", "Pat", 1, kind: 'p'), Message("pat1", "Pat", 2, kind: 'p')]));

        // Act
        await UpdateAsync(provider, File(2, [Message("pat2", "Pat", 3, kind: 'p')]));

        // Assert
        var dialog = (await provider.GetUserConversations(Cancellation)).Dialogs.Should().ContainSingle().Subject;
        dialog.Should().BeEquivalentTo(
            new { Id = new { Id = "pat1" }, MessagesCount = 3, LastMessageId = "3000", LastMessageDate = PartsProvider.DateOf(3) },
            options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task AJoinedPrivateChat_NamesThePartnerOfEveryPartByTheEarlierPartsId()
    {
        // Arrange — each part's partner takes the id of the part's own chat.
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [Message("pat1", "Pat", 1, author: "pat1", kind: 'p'), Message("pat1", "Pat", 2, kind: 'p')]));

        // Act
        await UpdateAsync(provider, File(2, [Message("pat2", "Pat", 3, author: "pat2", kind: 'p'), Message("pat2", "Pat", 4, kind: 'p')]));

        // Assert
        var messages = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = "pat1", PeerType = DtoInputPeerType.User } }, Cancellation);
        messages.Select(message => message.FromId).Should().Equal("1", "pat1", "1", "pat1");
    }

    [Fact]
    public async Task AJoinedPrivateChat_NamesThePartnerOfALaterPart_InItsEventsAndForwardsToo()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, [Message("pat1", "Pat", 1, author: "pat1", kind: 'p')]));

        // Act — the later part's partner renames the chat, and the owner forwards one of the partner's messages.
        await UpdateAsync(provider, File(2,
        [
            RenameBy("pat2", "Pat", 2, actorUserId: "pat2", kind: 'p'),
            Forward("pat2", "Pat", 3, author: "1", sourceUserId: "pat2", kind: 'p'),
        ]));

        // Assert
        var messages = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = "pat1", PeerType = DtoInputPeerType.User } }, Cancellation);
        messages.Select(message => message.ServiceAction?.ActorUserId).Should().Equal(null, "pat1", null);
        messages.Select(message => message.ForwardInfo?.SourceUserId).Should().Equal("pat1", null, null);
    }

    [Fact]
    public async Task AJoinedChat_IsPagedThroughTheSeam()
    {
        // Arrange — the earlier half ends mid-page and the later one repeats its last eleven messages.
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, Messages("team1", Team, 1, 150)));

        // Act
        await UpdateAsync(provider, File(2, Messages("team2", Team, 140, 269)));

        // Assert
        (await provider.GetMessagesCount(GroupPeer("team1"), Cancellation)).Should().Be(269);
        var texts = await TextsAsync(provider, "team1");
        texts.Should().Equal([.. Enumerable.Range(1, 150).Select(minute => Text("team1", minute)), .. Enumerable.Range(151, 119).Select(minute => Text("team2", minute))]);
        var beforeSeam = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = GroupPeer("team1"), LastMessageId = "152000" }, Cancellation);
        beforeSeam.Select(message => message.Text).Take(3).Should().Equal("team2 152", "team2 151", "team1 150");
        cache.Data.Keys.Count(key => key.Contains(":page:group:team1:", StringComparison.Ordinal)).Should().Be(2 + 3, "two pages of the part, three of the joined chat");
    }

    [Fact]
    public async Task AFileOfAnotherAccount_IsRejected_AndLeavesTheCorpusAsItWas()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(cache, File(1, Messages("team1", Team, 1, 3)));
        var rowsBefore = cache.Data.Keys.ToList();

        // Act
        var act = () => provider.GetNextAuthProvider(File(2, Messages("team2", Team, 4, 5), owner: "2"), Cancellation);

        // Assert
        (await act.Should().ThrowAsync<FileImportRejectedException>()).Which.Reason.Should().Be(FileImportRejection.AnotherAccount);
        cache.Data.Keys.Should().Equal(rowsBefore);
    }

    [Fact]
    public async Task OpenAsync_DropsThePartOfAnImportAbandonedLongAgo_AndKeepsBothPartsAndTheJoinedChat()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var clock = new FakeTimeProvider(Moment);
        var provider = await SignedInAsync(cache, File(1, Messages("team1", Team, 1, 3)), clock);
        await UpdateAsync(provider, File(2, Messages("team2", Team, 4, 5)));
        var committed = cache.Data.Keys.ToList();
        await ReviewAsync(provider, File(2, Messages("team2", Team, 4, 6)));
        var abandoned = cache.Data.Keys.Except(committed).ToList();
        clock.Advance(ExportCorpusInUse.AbandonedImportAge + TimeSpan.FromMinutes(1));

        // Act
        var reopened = await OpenAsync(cache, clock);

        // Assert
        abandoned.Should().NotBeEmpty();
        cache.Data.Keys.Should().NotContain(abandoned).And.Contain(committed);
        (await TextsAsync(reopened, "team1")).Should().HaveCount(5);
    }

    [Fact]
    public async Task JoinAsync_OfASessionWithOnePart_ReplacesThatPart_AndKeepsTheEarlierSessionsOther()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        var provider = await SignedInAsync(earlier, File(1, [.. Messages("team1", Team, 1, 3), Message("old", null, 2)]));
        await UpdateAsync(provider, File(2, Messages("team2", Team, 4, 5)));
        var joining = new RecordingConversationProviderCache();
        await SignedInAsync(joining, File(2, [.. Messages("team2", Team, 4, 6), Message("fresh", null, 7)]));

        // Act
        var changes = (await new PartsProviderFactory(clock: null).JoinAsync(joining, earlier, TimeZoneInfo.Utc, Cancellation)).Changes;

        // Assert
        Names(changes.Updated).Should().Equal("team1");
        Names(changes.Added).Should().Equal("fresh");
        var reopened = await OpenAsync(earlier);
        (await ChatsAsync(reopened)).Should().Equal(("team1", 6), ("old", 1), ("fresh", 1));
        (await MetaAsync(earlier))!.Parts!.Select(part => part.Number).Should().Equal(1, 2);
    }

    [Fact]
    public async Task JoinAsync_CarriesTheMembersAGroupListsAsTheyAre()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        await SignedInAsync(earlier, File(1, Messages("team1", Team, 1, 2)));
        var joining = new RecordingConversationProviderCache();
        var signingIn = await SignedInAsync(joining, File(1, [.. Messages("team1", Team, 1, 3), Member("team1", "1", DtoChatParticipantRank.Admin), Member("team1", "3")]));
        var listed = await signingIn.GetChatRoster("team1", Cancellation);

        // Act
        await new PartsProviderFactory(clock: null).JoinAsync(joining, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        var roster = await (await OpenAsync(earlier)).GetChatRoster("team1", Cancellation);
        roster.Should().BeEquivalentTo(listed);
        Places(roster).Should().Equal(("1", DtoChatParticipantRank.Admin), ("3", DtoChatParticipantRank.Member));
    }

    [Fact]
    public async Task JoinAsync_OfASessionWithTwoParts_ReplacesBoth_AsIfEachFileCameAnew()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        await SignedInAsync(earlier, File(1, [.. Messages("team1", Team, 1, 3), Message("old", null, 2)]));
        var joining = new RecordingConversationProviderCache();
        var signingIn = await SignedInAsync(joining, File(2, Messages("team2", Team, 4, 5)));
        await UpdateAsync(signingIn, File(1, Messages("team1", Team, 1, 2)));

        // Act
        var changes = (await new PartsProviderFactory(clock: null).JoinAsync(joining, earlier, TimeZoneInfo.Utc, Cancellation)).Changes;

        // Assert
        Names(changes.Updated).Should().Equal("team1");
        Names(changes.Removed).Should().Equal("old");
        var reopened = await OpenAsync(earlier);
        (await ChatsAsync(reopened)).Should().Equal(("team1", 4));
        (await TextsAsync(reopened, "team1")).Should().Equal("team1 1", "team1 2", "team2 4", "team2 5");
        List<string> tokens = [.. (await MetaAsync(earlier))!.ReferencedChats.Select(chat => chat.Token).OfType<string>()];
        earlier.Data.Keys.Where(key => key.StartsWith("import:", StringComparison.Ordinal))
            .Should().OnlyContain(key => tokens.Exists(token => key.Contains(token, StringComparison.Ordinal)));
    }

    [Fact]
    public void PassedOverOfOneChat_AddsUpWhatTheFilesPassedOver_AndCountsTheChatOnce()
    {
        // Arrange
        var first = new ExportSummary { ServiceLines = 3, TruncatedChats = 1, GuessedDateOrderChats = 1, GroupsWithUnreadMemberEvents = 1, UnknownMessageTypes = ["a"] };
        var second = new ExportSummary { ServiceLines = 4, TruncatedChats = 1, UnmatchedReplyChats = 1, GroupsWithUnreadMemberEvents = 1, UnknownMessageTypes = ["b"] };

        // Act
        var sum = ExportSummary.PassedOverOfOneChat([first, second]);

        // Assert
        sum.Should().BeEquivalentTo(new ExportSummary
        {
            ServiceLines = 7,
            TruncatedChats = 1,
            GuessedDateOrderChats = 1,
            UnmatchedReplyChats = 1,
            GroupsWithUnreadMemberEvents = 1,
            UnknownMessageTypes = ["a", "b"],
        });
    }

    [Fact]
    public void PassedOverOf_AddsUpEveryCounterAndListOfWhatThePartsPassedOver()
    {
        // Arrange — every count of the summary but those of what the corpus holds and how its parts were joined.
        string[] notPassedOver =
        [
            nameof(ExportSummary.PrivateChats), nameof(ExportSummary.BotChats), nameof(ExportSummary.Groups), nameof(ExportSummary.Channels),
            nameof(ExportSummary.Messages), nameof(ExportSummary.MemberEvents), nameof(ExportSummary.Part), nameof(ExportSummary.SeamDuplicates),
            nameof(ExportSummary.JoinedChats), nameof(ExportSummary.Parts),
        ];
        var properties = typeof(ExportSummary).GetProperties()
            .Where(property => property.GetCustomAttribute<ProtoBuf.ProtoMemberAttribute>() is not null && !notPassedOver.Contains(property.Name))
            .ToList();
        var counters = properties.Where(property => property.PropertyType == typeof(int) || property.PropertyType == typeof(long)).ToList();
        var lists = properties.Where(property => property.PropertyType == typeof(IReadOnlyList<string>)).ToList();
        ExportSummary SummaryOf(string listItem)
        {
            var summary = new ExportSummary();
            counters.ForEach(property => property.SetValue(summary, Convert.ChangeType(1, property.PropertyType, CultureInfo.InvariantCulture)));
            lists.ForEach(property => property.SetValue(summary, new List<string> { listItem }));
            return summary;
        }

        // Act
        var sum = ExportSummary.PassedOverOf([SummaryOf("a"), SummaryOf("b")]);

        // Assert
        counters.Should().NotBeEmpty();
        counters.Should().OnlyContain(property => Convert.ToInt64(property.GetValue(sum), CultureInfo.InvariantCulture) == 2);
        lists.Should().NotBeEmpty();
        lists.Should().OnlyContain(property => ((IReadOnlyList<string>)property.GetValue(sum)!).SequenceEqual(new[] { "a", "b" }));
    }

    /// <summary>A file of lines: <c>owner;id;name</c>, <c>part;number</c>, <c>member;chatId;userId;rank</c> of a group that
    /// lists its members, then the messages of each chat together, oldest first; <c>g</c> chats are groups, <c>p</c> chats
    /// are with one person.</summary>
    private sealed class PartsProvider(IConversationProviderCache cache, TimeProvider? clock) : FileImportDataProvider(cache, clock)
    {
        private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
        {
            ["1"] = "Olive Owner",
            ["2"] = "Pat Partner",
            ["3"] = "Sam Third",
            ["pat1"] = "Pat Partner",
            ["pat2"] = "Pat Partner",
        };

        public override ProviderProfile Profile { get; } =
            new("A parts file", ProviderCapabilities.None, ProviderData.None, ProviderMediaTypes.Attachments, ConversationKinds.Private | ConversationKinds.Groups);

        protected override string OwnerlessName => "Parts file";

        public static string NameOf(string userId) => Names[userId];

        public static DateTime DateOf(int minute) => Start.AddMinutes(minute);

        protected override async Task<ExportSummary> ReadAsync(
            Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
        {
            var lines = (await FileImports.LinesOfAsync(stream, cancellationToken)).Select(line => line.Split(';')).ToList();
            var ownerLine = lines.Single(parts => parts[0] == "owner");
            var part = int.Parse(lines.Single(parts => parts[0] == "part")[1], CultureInfo.InvariantCulture);

            var members = lines.Where(parts => parts[0] == "member").ToLookup(parts => parts[1], StringComparer.Ordinal);

            var summary = new ExportSummary { Owner = new DtoUser { Id = ownerLine[1], FirstName = ownerLine[2] }, Part = part };
            foreach (var chat in lines.Where(parts => parts[0] == "chat").GroupBy(parts => parts[2], StringComparer.Ordinal))
            {
                var isGroup = chat.First()[1] == "g";
                var count = await ReadChatAsync(chat, isGroup, [.. members[chat.Key]], sink, cancellationToken);
                summary = summary with
                {
                    Groups = summary.Groups + (isGroup ? 1 : 0),
                    PrivateChats = summary.PrivateChats + (isGroup ? 0 : 1),
                    Messages = summary.Messages + count,
                };
            }

            return summary;
        }

        // A message's id is its minute times a thousand, so ids grow with time across the parts.
        private static async Task<int> ReadChatAsync(
            IGrouping<string, string[]> chat, bool isGroup, List<string[]> members, IExportCorpusSink sink, CancellationToken cancellationToken)
        {
            var kind = isGroup ? ConversationKind.Group : ConversationKind.Private;
            await sink.BeginConversationAsync(kind, chat.Key, cancellationToken);

            var authors = new Dictionary<string, int>(StringComparer.Ordinal);
            DtoMessage? last = null;
            foreach (var parts in chat)
            {
                last = MessageOf(parts);
                await sink.MessageAsync(last, cancellationToken);
                if (last.FromId.Length > 0)
                    authors[parts[5]] = authors.GetValueOrDefault(parts[5]) + 1;
            }

            var count = chat.Count();
            var end = new ExportChatEnd(count, last?.MessageId, last?.Date);
            List<DtoUser> participants = [.. authors.Keys.Select(id => new DtoUser { Id = id, FirstName = Names[id] })];
            var conversation = isGroup
                ? ExportConversation.Group(chat.Key, chat.Key, authors.Count, participants, authors, end)
                : ExportConversation.Private(chat.Key, new DtoUser { Id = chat.Key, FirstName = chat.Key }, participants, authors, end);
            await sink.CompleteConversationAsync(
                conversation with { JoinKey = chat.First()[3] is "-" ? null : chat.First()[3], Roster = RosterOf(members) },
                cancellationToken);
            return count;
        }

        private static DtoMessage MessageOf(string[] parts)
        {
            var minute = int.Parse(parts[4], CultureInfo.InvariantCulture);
            var isRename = parts[5] == Renamer;
            var isNoOnes = isRename || parts[5] == NoOne;
            var extra = parts.Length > 7 ? ";" + parts[7] : string.Empty;
            return new DtoMessage
            {
                MessageId = (minute * 1000L).ToString(CultureInfo.InvariantCulture),
                FromId = isNoOnes ? string.Empty : parts[5],
                Date = DateOf(minute),
                Text = isNoOnes ? null : parts[6],
                ServiceAction = isRename
                    ? new DtoServiceAction { Type = DtoMembershipEventType.TitleChanged, NewTitle = parts[6], ActorUserId = ValueOf(extra, ActorPrefix) }
                    : null,
                ForwardInfo = ValueOf(extra, ForwardPrefix) is { Length: > 0 } source ? new DtoForwardInfo { SourceUserId = source } : null,
            };
        }

        private static string ValueOf(string extra, string prefix) =>
            extra.StartsWith(prefix, StringComparison.Ordinal) ? extra[prefix.Length..] : string.Empty;

        private static DtoChatRoster? RosterOf(List<string[]> members) =>
            members.Count == 0
                ? null
                : new DtoChatRoster
                {
                    Users = [.. members.Select(parts => new DtoUser { Id = parts[2], FirstName = Names[parts[2]] })],
                    Participants = [.. members.Select(parts => new DtoChatParticipant { UserId = parts[2], Rank = Enum.Parse<DtoChatParticipantRank>(parts[3]) })],
                };

        protected override FileImportSummary Describe(ExportSummary summary) =>
            new() { PrivateChats = summary.PrivateChats, Groups = summary.Groups, Messages = summary.Messages, LatestMessageDate = summary.LatestMessageDate };
    }

    private sealed class PartsProviderFactory(TimeProvider? clock) : FileImportProviderFactory
    {
        public override string ProviderName => "Parts";

        protected override FileImportDataProvider Open(IConversationProviderCache cache) => new PartsProvider(cache, clock);
    }
}

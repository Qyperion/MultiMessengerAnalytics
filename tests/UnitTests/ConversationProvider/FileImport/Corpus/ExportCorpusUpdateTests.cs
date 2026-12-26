using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

public class ExportCorpusUpdateTests
{
    private const long GroupId = 3003;
    private const long FriendId = 5005;

    private static readonly DateTimeOffset ImportMoment = new(2026, 11, 16, 12, 30, 0, TimeSpan.Zero);

    private static string PartnerChat(int messages) =>
        TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(messages));

    private static string FriendChat(int messages) =>
        TelegramExportJson.Chat("personal_chat", FriendId, "Fay Friend", TelegramExportJson.Messages(messages));

    private static string Group(int messages) => TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Messages(messages));

    private static Task<StagedExport> StageAsync(RecordingConversationProviderCache cache, string json) =>
        new ExportCorpusImporter(new ExportCorpusStore(cache), TelegramExportReader.ReadAsync, new FakeTimeProvider(ImportMoment))
            .StageAsync(TelegramExportJson.Stream(json), progress: null, TestContext.Current.CancellationToken);

    private static async Task<(ExportCorpusMeta Meta, ConversationChanges Changes)> ApplyAsync(RecordingConversationProviderCache cache, string json)
    {
        var staged = await StageAsync(cache, json);
        var store = new ExportCorpusStore(cache);
        var owner = staged.Summary.Owner ?? (await store.ReadMetaAsync(TestContext.Current.CancellationToken))?.Owner;
        var (corpus, changes) = await ExportCorpusUpdate.ApplyAsync(
            store, isCorpusExpected: false, [staged], owner, ExportOwnerSource.Files, ImportMoment.UtcDateTime, TestContext.Current.CancellationToken);
        return (corpus.Meta, changes);
    }

    private static async Task<List<(ConversationKind Kind, string Id, int? Count)>> ConversationsAsync(RecordingConversationProviderCache cache)
    {
        var conversations = await new ExportCorpusStore(cache).ReadConversationsAsync(TestContext.Current.CancellationToken);
        return [.. ExportCorpus.ConversationsOf(conversations!).Select(item => (item.Kind, item.Id, item.Source.MessagesCount))];
    }

    private static IEnumerable<string> ChatNames(IEnumerable<ChangedConversation> conversations) =>
        conversations.Select(conversation => conversation.Name);

    [Fact]
    public async Task AnAccountsExport_ReplacesTheCorpusWhole_AndTellsWhatItUpdatedAddedAndRemoved()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var (first, _) = await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(3) + "," + Group(3)));

        // Act
        var (meta, changes) = await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(5) + "," + FriendChat(2)));

        // Assert
        (await ConversationsAsync(cache)).Should().Equal((ConversationKind.Private, "2002", 5), (ConversationKind.Private, "5005", 2));
        ChatNames(changes.Updated).Should().Equal("Pat Partner");
        ChatNames(changes.Added).Should().Equal("Fay Friend");
        changes.Removed.Should().ContainSingle().Which.Should().Be(new ChangedConversation(ConversationKind.Group, "3003", "Team"));
        changes.Unchanged.Should().Be(0);
        changes.DataEndsAtUtc.Should().Be(DateTime.UnixEpoch.AddSeconds(1_700_000_005));

        var oldToken = first.Chats![0].Token!;
        cache.Data.Keys.Should().NotContain(key => key.Contains(oldToken, StringComparison.Ordinal));
        meta.Summary.Should().BeEquivalentTo(new { PrivateChats = 2, Groups = 0, Messages = 7L }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task OneChatsExport_OlderThanTheChatsKept_EndsTheDataAtTheKeptChatsLatestMessage_InUtc()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(5)));

        // Act
        var (meta, changes) = await ApplyAsync(cache, Group(2));

        // Assert
        changes.DataEndsAtUtc.Should().Be(DateTime.UnixEpoch.AddSeconds(1_700_000_005));
        changes.DataEndsAtUtc!.Value.Kind.Should().Be(DateTimeKind.Utc);
        meta.Summary.LatestMessageDate!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task AnAccountsExport_OfChatsThatDidNotChange_KeepsTheirStamps()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var (first, _) = await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(3) + "," + Group(3)));

        // Act
        var (meta, changes) = await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(3) + "," + Group(4)));

        // Assert
        changes.Unchanged.Should().Be(1);
        ChatNames(changes.Updated).Should().Equal("Team");
        meta.Chats![0].ContentStamp.Should().Be(first.Chats![0].ContentStamp);
        meta.Chats[1].ContentStamp.Should().NotBe(first.Chats[1].ContentStamp);
    }

    [Fact]
    public async Task OneChatsExport_AddsTheChat_AndLeavesTheOthersAndTheirRows()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var (first, _) = await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(3)));
        var partnerRows = cache.Data.Keys.Where(key => key.Contains(":page:private:2002:", StringComparison.Ordinal)).ToList();

        // Act
        var (meta, changes) = await ApplyAsync(cache, Group(4));

        // Assert
        (await ConversationsAsync(cache)).Should().Equal((ConversationKind.Private, "2002", 3), (ConversationKind.Group, "3003", 4));
        ChatNames(changes.Added).Should().Equal("Team");
        changes.Updated.Should().BeEmpty();
        changes.Removed.Should().BeEmpty();
        cache.Data.Keys.Should().Contain(partnerRows);
        meta.Chats![0].Should().Be(first.Chats![0]);
        meta.Owner!.Id.Id.Should().Be("1001");
        meta.Summary.Should().BeEquivalentTo(
            new { PrivateChats = 1, Groups = 1, Messages = 7L, IsSingleChat = true, LatestMessageDate = DateTime.UnixEpoch.AddSeconds(1_700_000_004) },
            options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task MemberEventsOfTheChatsKept_AreCountedApartFromTheirMessages_InAnAccountsExportAndAChatsOwn()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var renamedTeam = TelegramExportJson.Chat("private_group", GroupId, "Team",
            [.. TelegramExportJson.Messages(3), Rename(4, "Team 2"), Rename(5, "Team 3")]);

        // Act
        var (whole, _) = await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(3) + "," + renamedTeam));
        var (single, _) = await ApplyAsync(cache, TelegramExportJson.Chat("private_group", GroupId, "Team", [.. TelegramExportJson.Messages(2), Rename(3, "Team 4")]));

        // Assert
        whole.Summary.Should().BeEquivalentTo(new { Messages = 6L, MemberEvents = 2L }, options => options.ExcludingMissingMembers());
        single.Summary.Should().BeEquivalentTo(new { Messages = 5L, MemberEvents = 1L, IsSingleChat = true }, options => options.ExcludingMissingMembers());
    }

    private static string Rename(long id, string title) =>
        TelegramExportJson.Service(id, "edit_group_title", TelegramExportJson.OwnerId, "Olive Owner", $"\"title\": \"{title}\"");

    [Fact]
    public async Task OneChatsExport_ReplacesThatChat_AndDropsItsOldRows()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var (first, _) = await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(3) + "," + Group(3)));

        // Act
        var (meta, changes) = await ApplyAsync(cache, PartnerChat(250));

        // Assert
        (await ConversationsAsync(cache)).Should().Equal((ConversationKind.Private, "2002", 250), (ConversationKind.Group, "3003", 3));
        ChatNames(changes.Updated).Should().Equal("Pat Partner");
        cache.Data.Keys.Where(key => key.Contains(":page:private:2002:", StringComparison.Ordinal)).Should().HaveCount(3)
            .And.OnlyContain(key => key.Contains(meta.Chats![0].Token!, StringComparison.Ordinal));
        meta.Chats![1].Should().Be(first.Chats![1]);
    }

    [Fact]
    public async Task Preview_TellsTheChangesOfAnApply_WithoutWritingAnything()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        await ApplyAsync(cache, TelegramExportJson.Full(PartnerChat(3) + "," + Group(3)));
        var store = new ExportCorpusStore(cache);
        var staged = await StageAsync(cache, TelegramExportJson.Full(PartnerChat(5)));
        var writes = cache.DataWrites.Count;

        // Act
        var preview = await ExportCorpusUpdate.PreviewAsync(
            store, await store.ReadCorpusAsync(TestContext.Current.CancellationToken), [staged], staged.Summary.Owner, TestContext.Current.CancellationToken);

        // Assert
        cache.DataWrites.Should().HaveCount(writes);
        var (_, applied) = await ExportCorpusUpdate.ApplyAsync(
            store, isCorpusExpected: true, [staged], staged.Summary.Owner, ExportOwnerSource.Files, ImportMoment.UtcDateTime, TestContext.Current.CancellationToken);
        preview.Changes.Should().BeEquivalentTo(applied);
    }
}

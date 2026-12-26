using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

public class ExportCorpusImporterTests
{
    private const long GroupId = 3003;

    private static readonly DateTimeOffset ImportMoment = new(2026, 11, 16, 12, 30, 0, TimeSpan.Zero);

    private static readonly string LongChat = TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(250));

    private const int PagesOfTheChatLongerThanABatch = ExportCorpusWriter.RowsPerBatch + 2;

    private static readonly string ChatLongerThanABatch = TelegramExportJson.Chat(
        "personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(PagesOfTheChatLongerThanABatch * ExportCorpusKeys.MessagesPerPage));

    private static Task<StagedExport> StageAsync(
        RecordingConversationProviderCache cache, string json, CancellationToken? cancellationToken = null) =>
        new ExportCorpusImporter(new ExportCorpusStore(cache), TelegramExportReader.ReadAsync, new FakeTimeProvider(ImportMoment))
            .StageAsync(TelegramExportJson.Stream(json), progress: null, cancellationToken ?? TestContext.Current.CancellationToken);

    private static async Task<ExportCorpusMeta> ImportAsync(RecordingConversationProviderCache cache, string json)
    {
        var staged = await StageAsync(cache, json);
        var (corpus, _) = await ExportCorpusUpdate.ApplyAsync(
            new ExportCorpusStore(cache), isCorpusExpected: false, [staged], staged.Summary.Owner, ExportOwnerSource.Files, ImportMoment.UtcDateTime,
            TestContext.Current.CancellationToken);
        return corpus.Meta;
    }

    [Fact]
    public async Task ImportAsync_LaysTheChatsOutUnderTheImportsToken_AndCommitsTheListAndTheMetaTogether()
    {
        // Arrange — the group and the channel share an id.
        var cache = new RecordingConversationProviderCache();
        var chats = string.Join(",",
            TelegramExportJson.Chat("saved_messages", TelegramExportJson.OwnerId, name: null, TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner")),
            LongChat,
            TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Messages(3)),
            TelegramExportJson.Chat("private_channel", GroupId, "Daily News", TelegramExportJson.Post(10, GroupId), TelegramExportJson.Post(11, GroupId)));

        // Act
        var meta = await ImportAsync(cache, TelegramExportJson.Full(chats));

        // Assert
        var token = meta.Chats!.Select(chat => chat.Token).Distinct().Should().ContainSingle().Subject!;
        token.Should().StartWith(ImportMoment.ToUnixTimeSeconds().ToString("x8", System.Globalization.CultureInfo.InvariantCulture));
        cache.Data.Keys.Select(key => key.Replace(token, "T", StringComparison.Ordinal)).Should().Equal(
            "conversations",
            "import:T:page:channel:3003:0",
            "import:T:page:group:3003:0",
            "import:T:page:private:1001:0",
            "import:T:page:private:2002:0",
            "import:T:page:private:2002:1",
            "import:T:page:private:2002:2",
            "import:T:roster:3003",
            "meta");
        cache.DataWrites[^2..].Should().Equal("conversations", "meta");
        cache.DataBatchSizes[^1].Should().Be(2);
        meta.Chats!.Select(chat => (chat.Kind, chat.Id)).Should().Equal(
            (ConversationKind.Private, "1001"), (ConversationKind.Private, "2002"), (ConversationKind.Group, "3003"), (ConversationKind.Channel, "3003"));
    }

    [Fact]
    public async Task ImportAsync_ChatOf250Messages_FillsPagesOfAHundredFromTheOldest()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var store = new ExportCorpusStore(cache);

        // Act
        var token = (await ImportAsync(cache, TelegramExportJson.Full(LongChat))).Chats.Single().Key.Token;

        // Assert
        var pages = new List<List<string>>();
        for (var pageIndex = 0; pageIndex < 3; pageIndex++)
        {
            var page = await store.ReadPageAsync(new(ConversationKind.Private, "2002", token), pageIndex, TestContext.Current.CancellationToken) ?? [];
            pages.Add([.. page.Select(message => message.MessageId)]);
        }

        pages.Select(page => page.Count).Should().Equal(100, 100, 50);
        pages[0][0].Should().Be("1");
        pages[1][0].Should().Be("101");
        pages[2][^1].Should().Be("250");
        (await store.ReadPageAsync(new(ConversationKind.Private, "2002", token), 3, TestContext.Current.CancellationToken)).Should().BeNull();
    }

    [Fact]
    public async Task ImportAsync_ChatLongerThanABatch_SavesItsRowsABatchAtATime_BeforeTheCommit()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        await ImportAsync(cache, TelegramExportJson.Full(ChatLongerThanABatch));

        // Assert — the two pages past the first batch go on their own, the list of chats and the meta after them.
        cache.DataBatchSizes.Should().Equal(ExportCorpusWriter.RowsPerBatch, 2, 2);
        cache.Data.Keys.Count(key => key.Contains(":page:private:2002:", StringComparison.Ordinal))
            .Should().Be(PagesOfTheChatLongerThanABatch);
    }

    [Fact]
    public async Task ImportAsync_KeepsTheListOfChatsWithTheirCountsNewestMessagesAndContentStamps()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var chats = LongChat + "," + TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Messages(3))
            + "," + TelegramExportJson.Chat("private_channel", 4004, "Daily News", TelegramExportJson.Post(10, 4004), TelegramExportJson.Post(11, 4004));

        // Act
        var meta = await ImportAsync(cache, TelegramExportJson.Full(chats));

        // Assert
        var conversations = await new ExportCorpusStore(cache).ReadConversationsAsync(TestContext.Current.CancellationToken);
        conversations!.Dialogs.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = new { Id = "2002" }, MessagesCount = 250, LastMessageId = "250" },
            options => options.ExcludingMissingMembers());
        conversations.Chats.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = "3003", Title = "Team", MembersCount = 2, MessagesCount = 3, LastMessageId = "3" },
            options => options.ExcludingMissingMembers());
        conversations.Channels.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = "4004", Title = "Daily News", MessagesCount = 2, LastMessageId = "11" },
            options => options.ExcludingMissingMembers());

        string?[] stamps = [conversations.Dialogs.Single().ContentStamp, conversations.Chats.Single().ContentStamp, conversations.Channels.Single().ContentStamp];
        stamps.Should().OnlyContain(stamp => stamp != null && stamp.Length == 32).And.OnlyHaveUniqueItems();
        stamps.Should().Equal(meta.Chats!.Select(chat => chat.ContentStamp));
    }

    [Fact]
    public async Task ImportAsync_RowsWithoutAnAuthor_AreNoOnesMessages_AndOnlyJoinsLeavesAndRenamesAreGroupEvents()
    {
        // Arrange — a pin and a new photo of the group are no one's; a call keeps its author; a channel's own post has
        // no author and is the channel's message, its service line is not.
        var cache = new RecordingConversationProviderCache();
        string[] groupMessages =
        [
            .. TelegramExportJson.Messages(3),
            TelegramExportJson.Service(4, "pin_message", TelegramExportJson.PartnerId, "Pat Partner", """ "message_id": 2 """),
            TelegramExportJson.Service(5, "edit_group_photo", TelegramExportJson.OwnerId, "Olive Owner"),
            TelegramExportJson.Service(6, "invite_members", TelegramExportJson.OwnerId, "Olive Owner", """ "members": [ "Pat Partner" ] """),
            TelegramExportJson.Service(7, "edit_group_title", TelegramExportJson.OwnerId, "Olive Owner", """ "title": "Team 2" """),
            TelegramExportJson.Service(8, "group_call", TelegramExportJson.PartnerId, "Pat Partner", """ "duration": 60 """),
        ];
        var chats = string.Join(",",
            TelegramExportJson.Chat("private_group", GroupId, "Team", groupMessages),
            TelegramExportJson.Chat("private_channel", 4004, "Daily News",
                TelegramExportJson.Post(10, 4004), TelegramExportJson.Service(11, "edit_group_photo", actorUserId: null), TelegramExportJson.Post(12, 4004)));

        // Act
        var meta = await ImportAsync(cache, TelegramExportJson.Full(chats));

        // Assert
        var conversations = await new ExportCorpusStore(cache).ReadConversationsAsync(TestContext.Current.CancellationToken);
        var group = conversations!.Chats.Single();
        (group.MessagesCount, group.ServiceMessagesCount, group.MemberEventsCount, group.PeopleMessagesCount).Should().Be((8, 4, 2, 4));
        var channel = conversations.Channels.Single();
        (channel.MessagesCount, channel.ServiceMessagesCount, channel.MemberEventsCount, channel.PeopleMessagesCount).Should().Be((3, 1, 0, 2));
        meta.Summary.Should().BeEquivalentTo(new { Messages = 6L, MemberEvents = 2L }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task StageAsync_TheSameChatReadTwice_GetsTheSameStamp_AndAnOlderMessageChangedGetsAnother()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var edited = TelegramExportJson.Messages(250);
        edited[10] = TelegramExportJson.Message(11, TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Text("message 11, edited"));

        // Act
        var first = await StageAsync(cache, TelegramExportJson.Full(LongChat));
        var again = await StageAsync(cache, TelegramExportJson.Full(LongChat));
        var changed = await StageAsync(cache, TelegramExportJson.Full(TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", edited)));

        // Assert
        again.Chats.Single().ContentStamp.Should().Be(first.Chats.Single().ContentStamp);
        changed.Chats.Single().ContentStamp.Should().NotBe(first.Chats.Single().ContentStamp);
        changed.Conversations.Dialogs.Single().LastMessageId.Should().Be(first.Conversations.Dialogs.Single().LastMessageId);
    }

    [Fact]
    public async Task StageAsync_AChatListingWhatItCarries_IsStampedApart_FromTheSameMessagesListingNothing()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        Task<StagedExport> StageListing(ProviderData? data) =>
            new ExportCorpusImporter(new ExportCorpusStore(cache), OneDialogListing(data), new FakeTimeProvider(ImportMoment))
                .StageAsync(new MemoryStream(), progress: null, TestContext.Current.CancellationToken);

        // Act
        var unlisted = await StageListing(null);
        var unlistedAgain = await StageListing(null);
        var listed = await StageListing(ProviderData.Seconds);
        var listedOther = await StageListing(ProviderData.Seconds | ProviderData.ReplyLinks);

        // Assert
        unlistedAgain.Chats.Single().ContentStamp.Should().Be(unlisted.Chats.Single().ContentStamp);
        string?[] stamps = [unlisted.Chats.Single().ContentStamp, listed.Chats.Single().ContentStamp, listedOther.Chats.Single().ContentStamp];
        stamps.Should().OnlyHaveUniqueItems("the same messages read anew may tell more, and the chat is then not unchanged");
        listed.Conversations.Dialogs.Single().Data.Should().Be(ProviderData.Seconds);
    }

    [Fact]
    public async Task StageAsync_AChatPassedOverPastABatch_LeavesNoRowOfIt_SavedOrWaiting()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        ExportFileReader passOverTheGroup = async (_, sink, _, cancellationToken) =>
        {
            await sink.BeginConversationAsync(ConversationKind.Group, "g", cancellationToken);
            for (var id = 1; id <= PagesOfTheChatLongerThanABatch * ExportCorpusKeys.MessagesPerPage; id++)
                await sink.MessageAsync(new DtoMessage { MessageId = id.ToString(CultureInfo.InvariantCulture), FromId = "a", Text = "hi" }, cancellationToken);

            await sink.PassOverConversationAsync(cancellationToken);
            return await OneDialogListing(data: null)(Stream.Null, sink, null, cancellationToken);
        };

        // Act
        var staged = await new ExportCorpusImporter(new ExportCorpusStore(cache), passOverTheGroup, new FakeTimeProvider(ImportMoment))
            .StageAsync(new MemoryStream(), progress: null, TestContext.Current.CancellationToken);

        // Assert
        cache.DataBatchSizes[0].Should().Be(ExportCorpusWriter.RowsPerBatch, "the group's first pages were saved before it was passed over");
        staged.Chats.Select(chat => chat.Id).Should().Equal("d");
        cache.Data.Keys.Should().NotContain(key => key.StartsWith(ExportCorpusKeys.ChatPages(staged.Token, ConversationKind.Group, "g"), StringComparison.Ordinal));
        cache.Data.Keys.Should().ContainSingle(key => key.StartsWith(ExportCorpusKeys.ChatPages(staged.Token, ConversationKind.Private, "d"), StringComparison.Ordinal));
    }

    private static ExportFileReader OneDialogListing(ProviderData? data) => async (_, sink, _, cancellationToken) =>
    {
        await sink.BeginConversationAsync(ConversationKind.Private, "d", cancellationToken);
        await sink.MessageAsync(new DtoMessage { MessageId = "1", FromId = "a", Text = "hi" }, cancellationToken);
        await sink.CompleteConversationAsync(new ExportConversation
        {
            Kind = ConversationKind.Private,
            Id = "d",
            Dialog = new DtoDialog { Id = new DialogId { Id = "d" }, Data = data },
            Participants = [],
            MessagesByParticipant = new Dictionary<string, int>(),
            Patches = ExportMessagePatches.None,
        }, cancellationToken);
        return new ExportSummary { PrivateChats = 1, Messages = 1 };
    };

    [Fact]
    public async Task ImportAsync_Group_KeepsARosterOfThoseWhoWrote_WithoutMembershipDetails()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var token = (await ImportAsync(cache, TelegramExportJson.Full(TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Messages(3))))).Chats.Single().Key.Token;

        // Assert
        var roster = await new ExportCorpusStore(cache).ReadRosterAsync(new(ConversationKind.Group, "3003", token), TestContext.Current.CancellationToken);
        roster.Users.Select(user => (user.Id.Id, user.FullName)).Should().Equal(("1001", "Olive Owner"), ("2002", "Pat Partner"));
        roster.Participants.Should().BeEmpty();
    }

    [Fact]
    public async Task StageAsync_GroupThatListsItsMembers_KeepsThemAsItsRoster_AndAsksOnlyAboutThoseWhoWrote()
    {
        // Arrange — the silent member is an admin the owner invited.
        var cache = new RecordingConversationProviderCache();
        var cancellationToken = TestContext.Current.CancellationToken;
        var written = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc);
        DtoUser owner = new() { Id = "1001", FirstName = "Olive", LastName = "Owner" };
        DtoChatRoster listed = new()
        {
            Users = [owner, new DtoUser { Id = "2002", FirstName = "Pat" }, new DtoUser { Id = "5005", FirstName = "Sam" }],
            Participants =
            [
                new DtoChatParticipant { UserId = "1001", Rank = DtoChatParticipantRank.Creator },
                new DtoChatParticipant { UserId = "2002" },
                new DtoChatParticipant { UserId = "5005", Rank = DtoChatParticipantRank.Admin, InviterUserId = "1001", JoinedDate = written.AddDays(-1) },
            ],
        };

        async Task<ExportSummary> ReadAsync(Stream stream, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken token)
        {
            await sink.BeginConversationAsync(ConversationKind.Group, "4004", token);
            await sink.MessageAsync(new DtoMessage { MessageId = "1", FromId = "1001", Date = written, Text = "hello" }, token);
            var messagesByParticipant = new Dictionary<string, int>(StringComparer.Ordinal) { ["1001"] = 1 };
            await sink.CompleteConversationAsync(
                ExportConversation.Group("4004", "Team", 3, [owner], messagesByParticipant, new ExportChatEnd(1, "1", written)) with { Roster = listed },
                token);
            return new ExportSummary { Groups = 1, Messages = 1 };
        }

        // Act
        var staged = await new ExportCorpusImporter(new ExportCorpusStore(cache), ReadAsync, new FakeTimeProvider(ImportMoment))
            .StageAsync(Stream.Null, progress: null, cancellationToken);

        // Assert
        (await new ExportCorpusStore(cache).ReadRosterAsync(new(ConversationKind.Group, "4004", staged.Token), cancellationToken)).Should().BeEquivalentTo(listed);
        staged.GroupAuthors.Select(author => (author.UserId, author.MessagesCount)).Should().Equal(("1001", 1));
    }

    [Fact]
    public async Task ImportAsync_PinAndMembersKnownOnlyAtTheChatsEnd_ReachThePagesAlreadyWritten()
    {
        // Arrange — the pin of message 3 and the names of the invited come after their page is on disk.
        var cache = new RecordingConversationProviderCache();
        var store = new ExportCorpusStore(cache);
        string[] messages =
        [
            TelegramExportJson.Service(1, "invite_members", TelegramExportJson.OwnerId, "Olive Owner", """ "members": [ "Pat Partner" ] """),
            .. TelegramExportJson.Messages(149, firstId: 2),
            TelegramExportJson.Service(151, "pin_message", TelegramExportJson.PartnerId, "Pat Partner", """ "message_id": 3 """),
        ];

        // Act
        var token = (await ImportAsync(cache, TelegramExportJson.Full(TelegramExportJson.Chat("private_group", GroupId, "Team", messages)))).Chats.Single().Key.Token;

        // Assert
        var firstPage = await store.ReadPageAsync(new(ConversationKind.Group, "3003", token), 0, TestContext.Current.CancellationToken) ?? [];
        firstPage.Where(message => message.IsPinned).Select(message => message.MessageId).Should().Equal("3");
        (firstPage[0].ServiceAction?.AffectedUserIds).Should().Equal("2002");
        cache.DataWrites.Count(key => key == ExportCorpusKeys.Page(token, ConversationKind.Group, "3003", 0)).Should().Be(2);
        cache.DataWrites.Count(key => key == ExportCorpusKeys.Page(token, ConversationKind.Group, "3003", 1)).Should().Be(1, "no patched message sits on the second page");
    }

    [Fact]
    public async Task ImportAsync_KeepsWhatItTookAndPassedOver_UnderTheCurrentSchema()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var chats = string.Join(",",
            LongChat,
            TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Service(1, "summon_dragon", TelegramExportJson.PartnerId, "Pat Partner")),
            TelegramExportJson.Chat("public_supergroup", 5005, "Crowd", TelegramExportJson.Message(8, TelegramExportJson.OwnerId, "Olive Owner")),
            TelegramExportJson.Chat("hologram_room", 6006, "Future", TelegramExportJson.Message(10, 77)));

        // Act
        var imported = await ImportAsync(cache, TelegramExportJson.Full(chats));

        // Assert
        var kept = await new ExportCorpusStore(cache).ReadMetaAsync(TestContext.Current.CancellationToken);
        kept.Should().BeEquivalentTo(imported);
        kept!.SchemaVersion.Should().Be(ExportCorpusMeta.CurrentSchemaVersion);
        kept.ImportedAtUtc.Should().Be(ImportMoment.UtcDateTime);
        kept.Owner.Should().Be(new DtoUser { Id = "1001", FirstName = "Olive", LastName = "Owner", UserName = "olive", Phone = "00123456789" });
        kept.Summary.Should().BeEquivalentTo(new
        {
            PrivateChats = 1,
            Groups = 0,
            Messages = 250L,
            SkippedOwnMessagesGroups = 1,
            SkippedUnknownChats = 1,
            EmptyChats = 1,
            UnknownChatTypes = new[] { "hologram_room" },
            UnknownActions = new[] { "summon_dragon" },
            UnknownMessageTypes = Array.Empty<string>(),
            IsSingleChat = false,
        });
    }

    [Fact]
    public async Task StageAsync_ExportWithoutAnAccountSection_TakesTheOwnerFromAChatWithOnePerson()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var staged = await StageAsync(cache, TelegramExportJson.Full(LongChat, owner: null));

        // Assert
        staged.Summary.Owner!.Id.Id.Should().Be("1001");
        staged.Summary.Owner.FullName.Should().Be("Olive Owner");
        staged.Summary.IsOwnerDerived.Should().BeTrue();
    }

    [Fact]
    public async Task StageAsync_NothingTellsWhoseExportItIs_ListsTheAuthorsOfItsGroups_ThoseInMoreGroupsFirst()
    {
        // Arrange — the partner writes more in the one group, the owner is in both.
        var cache = new RecordingConversationProviderCache();
        var chats = TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Messages(5))
            + "," + TelegramExportJson.Chat("private_group", 4004, "Book club", TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner"))
            + "," + TelegramExportJson.Chat("private_channel", 5005, "Daily News", TelegramExportJson.Post(10, 5005));

        // Act
        var staged = await StageAsync(cache, TelegramExportJson.Full(chats, owner: null));

        // Assert
        staged.Summary.Owner.Should().BeNull();
        ExportOwnerRules.AuthorsOf([staged]).Select(author => (author.UserId, author.Name, author.MessagesCount, author.ChatsCount)).Should().Equal(
            ("1001", "Olive Owner", 4, 2),
            ("2002", "Pat Partner", 2, 1));
    }

    [Fact]
    public async Task StageAsync_OneChatsExport_SaysSo()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var staged = await StageAsync(cache, TelegramExportJson.Chat("private_group", GroupId, "Team", TelegramExportJson.Messages(3)));

        // Assert
        staged.Summary.IsSingleChat.Should().BeTrue();
        staged.Summary.Groups.Should().Be(1);
        staged.Summary.Owner.Should().BeNull();
        staged.GroupAuthors.Should().HaveCount(2);
    }

    [Fact]
    public async Task StageAsync_CancelledPartway_LeavesTheCorpusInUseAsItWas()
    {
        // Arrange — the cancellation comes while the first batch is being saved, so that batch still lands.
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var cache = new RecordingConversationProviderCache();
        await ImportAsync(cache, TelegramExportJson.Full(LongChat));
        var before = cache.Data.ToDictionary();
        cache.BeforeDataWrite = key =>
        {
            if (key.EndsWith(":page:private:2002:1", StringComparison.Ordinal) && !before.ContainsKey(key))
                cancellation.Cancel();
        };

        // Act
        var act = () => StageAsync(cache, TelegramExportJson.Full(ChatLongerThanABatch), cancellation.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        cache.Data.Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task StageAsync_ABatchTheStoreTurnsDown_FailsAndLeavesNoRowsOfTheEarlierOnes()
    {
        // Arrange — the refused row sits in the second batch.
        var cache = new RecordingConversationProviderCache();
        cache.BeforeDataWrite = key =>
        {
            if (key.EndsWith($":page:private:2002:{ExportCorpusWriter.RowsPerBatch}", StringComparison.Ordinal))
                cache.RefusedDataKey = key;
        };

        // Act
        var act = () => StageAsync(cache, TelegramExportJson.Full(ChatLongerThanABatch));

        // Assert
        await act.Should().ThrowAsync<IOException>();
        cache.DataWrites.Should().Contain(key => key.EndsWith(":page:private:2002:0", StringComparison.Ordinal));
        cache.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task StageAsync_BrokenFile_LeavesNoRows()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var cutOff = TelegramExportJson.Full(LongChat)[..^40];

        // Act
        var act = () => StageAsync(cache, cutOff);

        // Assert
        (await act.Should().ThrowAsync<TelegramExportFormatException>()).Which.Problem.Should().Be(TelegramExportFormatProblem.Damaged);
        cache.Data.Should().BeEmpty();
    }
}

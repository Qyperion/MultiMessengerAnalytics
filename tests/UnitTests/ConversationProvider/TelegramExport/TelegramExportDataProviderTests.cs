using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport;

public class TelegramExportDataProviderTests
{
    private const long SharedId = 3003;

    private static readonly DtoInputPeer Partner = new() { Id = "2002", PeerType = DtoInputPeerType.User };

    private static string PartnerChat(int messages, long firstId = 1, long idStep = 1) =>
        TelegramExportJson.Full(TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(messages, firstId, idStep)));

    private static async Task<TelegramExportDataProvider> ImportedAsync(string json, RecordingConversationProviderCache? cache = null)
    {
        var provider = await FileImports.ImportedAsync(
            await FileImports.OpenAsync(new TelegramExportDataProvider(cache ?? new RecordingConversationProviderCache())),
            new FileImportAuthProvider { Content = TelegramExportJson.Stream(json) });
        return provider;
    }

    private static async Task<List<string>> PageAsync(
        TelegramExportDataProvider provider, DtoInputPeer peer, int offset, string? lastMessageId = null, string? minMessageId = null)
    {
        var page = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = peer, LastMessageId = lastMessageId, Offset = offset, MinMessageId = minMessageId },
            TestContext.Current.CancellationToken);
        return [.. page.Select(message => message.MessageId)];
    }

    private static IEnumerable<string> Ids(int from, int to, int step = 1)
    {
        for (var id = from; step > 0 ? id <= to : id >= to; id += step)
            yield return id.ToString(CultureInfo.InvariantCulture);
    }

    [Fact]
    public void TheProvider_IsOfferedAsAFileToImport_NotAsAnAccountToSignInTo()
    {
        // Act
        var info = new TelegramExportConversationProviderInfo();

        // Assert
        info.ProviderName.Should().Be("Telegram export");
        info.ImportsFile.Should().BeTrue();
        info.SignInTitle.Should().Be("Import an export");
        info.AcceptsOwnApiCredentials.Should().BeFalse();
        info.ImageSrc.Should().BeNull("the sign-in page draws a file glyph for it");
    }

    [Fact]
    public async Task Profile_AnExportCanBeAskedForNothingMore_AndTellsOnlyWhatItsFileHolds()
    {
        // Arrange
        var provider = await ImportedAsync(PartnerChat(messages: 3));

        // Act
        var profile = provider.Profile;

        // Assert
        profile.Capabilities.Should().Be(ProviderCapabilities.None);
        profile.Data.Should().Be(
            ProviderData.ReplyLinks | ProviderData.Edits | ProviderData.EditDates | ProviderData.Forwards | ProviderData.ForwardSources | ProviderData.TextEntities
            | ProviderData.MemberEvents | ProviderData.MediaDetails | ProviderData.DeclinedCalls | ProviderData.CallDurations
            | ProviderData.Reactions | ProviderData.Seconds | ProviderData.Calls | ProviderData.InlineBots | ProviderData.Polls
            | ProviderData.Formatting);
    }

    [Fact]
    public async Task OpenAsync_BeforeAnyImport_IsNotAuthorizedAndAsksForAFile()
    {
        // Arrange & Act
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
        var firstStep = await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken);
        var act = () => provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        provider.IsAuthorized.Should().BeFalse();
        firstStep.Should().BeOfType<FileImportAuthProvider>().Which.Content.Should().BeNull();
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GetNextAuthProvider_WithAFile_ImportsItReportsProgressAndTellsWhatItTook()
    {
        // Arrange
        var json = PartnerChat(250);
        var reports = new List<FileImportProgress>();
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
        var file = new FileImportAuthProvider
        {
            Content = TelegramExportJson.Stream(json),
            Length = 123_456,
            Progress = new SynchronousProgress<FileImportProgress>(reports.Add),
        };

        // Act
        var nextStep = await provider.GetNextAuthProvider(file, TestContext.Current.CancellationToken);

        // Assert
        nextStep.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Should().BeEquivalentTo(
            new FileImportSummary { PrivateChats = 1, Messages = 250, LatestMessageDate = DateTime.UnixEpoch.AddSeconds(1_700_000_250) });
        (await provider.GetNextAuthProvider(nextStep, TestContext.Current.CancellationToken)).Should().BeNull();
        provider.IsAuthorized.Should().BeTrue();
        (await provider.GetUserInfo(TestContext.Current.CancellationToken)).Should().BeEquivalentTo(
            new { Id = new { Id = "1001" }, FirstName = "Olive", LastName = "Owner" }, options => options.ExcludingMissingMembers());
        reports.Should().NotBeEmpty().And.OnlyContain(report => report.TotalBytes == 123_456);
        reports[^1].Should().BeEquivalentTo(new { Conversations = 1, Messages = 250L }, options => options.ExcludingMissingMembers());
        reports[^1].BytesRead.Should().BePositive();
    }

    [Fact]
    public async Task AnExportsPinsAndPhotos_AreCountedNeitherAsMessagesNorAsGroupEvents_InTheSummaryAndTheLists()
    {
        // Arrange
        string[] group =
        [
            .. TelegramExportJson.Messages(4),
            TelegramExportJson.Service(5, "pin_message", TelegramExportJson.PartnerId, "Pat Partner", """ "message_id": 2 """),
            TelegramExportJson.Service(6, "edit_group_photo", TelegramExportJson.OwnerId, "Olive Owner"),
            TelegramExportJson.Service(7, "edit_group_title", TelegramExportJson.OwnerId, "Olive Owner", """ "title": "Book swap" """),
        ];
        string[] partner =
        [
            .. TelegramExportJson.Messages(3, firstId: 10),
            TelegramExportJson.Service(13, "take_screenshot", TelegramExportJson.PartnerId, "Pat Partner"),
            TelegramExportJson.Service(14, "phone_call", TelegramExportJson.PartnerId, "Pat Partner", """ "duration_seconds": 30 """),
        ];
        var json = TelegramExportJson.Full(string.Join(",",
            TelegramExportJson.Chat("private_group", SharedId, "Team", group), TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", partner)));
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));

        // Act
        var imported = await provider.GetNextAuthProvider(new FileImportAuthProvider { Content = TelegramExportJson.Stream(json) }, TestContext.Current.CancellationToken);
        await provider.GetNextAuthProvider(imported, TestContext.Current.CancellationToken);
        var conversations = await provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Should().BeEquivalentTo(
            new { Messages = 8L, MemberEvents = 1L }, options => options.ExcludingMissingMembers());
        conversations.Chats.Single().PeopleMessagesCount.Should().Be(4);
        conversations.Dialogs.Single().PeopleMessagesCount.Should().Be(4, "a call keeps its author, a screenshot has none");
    }

    [Fact]
    public async Task GetNextAuthProvider_WithAFileThatIsNotAnExport_FailsAndStaysUnauthorized()
    {
        // Arrange
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
        var file = new FileImportAuthProvider { Content = TelegramExportJson.Stream("<html></html>") };

        // Act
        var act = () => provider.GetNextAuthProvider(file, TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<TelegramExportFormatException>()).Which.Problem.Should().Be(TelegramExportFormatProblem.NotJson);
        provider.IsAuthorized.Should().BeFalse();
    }

    [Fact]
    public async Task GetNextAuthProvider_ClosingAnImportThatNeverHappened_IsRefused()
    {
        // Arrange
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));

        // Act
        var act = () => provider.GetNextAuthProvider(new FileImportedAuthProvider(new FileImportSummary()), TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task OpenAsync_OverAnImportedCorpus_IsAuthorizedWithoutTheFile()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        await ImportedAsync(PartnerChat(3), cache);

        // Act
        var reopened = await FileImports.OpenAsync(new TelegramExportDataProvider(cache));

        // Assert
        reopened.IsAuthorized.Should().BeTrue();
        (await PageAsync(reopened, Partner, offset: 0)).Should().Equal("3", "2", "1");
    }

    [Fact]
    public async Task OpenAsync_OverACorpusOfAnotherSchemaVersion_IsNotAuthorized()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        await ImportedAsync(PartnerChat(3), cache);
        var meta = await new ExportCorpusStore(cache).ReadMetaAsync(TestContext.Current.CancellationToken);
        await cache.SetData(
            [(ExportCorpusKeys.Meta, ExportCorpusWriter.Serialize(meta! with { SchemaVersion = ExportCorpusMeta.CurrentSchemaVersion + 1 }))],
            TestContext.Current.CancellationToken);

        // Act
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(cache));

        // Assert
        provider.IsAuthorized.Should().BeFalse();
        (await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken)).Should().BeOfType<FileImportAuthProvider>();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(101)]
    [InlineData(250)]
    public async Task GetRequestedMessages_PagedFromTheNewest_GivesEveryMessageOnceAndEndsOnAShortPage(int messagesCount)
    {
        // Arrange
        var provider = await ImportedAsync(PartnerChat(messagesCount));
        var newestId = messagesCount.ToString(CultureInfo.InvariantCulture);

        // Act
        var pages = new List<List<string>>();
        do
        {
            pages.Add(await PageAsync(provider, Partner, offset: pages.Count * 100, lastMessageId: newestId));
        }
        while (pages[^1].Count == 100);

        // Assert
        pages.SelectMany(page => page).Should().Equal(Ids(messagesCount, 1, step: -1));
        pages.Should().HaveCount((messagesCount / 100) + 1);
        (await provider.GetMessagesCount(Partner, TestContext.Current.CancellationToken)).Should().Be(messagesCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(250)]
    public async Task GetLastMessageContainer_GivesTheCountAndTheNewestMessageAlone(int messagesCount)
    {
        // Arrange
        var provider = await ImportedAsync(PartnerChat(messagesCount));

        // Act
        var container = await provider.GetLastMessageContainer(Partner, TestContext.Current.CancellationToken);

        // Assert
        container.Count.Should().Be(messagesCount);
        container.Messages.Select(message => message.MessageId).Should().Equal(messagesCount.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task GetRequestedMessages_WithoutAnAnchor_StartsFromTheNewestMessage()
    {
        // Arrange
        var provider = await ImportedAsync(PartnerChat(250));

        // Act & Assert
        (await PageAsync(provider, Partner, offset: 0)).Should().Equal(Ids(250, 151, step: -1));
        (await PageAsync(provider, Partner, offset: 200)).Should().Equal(Ids(50, 1, step: -1));
    }

    [Fact]
    public async Task GetRequestedMessages_WithAMinMessageId_GivesOnlyNewerMessages()
    {
        // Arrange
        var provider = await ImportedAsync(PartnerChat(250));

        // Act & Assert
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "250", minMessageId: "240")).Should().Equal(Ids(250, 241, step: -1));
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "250", minMessageId: "100")).Should().Equal(Ids(250, 151, step: -1));
        (await PageAsync(provider, Partner, offset: 100, lastMessageId: "250", minMessageId: "100")).Should().Equal(Ids(150, 101, step: -1));
        (await PageAsync(provider, Partner, offset: 200, lastMessageId: "250", minMessageId: "100")).Should().BeEmpty();
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "250", minMessageId: "250")).Should().BeEmpty();
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "250", minMessageId: "9000")).Should().BeEmpty();
    }

    [Fact]
    public async Task GetRequestedMessages_WithAnAnchorBelowTheNewest_GivesNothingAboveIt()
    {
        // Arrange
        var provider = await ImportedAsync(PartnerChat(250));

        // Act & Assert
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "150")).Should().Equal(Ids(150, 51, step: -1));
        (await PageAsync(provider, Partner, offset: 100, lastMessageId: "150")).Should().Equal(Ids(50, 1, step: -1));
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "150", minMessageId: "145")).Should().Equal(Ids(150, 146, step: -1));
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "100", minMessageId: "200")).Should().BeEmpty();
    }

    [Fact]
    public async Task GetRequestedMessages_BoundsBetweenTheIdsOfAChat_CutWhereTheIdsDo()
    {
        // Arrange — ids 3, 6, …, 750.
        var provider = await ImportedAsync(PartnerChat(250, firstId: 3, idStep: 3));

        // Act & Assert
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "400")).Should().Equal(Ids(399, 102, step: -3));
        (await PageAsync(provider, Partner, offset: 100, lastMessageId: "750", minMessageId: "301")).Should().Equal(Ids(450, 303, step: -3));
        (await PageAsync(provider, Partner, offset: 0, lastMessageId: "2")).Should().BeEmpty();
    }

    [Fact]
    public async Task AGroupAndAChannelOfTheSameId_AreServedApart()
    {
        // Arrange
        var chats = TelegramExportJson.Chat("private_group", SharedId, "Team", TelegramExportJson.Messages(3))
            + "," + TelegramExportJson.Chat("private_channel", SharedId, "Daily News", TelegramExportJson.Post(10, SharedId), TelegramExportJson.Post(11, SharedId));
        var provider = await ImportedAsync(TelegramExportJson.Full(chats));
        var group = new DtoInputPeer { Id = "3003", PeerType = DtoInputPeerType.Chat };
        var channel = new DtoInputPeer { Id = "3003", PeerType = DtoInputPeerType.Channel };
        var person = new DtoInputPeer { Id = "3003", PeerType = DtoInputPeerType.User };

        // Act & Assert
        (await PageAsync(provider, group, offset: 0)).Should().Equal("3", "2", "1");
        (await PageAsync(provider, channel, offset: 0)).Should().Equal("11", "10");
        (await PageAsync(provider, person, offset: 0)).Should().BeEmpty();
        (await provider.GetMessagesCount(group, TestContext.Current.CancellationToken)).Should().Be(3);
        (await provider.GetMessagesCount(channel, TestContext.Current.CancellationToken)).Should().Be(2);
        (await provider.GetLastMessageContainer(person, TestContext.Current.CancellationToken)).Count.Should().Be(0);
    }

    [Fact]
    public async Task GetUserConversations_GivesAListTheCallerMayWriteTo()
    {
        // Arrange
        var chats = TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(3))
            + "," + TelegramExportJson.Chat("private_group", SharedId, "Team", TelegramExportJson.Messages(2));
        var provider = await ImportedAsync(TelegramExportJson.Full(chats));

        // Act
        var first = await provider.GetUserConversations(TestContext.Current.CancellationToken);
        first.Dialogs.Single().MessagesCount = 999;
        var second = await provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        second.Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(3);
        second.Chats.Should().ContainSingle().Which.Title.Should().Be("Team");
        second.Channels.Should().BeEmpty();
        second.FetchedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task GetChatRoster_GivesThoseWhoWroteInTheGroup_AndNobodyForAnUnknownChat()
    {
        // Arrange
        var provider = await ImportedAsync(TelegramExportJson.Full(TelegramExportJson.Chat("private_group", SharedId, "Team", TelegramExportJson.Messages(2))));

        // Act
        var roster = await provider.GetChatRoster("3003", TestContext.Current.CancellationToken);
        var unknown = await provider.GetChatRoster("777", TestContext.Current.CancellationToken);

        // Assert
        roster.Users.Select(user => user.Id.Id).Should().Equal("1001", "2002");
        roster.Participants.Should().BeEmpty();
        unknown.Users.Should().BeEmpty();
        unknown.Participants.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ABotTheAccountHasAChatWith_IsABotInItsGroupsToo_AndNoPersonTheyShare_WhereverItsChatStandsInTheFile(bool isBotsChatFirst)
    {
        // Arrange — the bot and a person of its name write in two groups.
        const long botId = 9009;
        const long namesakeId = 6006;
        var botsChat = TelegramExportJson.Chat("bot_chat", botId, "Helper", TelegramExportJson.Message(1, botId, "Helper"));
        string[] groups =
        [
            .. new[] { SharedId, 4004L }.Select(id => TelegramExportJson.Chat("private_group", id, $"Team {id}",
                TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner"),
                TelegramExportJson.Message(2, botId, "Helper"),
                TelegramExportJson.Message(3, namesakeId, "Helper"))),
        ];
        string[] chats = isBotsChatFirst ? [botsChat, .. groups] : [.. groups, botsChat];
        var file = new ExportedFile("result.json", "application/json", Encoding.UTF8.GetBytes(TelegramExportJson.Full(string.Join(',', chats))));

        // Act
        var imported = await ImportedExport.OfAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()), file);
        var roster = await imported.Provider.GetChatRoster("3003", TestContext.Current.CancellationToken);
        var analyses = await Task.WhenAll(
            imported.Conversations.Where(chat => chat.Conversation.Kind == ConversationKind.Group).Select(imported.AnalyzeAsync));
        var shared = new SharedGroupPeople(analyses.Select(analysis => Summaries.Of(analysis, "1001")), "1001");

        // Assert
        roster.Users.Where(user => user.IsBot).Select(user => user.Id.Id).Should().Equal("9009");
        analyses.Should().HaveCount(2);
        shared.People.Select(person => person.Id).Should().Equal("6006");
    }

    [Fact]
    public async Task ABotOfAGroup_IsToldOnceALaterFileBringsTheAccountsChatWithIt()
    {
        // Arrange
        const long botId = 9009;
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = await ImportedAsync(TelegramExportJson.Full(TelegramExportJson.Chat(
            "private_group", SharedId, "Team", TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner"), TelegramExportJson.Message(2, botId, "Helper"))));
        var before = await provider.GetChatRoster("3003", cancellationToken);

        // Act
        var botsChat = TelegramExportJson.Chat("bot_chat", botId, "Helper", TelegramExportJson.Message(1, botId, "Helper"));
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(
            new FileImportAuthProvider { Content = TelegramExportJson.Stream(botsChat) }, cancellationToken))!;
        await provider.GetNextAuthProvider(review with { Apply = true }, cancellationToken);
        var after = await provider.GetChatRoster("3003", cancellationToken);

        // Assert
        before.Users.Should().NotContain(user => user.IsBot, "the export does not tell that it is one");
        after.Users.Where(user => user.IsBot).Select(user => user.Id.Id).Should().Equal("9009");
    }

    [Fact]
    public async Task WhatAnExportDoesNotHold_ComesBackEmpty()
    {
        // Arrange
        var provider = await ImportedAsync(PartnerChat(1));
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act & Assert
        (await provider.GetPhoto(new DtoUser { Id = "2002" }, cancellationToken)).Should().BeEmpty();
        (await provider.GetChatPhoto(new DtoChat { Id = "3003" }, cancellationToken)).Should().BeEmpty();
        (await provider.GetChannelPhoto(new DtoChannel { Id = "4004" }, cancellationToken)).Should().BeEmpty();
        (await provider.GetMessageReactors(Partner, "1", cancellationToken)).Should().BeEmpty();
        (await provider.GetMessageCounters(Partner, ["1"], cancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task GetRequestedMessages_WhenAPageOfTheCorpusIsGone_FailsInsteadOfServingAShorterChat()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await ImportedAsync(PartnerChat(250), cache);
        var token = (await new ExportCorpusStore(cache).ReadMetaAsync(TestContext.Current.CancellationToken))!.Chats.Single().Key.Token;
        await cache.DeleteData(ExportCorpusKeys.Page(token, ConversationKind.Private, "2002", 1), TestContext.Current.CancellationToken);

        // Act
        var act = () => PageAsync(provider, Partner, offset: 100, lastMessageId: "250");

        // Assert
        await act.Should().ThrowAsync<IOException>();
    }
}

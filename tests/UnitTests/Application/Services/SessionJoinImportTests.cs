using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.SessionManagerFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SessionJoinImportTests
{
    [Fact]
    public async Task FinalizeLogin_OfAnImportThatCountsNoOneAsTheOwner_JoinsNoOtherSession()
    {
        // Arrange — an earlier ownerless import under the same name.
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: null);
        earlier.AccountName = "Team";
        earlier.Phone = string.Empty;
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = FileProvider;
        await cache.Of(signingIn).SaveRaw("meta", [9], CacheConstants.ProviderCorpusStoreName, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper, [new TelegramExportProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", new DtoUser { Id = string.Empty, FirstName = "Team" }, TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.Get("new")!.AccountId.Should().BeNull();
        sessionStore.Get("new")!.DisplayName.Should().Be("Team");
        sessionStore.List().Should().HaveCount(2);
    }

    [Fact]
    public async Task FinalizeLogin_ANewerImportOfTheAccount_MovesTheEndOfItsDataToTheEarlierSession()
    {
        // Arrange
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "1001");
        earlier.DataEndsAt = DateTime.UnixEpoch.AddSeconds(1_700_000_002);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = FileProvider;
        await ImportAsync(cache.ProviderCacheOf(earlier), TelegramExportJson.Full(PartnerChat(2)));
        await ImportAsync(cache.ProviderCacheOf(signingIn), TelegramExportJson.Full(PartnerChat(3)));
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new TelegramExportProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", Account("1001", "Olive"), TimeZoneInfo.Utc, DateTime.UnixEpoch.AddSeconds(1_700_000_003));

        // Assert
        sessionStore.Get("new").Should().BeNull();
        sessionStore.Get("earlier")!.DataEndsAt.Should().Be(DateTime.UnixEpoch.AddSeconds(1_700_000_003));
    }

    [Fact]
    public async Task FinalizeLogin_OfAnImportNoProviderHasARuleFor_LeavesTheTwoSessionsAsTheyWere()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "42");
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = FileProvider;
        await cache.Of(earlier).SaveRaw("meta", [1], CacheConstants.ProviderCorpusStoreName, cancellationToken);
        await cache.Of(signingIn).SaveRaw("meta", [9], CacheConstants.ProviderCorpusStoreName, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper);

        // Act
        await manager.FinalizeLogin("new", Account("42", "Арсеній"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.List().Select(session => session.SessionId).Should().BeEquivalentTo("earlier", "new");
        (await cache.Of(earlier).GetRaw("meta", CacheConstants.ProviderCorpusStoreName, cancellationToken)).Should().Equal(1);
        (await cache.Of(signingIn).GetRaw("meta", CacheConstants.ProviderCorpusStoreName, cancellationToken)).Should().Equal(9);
    }

    [Fact]
    public async Task FinalizeLogin_RepeatImportOfOneChat_AddsItToTheAccountsEarlierCorpus_AndKeepsTheRestWithItsSummaries()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "1001");
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = FileProvider;
        await ImportAsync(cache.ProviderCacheOf(earlier), TelegramExportJson.Full(PartnerChat(3)));
        var group = await OpenAsync(cache.ProviderCacheOf(signingIn));
        var question = (FileImportOwnerAuthProvider)(await group.GetNextAuthProvider(
            new FileImportAuthProvider { Content = TelegramExportJson.Stream(TeamChat(4)) }, cancellationToken))!;
        await group.GetNextAuthProvider(question with { OwnerUserId = "1001" }, cancellationToken);
        var summaries = new GlobalSummaryStore(() => cache.Of(earlier));
        await summaries.Upsert(Summaries.Chat("2002"), DateTime.UtcNow, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new TelegramExportProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", new DtoUser { Id = "1001", FirstName = "Olive" }, TimeZoneInfo.Utc, DateTime.UnixEpoch.AddSeconds(1_700_000_004));

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        sessionStore.Get("earlier")!.AccountName.Should().Be("Olive Owner");
        sessionStore.Get("earlier")!.Phone.Should().Be("00123456789", "an author picked among a group's carries no number, so the account section's stays");
        sessionStore.Get("earlier")!.DataEndsAt.Should().Be(DateTime.UnixEpoch.AddSeconds(1_700_000_004));
        var joined = await OpenAsync(cache.ProviderCacheOf(earlier));
        (await joined.GetUserConversations(cancellationToken)).Should().BeEquivalentTo(
            new { Dialogs = new[] { new { MessagesCount = 3 } }, Chats = new[] { new { Title = "Team", MessagesCount = 4 } } },
            options => options.ExcludingMissingMembers());
        (await summaries.Get(DialogKind.Private, "2002", cancellationToken)).Should().NotBeNull();
        (await cache.Of(signingIn).GetIds("", CacheConstants.ProviderCorpusStoreName, cancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task FinalizeLogin_RepeatImportOfTheAccount_DropsTheSummariesOfTheChatsItNoLongerHolds()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "1001");
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = FileProvider;
        await ImportAsync(cache.ProviderCacheOf(earlier), TelegramExportJson.Full(PartnerChat(3) + "," + TeamChat(3)));
        await ImportAsync(cache.ProviderCacheOf(signingIn), TelegramExportJson.Full(PartnerChat(5)));
        var summaries = new GlobalSummaryStore(() => cache.Of(earlier));
        await summaries.Upsert(Summaries.Chat("2002"), DateTime.UtcNow, cancellationToken);
        await summaries.Upsert(Summaries.Chat("3003", kind: DialogKind.Group), DateTime.UtcNow, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new TelegramExportProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", Account("1001", "Olive"), TimeZoneInfo.Utc, DateTime.UnixEpoch.AddSeconds(1_700_000_005));

        // Assert
        var joined = await OpenAsync(cache.ProviderCacheOf(earlier));
        (await joined.GetUserConversations(cancellationToken)).Chats.Should().BeEmpty();
        (await summaries.Get(DialogKind.Private, "2002", cancellationToken)).Should().NotBeNull("its staleness shows by the chat's content stamp");
        (await summaries.Get(DialogKind.Group, "3003", cancellationToken)).Should().BeNull();
    }

    [Fact]
    public async Task FinalizeLogin_RepeatImportOfAnInstagramArchive_JoinsTheAccountsSession_WithTheNewChats()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var ownerId = MetaPeople.IdOf(MetaJson.Owner);
        var earlier = EarlierSession("earlier", accountId: ownerId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = InstagramConversationProviderInfo.Name;
        await ImportInstagramAsync(cache.ProviderCacheOf(earlier), messages: 3);
        await ImportInstagramAsync(cache.ProviderCacheOf(signingIn), messages: 5);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new InstagramProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", Account(ownerId, MetaJson.Owner), TimeZoneInfo.Utc, DateTime.UnixEpoch.AddSeconds(1_700_000_005));

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        var joined = await FileImports.OpenAsync(new InstagramDataProvider(cache.ProviderCacheOf(earlier)));
        (await joined.GetUserConversations(cancellationToken)).Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(5);
    }

    [Fact]
    public async Task FinalizeLogin_RepeatImportWithTheOtherMessengerArchive_JoinsTheAccountsSession_KeepingBothParts()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var ownerId = MetaPeople.IdOf(MetaJson.Owner);
        var earlier = EarlierSession("earlier", accountId: ownerId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = MessengerConversationProviderInfo.Name;
        await ImportMessengerAsync(cache.ProviderCacheOf(earlier), new MessengerExportArchive()
            .Chat(MessengerJson.PartnerFolder, MetaJson.Private(MessengerJson.Partner, MetaJson.Conversation(3, MessengerJson.Partner)), box: "e2ee_cutover")
            .Build());
        await ImportMessengerAsync(cache.ProviderCacheOf(signingIn), new SecureStorageArchive()
            .Chat($"{MessengerJson.Partner}_1", SecureStorageJson.Thread($"{MessengerJson.Partner}_1", [MetaJson.Owner, MessengerJson.Partner],
                SecureStorageJson.Message(MessengerJson.Partner, MetaJson.FirstTimestampMs + 60_000, text: "later")))
            .Build());
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new MessengerProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", Account(ownerId, MetaJson.Owner), TimeZoneInfo.Utc, DateTime.UnixEpoch.AddSeconds(1_700_000_005));

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        var joined = await FileImports.OpenAsync(new MessengerDataProvider(cache.ProviderCacheOf(earlier)));
        (await joined.GetUserConversations(cancellationToken)).Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(4);
    }

    [Fact]
    public async Task FinalizeLogin_RepeatImportOfASignalAccount_JoinsTheAccountsSession_WithTheNewerFile()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: SignalExport.OwnerId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = SignalConversationProviderInfo.Name;
        static SignalExport WithAlex() => SignalExport.WithChats().Text(SignalExport.AlexChat, SignalExport.AlexRecipient, SignalExport.FirstSentMs, "hi");
        await ImportSignalAsync(cache.ProviderCacheOf(earlier), WithAlex());
        await ImportSignalAsync(cache.ProviderCacheOf(signingIn), WithAlex().Text(SignalExport.AlexChat, SignalExport.SelfRecipient, SignalExport.FirstSentMs + 1000, "hey"));
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new SignalProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", Account(SignalExport.OwnerId, SignalExport.Owner), TimeZoneInfo.Utc, DateTime.UnixEpoch.AddSeconds(1_700_000_005));

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        var joined = await FileImports.OpenAsync(new SignalDataProvider(cache.ProviderCacheOf(earlier)));
        (await joined.GetUserConversations(cancellationToken)).Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task FinalizeLogin_WhenTheImportCannotBeSaved_LeavesTheTwoSessionsApart_EachWithItsOwn(int rowsEncryptedBeforeTheFailure)
    {
        // Arrange — the joining chat of 201 messages takes three pages.
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "1001");
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = FileProvider;
        await ImportAsync(cache.ProviderCacheOf(earlier), TelegramExportJson.Full(PartnerChat(3)));
        await ImportAsync(cache.ProviderCacheOf(signingIn), TelegramExportJson.Full(PartnerChat(201)));
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper, [new TelegramExportProviderFactory()]);
        cache.FailTheEncryptionAfter(successfulOnes: rowsEncryptedBeforeTheFailure);

        // Act
        await manager.FinalizeLogin("new", Account("1001", "Olive"), TimeZoneInfo.Utc);

        // Assert
        userWrapper.User!.SessionId.Should().Be("new");
        sessionStore.List().Select(session => session.SessionId).Should().BeEquivalentTo("earlier", "new");
        sessionStore.Get("new")!.AwaitsFirstSetup.Should().BeTrue();
        (await PartnerTextsAsync(cache.ProviderCacheOf(earlier))).Should().HaveCount(3);
        (await PartnerTextsAsync(cache.ProviderCacheOf(signingIn))).Should().HaveCount(201);
    }

    [Fact]
    public async Task FinalizeLogin_RepeatImportWithAPageGone_LeavesTheTwoSessionsApart_AndJoinsWholeOnceItIsBack()
    {
        // Arrange — the signing-in session's chat of 201 messages has lost the middle one of its three pages.
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: "1001");
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = FileProvider;
        await ImportAsync(cache.ProviderCacheOf(earlier), TelegramExportJson.Full(PartnerChat(3)));
        await ImportAsync(cache.ProviderCacheOf(signingIn), TelegramExportJson.Full(PartnerChat(201)));
        const string corpusStore = CacheConstants.ProviderCorpusStoreName;
        var middlePage = (await cache.Of(signingIn).GetIds(string.Empty, corpusStore, cancellationToken))
            .Single(id => id.EndsWith($":page:private:{TelegramExportJson.PartnerId}:1", StringComparison.Ordinal));
        var middlePageBytes = (await cache.Of(signingIn).GetRaw(middlePage, corpusStore, cancellationToken))!;
        await cache.Of(signingIn).Delete(middlePage, corpusStore, cancellationToken);
        var earlierMeta = await cache.Of(earlier).GetRaw("meta", corpusStore, cancellationToken);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var userWrapper = new UserWrapper();
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), userWrapper, [new TelegramExportProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", Account("1001", "Olive"), TimeZoneInfo.Utc);
        var sessionsApart = sessionStore.List().Select(session => session.SessionId).ToList();
        var signedInto = userWrapper.User!.SessionId;
        var earlierMetaApart = await cache.Of(earlier).GetRaw("meta", corpusStore, cancellationToken);
        var earlierTexts = await PartnerTextsAsync(cache.ProviderCacheOf(earlier));
        await cache.Of(signingIn).SaveRaw(middlePage, middlePageBytes, corpusStore, cancellationToken);
        var signingInTexts = await PartnerTextsAsync(cache.ProviderCacheOf(signingIn));
        await manager.FinalizeLogin("new", Account("1001", "Olive"), TimeZoneInfo.Utc);

        // Assert
        sessionsApart.Should().BeEquivalentTo("earlier", "new");
        signedInto.Should().Be("new");
        earlierMetaApart.Should().Equal(earlierMeta);
        earlierTexts.Should().HaveCount(3);
        signingInTexts.Should().HaveCount(201);
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        userWrapper.User!.SessionId.Should().Be("earlier");
        (await PartnerTextsAsync(cache.ProviderCacheOf(earlier))).Should().Equal(signingInTexts);
        (await cache.Of(signingIn).GetIds(string.Empty, corpusStore, cancellationToken)).Should().BeEmpty();
    }

    /// <summary>Oldest first, paged as the app pages a chat.</summary>
    private static async Task<List<string?>> PartnerTextsAsync(IConversationProviderCache providerCache)
    {
        var provider = await OpenAsync(providerCache);
        var partner = new DtoInputPeer { Id = TelegramExportJson.PartnerId.ToString(CultureInfo.InvariantCulture), PeerType = DtoInputPeerType.User };
        var texts = new List<string?>();
        for (var offset = 0; ; offset += ProviderLimits.MessagePageSize)
        {
            var page = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = partner, Offset = offset }, TestContext.Current.CancellationToken);
            if (page.Count == 0)
                break;

            texts.AddRange(page.Select(message => message.Text));
        }

        texts.Reverse();
        return texts;
    }

    private static async Task ImportSignalAsync(IConversationProviderCache providerCache, SignalExport export) =>
        await FileImports.ImportedAsync(
            await FileImports.OpenAsync(new SignalDataProvider(providerCache)), new FileImportAuthProvider { Content = new MemoryStream(export.Build()) });

    private static async Task ImportMessengerAsync(IConversationProviderCache providerCache, byte[] archive) =>
        await FileImports.ImportedAsync(
            await FileImports.OpenAsync(new MessengerDataProvider(providerCache)), new FileImportAuthProvider { Content = ZipArchives.Upload(archive) });

    private static async Task ImportInstagramAsync(IConversationProviderCache providerCache, int messages)
    {
        var archive = new InstagramArchive()
            .Chat(InstagramJson.PartnerFolder, MetaJson.Private(InstagramJson.Partner, MetaJson.Conversation(messages, InstagramJson.Partner)))
            .Owner();
        await FileImports.ImportedAsync(
            await FileImports.OpenAsync(new InstagramDataProvider(providerCache)), new FileImportAuthProvider { Content = ZipArchives.Upload(archive.Build()) });
    }

    private static string PartnerChat(int messages) =>
        TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Messages(messages));

    private static string TeamChat(int messages) => TelegramExportJson.Chat("private_group", 3003, "Team", TelegramExportJson.Messages(messages));

    private static Task<TelegramExportDataProvider> OpenAsync(IConversationProviderCache providerCache) =>
        FileImports.OpenAsync(new TelegramExportDataProvider(providerCache));

    private static async Task ImportAsync(IConversationProviderCache providerCache, string json) =>
        await FileImports.ImportedAsync(await OpenAsync(providerCache), new FileImportAuthProvider { Content = TelegramExportJson.Stream(json) });
}

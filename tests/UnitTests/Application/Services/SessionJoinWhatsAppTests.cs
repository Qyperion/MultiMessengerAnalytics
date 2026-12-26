using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.SessionManagerFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SessionJoinWhatsAppTests
{
    [Fact]
    public async Task FinalizeLogin_RepeatImportOfAWhatsAppAccount_JoinsTheAccountsSession_AndAddsTheNewChat()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var ownerId = WhatsAppAccount.IdOfProfile("Ostap");
        var earlier = EarlierSession("earlier", accountId: ownerId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppAsync(cache.ProviderCacheOf(earlier), "Alex", "19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Ostap: hello");
        await ImportWhatsAppAsync(cache.ProviderCacheOf(signingIn), "Daria", "19.11.26, 20:23 - Daria: hey", "19.11.26, 20:24 - Ostap: hi");
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", Account(ownerId, "Ostap"), TimeZoneInfo.Utc, DateTime.UnixEpoch.AddSeconds(1_700_000_005));

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        (await joined.GetUserConversations(cancellationToken)).Dialogs.Select(dialog => dialog.Recipient!.FullName)
            .Should().BeEquivalentTo(["Alex", "Daria"], "a file of one chat adds it to the account's chats, as it would in the account's session");
    }

    [Fact]
    public async Task FinalizeLogin_APhonesFileOfAnAccountWebsFilesBegan_JoinsItsSession_WithTheOwnersMessagesUnderItsId()
    {
        // Arrange — the session began with a Web file, and a phone's file named the account later.
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: WhatsAppAccount.WebOwnerId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), WebChatWithLena, "Lena.zip");
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), PhoneChatOf("Alex", "Ostap"), "Alex.zip");
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), PhoneChatOf("Daria", "Ostap"), "Daria.zip");
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), PhoneChatWithSelf, "Ostap.zip");
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), TimeZoneInfo.Utc);

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        sessionStore.Get("earlier")!.AccountId.Should().Be(WhatsAppAccount.WebOwnerId, "the messages the Web file wrote stay the owner's");
        sessionStore.Get("earlier")!.AccountName.Should().Be("Ostap");
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        var dialogs = (await joined.GetUserConversations(cancellationToken)).Dialogs;
        dialogs.Select(dialog => dialog.Id.Id).Should().Contain(WhatsAppAccount.WebOwnerId, "the chat with oneself is the account's own");
        dialogs.Select(dialog => dialog.Recipient!.FullName).Should().BeEquivalentTo(["Lena", "Alex", "Daria", "Ostap"]);
        (await WhatsAppSendersAsync(joined, "Daria")).Should().BeEquivalentTo([ExportIds.Of("Daria"), WhatsAppAccount.WebOwnerId]);
        (await WhatsAppSendersAsync(joined, "Ostap")).Should().Equal(WhatsAppAccount.WebOwnerId);
        (await joined.GetUserInfo(cancellationToken)).Should().BeEquivalentTo(
            new { Id = new { Id = WhatsAppAccount.WebOwnerId }, FirstName = "Ostap" }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task FinalizeLogin_AWebFileOfAPhonesAccount_JoinsItsSession_AndKeepsTheProfilesName()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: OstapAccountId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), PhoneChatOf("Alex", "Ostap"), "Alex.zip");
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), WebChatWithLena, "Lena.zip");
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), TimeZoneInfo.Utc);

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        sessionStore.Get("earlier")!.AccountId.Should().Be(OstapAccountId);
        sessionStore.Get("earlier")!.AccountName.Should().Be("Ostap", "Web calls the owner by a word for \"you\", which names no account");
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        (await WhatsAppSendersAsync(joined, "Lena")).Should().BeEquivalentTo([ExportIds.Of("Lena"), OstapAccountId]);
        (await joined.GetUserInfo(cancellationToken)).Id.Id.Should().Be(OstapAccountId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FinalizeLogin_AFileOfTheAccountOfASessionThatBeganWithAPickedAuthor_JoinsIt(bool isWebFile)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var pickedId = ExportIds.Of("Ostap");
        var earlier = EarlierSession("earlier", accountId: pickedId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), PhoneGroupOfOstap, "Weekend hike.zip", pick: "Ostap");
        await ImportWhatsAppFileAsync(
            cache.ProviderCacheOf(signingIn), isWebFile ? WebChatWithLena : PhoneChatOf("Lena", "Ostap"), "Lena.zip");
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), TimeZoneInfo.Utc);

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        sessionStore.Get("earlier")!.AccountId.Should().Be(pickedId);
        sessionStore.Get("earlier")!.AccountName.Should().Be("Ostap");
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        (await WhatsAppSendersAsync(joined, "Lena")).Should().BeEquivalentTo([ExportIds.Of("Lena"), pickedId]);
    }

    [Fact]
    public async Task FinalizeLogin_AGroupWhoseAuthorTheUserPicks_JoinsTheSessionOfTheProfileOfThatName()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: OstapAccountId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), PhoneChatOf("Alex", "Ostap"), "Alex.zip");
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), PhoneGroupOfOstap, "Weekend hike.zip", pick: "Ostap");
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), TimeZoneInfo.Utc);

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        var group = (await joined.GetUserConversations(cancellationToken)).Chats.Should().ContainSingle().Subject;
        var messages = await joined.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = group.Id, PeerType = DtoInputPeerType.Chat } }, cancellationToken);
        messages.Single(message => message.Text == "hello").FromId.Should().Be(OstapAccountId);
        (await joined.GetChatRoster(group.Id, cancellationToken)).Users.Select(user => user.Id.Id).Should().Contain(OstapAccountId);
    }

    [Fact]
    public async Task FinalizeLogin_APhonesGroupWhoseAuthorTheUserPicks_NamesASessionOfWebsFilesAlone()
    {
        // A phone calls its owner by the profile's name, so the author picked there is the profile, the first of which names a session of Web's files alone.

        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: WhatsAppAccount.WebOwnerId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), WebChatWithLena, "Lena.zip");
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), PhoneGroupOfOstap, "Weekend hike.zip", pick: "Ostap");
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), TimeZoneInfo.Utc);

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        sessionStore.Get("earlier")!.AccountName.Should().Be("Ostap");
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        (await joined.GetUserInfo(cancellationToken)).Id.Id.Should().Be(WhatsAppAccount.WebOwnerId, "the messages the Web file wrote stay the owner's");
    }

    [Fact]
    public async Task FinalizeLogin_APhonesFileOfAnotherProfile_StartsASessionOfItsOwn()
    {
        // Arrange
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: OstapAccountId);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), PhoneChatOf("Alex", "Ostap"), "Alex.zip");
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), PhoneChatOf("Daria", "Petro"), "Daria.zip");
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), TimeZoneInfo.Utc);

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().BeEquivalentTo(["earlier", "new"]);
        sessionStore.Get("new")!.AccountName.Should().Be("Petro");
    }

    [Theory]
    [InlineData("Ostap")]
    [InlineData("You")]
    public async Task FinalizeLogin_AWhatsAppFileReadInTheSignInPagesZone_JoinsWithItsTimesReadInTheSessionsZone(string owner)
    {
        // Arrange — the session shows UTC; the sign-in page, Kyiv.
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var earlier = EarlierSession("earlier", accountId: OstapAccountId);
        earlier.Preferences[CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(TimeZoneInfo.Utc);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), PhoneChatOf("Alex", "Ostap"), "Alex.zip");
        var file = owner == "You" ? WebChatWithLena : PhoneChatOf("Lena", owner);
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), file, "Lena.zip", zone: TestTimeZones.Kyiv);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), TestTimeZones.Kyiv);

        // Assert
        sessionStore.List().Select(session => session.SessionId).Should().Equal("earlier");
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        var lena = (await joined.GetUserConversations(cancellationToken)).Dialogs.Single(dialog => dialog.Recipient!.FullName == "Lena");
        var messages = await joined.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = lena.Id.Id, PeerType = DtoInputPeerType.User } }, cancellationToken);
        messages.Select(message => (message.Date.Hour, message.Date.Minute)).Should().HaveCount(2)
            .And.OnlyContain(time => time.Hour == 20 && time.Minute >= 21, "the file's times are the device's clock, and the session's is UTC");
        DateTime.SpecifyKind(lena.LastMessageDate!.Value, DateTimeKind.Utc).Should().Be(messages.Max(message => message.Date));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FinalizeLogin_ANewerStretchOfAChat_ReadInAnotherZoneThanTheSessionShows_KeepsWhatCameBeforeIt(bool isOfTheSameRules)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cache = new EncryptedSessionCache();
        var (zone, twin) = TestTimeZones.Twins;
        var signInZone = isOfTheSameRules ? twin : TimeZoneInfo.Utc;
        var earlier = EarlierSession("earlier", accountId: OstapAccountId);
        earlier.Preferences[CustomClaimTypes.Timezone] = TimeZoneClaim.ValueOf(zone);
        var signingIn = SigningIn("new");
        earlier.ProviderName = signingIn.ProviderName = WhatsAppConversationProviderInfo.Name;
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(earlier), PhoneChatByMinute(0, 180), "Alex.zip", zone: zone);
        await ImportWhatsAppFileAsync(cache.ProviderCacheOf(signingIn), PhoneChatByMinute(100, 150), "Alex.zip", zone: signInZone);
        var sessionStore = new InMemorySessionStore(earlier, signingIn);
        var manager = cache.ManagerOver(sessionStore, new RecordingDataProviderCache(), new UserWrapper(), [new WhatsAppProviderFactory()]);

        // Act
        await manager.FinalizeLogin("new", await WhatsAppOwnerAsync(cache.ProviderCacheOf(signingIn)), signInZone);

        // Assert
        var joined = await FileImports.OpenAsync(new WhatsAppDataProvider(cache.ProviderCacheOf(earlier)));
        (await joined.GetUserConversations(cancellationToken)).Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(250);
    }

    private static byte[] PhoneChatByMinute(int first, int count) =>
        WhatsAppFiles.Archive(("WhatsApp Chat with Alex.txt", WhatsAppFiles.Utf8(WhatsAppFiles.Lines(
        [
            .. Enumerable.Range(first, count).Select(minute =>
                $"19.11.26, {10 + (minute / 60)}:{minute % 60:00} - {(minute % 2 == 0 ? "Alex" : "Ostap")}: message {minute}"),
        ]))));

    private static readonly string OstapAccountId = WhatsAppAccount.IdOfProfile("Ostap");

    private static readonly byte[] WebChatWithLena = WhatsAppFiles.WebArchive(
        WhatsAppFiles.Lines("[11/19/26, 8:21:47 PM] Lena: hi", "[11/19/26, 8:21:48 PM] You: hello"), markdown: "# WhatsApp Chat Export: Lena\n");

    private static readonly byte[] PhoneChatWithSelf = WhatsAppFiles.Archive(("WhatsApp Chat with Ostap.txt", WhatsAppFiles.Utf8(WhatsAppFiles.Lines(
        "19.11.26, 20:20 - Messages to yourself are end-to-end encrypted. No one else can read them. Learn more.",
        "19.11.26, 20:21 - Ostap: a note"))));

    private static readonly byte[] PhoneGroupOfOstap = WhatsAppFiles.Archive(("WhatsApp Chat with Weekend hike.txt", WhatsAppFiles.Utf8(WhatsAppFiles.Lines(
        "19.11.26, 20:20 - Ostap created group \"Weekend hike\"",
        "19.11.26, 20:21 - Alex: hi",
        "19.11.26, 20:22 - Ostap: hello",
        "19.11.26, 20:23 - Daria: hey"))));

    private static byte[] PhoneChatOf(string partner, string owner) =>
        WhatsAppFiles.Archive(($"WhatsApp Chat with {partner}.txt", WhatsAppFiles.Utf8(WhatsAppFiles.Lines(
            $"19.11.26, 20:21 - {partner}: hi", $"19.11.26, 20:22 - {owner}: hello"))));

    // A first file signs in; one over a corpus is reviewed and applied, as the account menu's update does.
    private static async Task ImportWhatsAppFileAsync(
        IConversationProviderCache providerCache, byte[] content, string name, string? pick = null, TimeZoneInfo? zone = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = await FileImports.OpenAsync(new WhatsAppDataProvider(providerCache));
        var next = await provider.GetNextAuthProvider(
            new FileImportAuthProvider { Content = ZipArchives.Upload(content), FileName = name, TimeZone = zone ?? TimeZoneInfo.Utc }, cancellationToken);
        next = next switch
        {
            FileImportOwnerAuthProvider question => await provider.GetNextAuthProvider(
                question with { OwnerUserId = question.Authors.Single(author => author.Name == pick).UserId }, cancellationToken),
            FileImportReviewAuthProvider review => await provider.GetNextAuthProvider(review with { Apply = true }, cancellationToken),
            _ => next,
        };
        next.Should().BeOfType<FileImportedAuthProvider>();
    }

    private static async Task<DtoUser> WhatsAppOwnerAsync(IConversationProviderCache providerCache)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var provider = await FileImports.OpenAsync(new WhatsAppDataProvider(providerCache));
        return await provider.GetUserInfo(cancellationToken);
    }

    private static async Task<IReadOnlyList<string>> WhatsAppSendersAsync(WhatsAppDataProvider provider, string partner)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var dialog = (await provider.GetUserConversations(cancellationToken)).Dialogs.Single(dialog => dialog.Recipient?.FullName == partner);
        var messages = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = dialog.Id.Id, PeerType = DtoInputPeerType.User } }, cancellationToken);
        return [.. messages.Select(message => message.FromId).Distinct()];
    }

    private static async Task ImportWhatsAppAsync(IConversationProviderCache providerCache, string chat, params string[] lines)
    {
        var file = new FileImportAuthProvider
        {
            Content = ZipArchives.Upload(WhatsAppFiles.Archive(($"WhatsApp Chat with {chat}.txt", WhatsAppFiles.Utf8(WhatsAppFiles.Lines(lines))))),
            FileName = $"{chat}.zip",
            TimeZone = TimeZoneInfo.Utc,
        };
        await FileImports.ImportedAsync(await FileImports.OpenAsync(new WhatsAppDataProvider(providerCache)), file);
    }
}

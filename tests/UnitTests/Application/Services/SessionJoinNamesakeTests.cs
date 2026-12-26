using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Services.SessionManagerFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

/// <summary>An export of Meta's names its owner by a display name alone, which two accounts can share.</summary>
public sealed class SessionJoinNamesakeTests : IDisposable
{
    private const string Pat = "Pat Partner";
    private const string Mira = "Mira Member";
    private const string Alex = "Alex Fox";

    private readonly EncryptedSessionCache _cache = new();
    private readonly InMemorySessionStore _sessions = new();
    private readonly SessionManager _manager;

    public SessionJoinNamesakeTests()
    {
        _manager = _cache.ManagerOver(
            _sessions, new RecordingDataProviderCache(), new UserWrapper(), [new InstagramProviderFactory(), new MessengerProviderFactory()]);
    }

    public void Dispose() => _cache.Dispose();

    [Theory]
    [InlineData("", "")]
    [InlineData("first.account", "")]
    [InlineData("first.account", "second.account")]
    public async Task InstagramAccountsOfOneName_WithNoChatInCommon_StandSideBySide_EachWithItsChats(string firstUserName, string secondUserName)
    {
        // Act
        await SignInAsync("first", Instagram(firstUserName, Pat));
        await SignInAsync("second", Instagram(secondUserName, Mira));

        // Assert
        _manager.ListResumableSessions().Select(session => session.SessionId).Should().Equal("second", "first");
        (await PartnersOfAsync("first")).Should().Equal(Pat);
        (await PartnersOfAsync("second")).Should().Equal(Mira);
    }

    [Fact]
    public async Task InstagramAccountsOfDifferentUsernames_StandSideBySide_ThoughBothAreInOneGroup()
    {
        // Act
        await SignInAsync("first", Instagram("first.account", Pat).Chat(MetaJson.GroupFolder, Team()));
        await SignInAsync("second", Instagram("second.account", Mira).Chat(MetaJson.GroupFolder, Team()));

        // Assert
        _manager.ListResumableSessions().Should().HaveCount(2);
        (await PartnersOfAsync("first")).Should().Equal(Pat);
    }

    [Fact]
    public async Task InstagramAccountsOfOneName_WhoseOnlyChatInCommonIsTheOneWithOneself_StandSideBySide()
    {
        // Act
        await SignInAsync("first", Instagram(userName: "", Pat).Chat(MetaJson.SelfFolder, OwnChat()));
        await SignInAsync("second", Instagram(userName: "", Mira).Chat(MetaJson.SelfFolder, OwnChat()));

        // Assert
        _manager.ListResumableSessions().Should().HaveCount(2);
    }

    [Theory]
    [InlineData("first.account", "First.Account", Mira)]
    [InlineData("", "", Pat)]
    [InlineData("first.account", "", Pat)]
    public async Task ARepeatImportOfAnInstagramAccount_JoinsItsSession(string userName, string userNameAgain, string partnerAgain)
    {
        // Act
        await SignInAsync("first", Instagram(userName, Pat));
        await SignInAsync("again", Instagram(userNameAgain, partnerAgain, Alex));

        // Assert
        _sessions.List().Select(session => session.SessionId).Should().Equal("first");
        (await PartnersOfAsync("first")).Should().BeEquivalentTo(partnerAgain, Alex);
    }

    [Theory]
    [InlineData(MessengerExportParts.Export)]
    [InlineData(MessengerExportParts.SecureStorage)]
    public async Task MessengerAccountsOfOneName_WithNoChatInCommonInAPart_StandSideBySide(int part)
    {
        // Act
        await SignInAsync("first", Messenger(part, Pat));
        await SignInAsync("second", Messenger(part, Mira));

        // Assert
        _manager.ListResumableSessions().Should().HaveCount(2);
        (await PartnersOfAsync("first")).Should().Equal(Pat);
        (await PartnersOfAsync("second")).Should().Equal(Mira);
    }

    [Theory]
    [InlineData(MessengerExportParts.Export)]
    [InlineData(MessengerExportParts.SecureStorage)]
    public async Task ARepeatImportOfAMessengerPart_JoinsItsSession(int part)
    {
        // Act
        await SignInAsync("first", Messenger(part, Pat));
        await SignInAsync("again", Messenger(part, Pat, Mira));

        // Assert
        _sessions.List().Select(session => session.SessionId).Should().Equal("first");
        (await PartnersOfAsync("first")).Should().BeEquivalentTo(Pat, Mira);
    }

    [Fact]
    public async Task MessengerPartsWithNoChatInCommon_StillMakeOneAccount_AsNothingTellsThemApart()
    {
        // Act
        await SignInAsync("first", Messenger(MessengerExportParts.Export, Pat));
        await SignInAsync("again", Messenger(MessengerExportParts.SecureStorage, Mira));

        // Assert
        _sessions.List().Select(session => session.SessionId).Should().Equal("first");
        (await PartnersOfAsync("first")).Should().BeEquivalentTo(Pat, Mira);
    }

    [Theory]
    [InlineData("first", Pat)]
    [InlineData("second", Mira)]
    public async Task AThirdImport_JoinsTheOneOfTwoNamesakesItIsOf_WhicheverWasUsedLast(string expected, string partner)
    {
        // Arrange
        await SignInAsync("first", Instagram(userName: "", Pat));
        await SignInAsync("second", Instagram(userName: "", Mira));

        // Act
        await SignInAsync("third", Instagram(userName: "", partner, Alex));

        // Assert
        _manager.ListResumableSessions().Select(session => session.SessionId).Should().BeEquivalentTo("first", "second");
        (await PartnersOfAsync(expected)).Should().BeEquivalentTo(partner, Alex);
    }

    [Fact]
    public async Task ANamesakeWhoseImportFailsToJoinItsSession_LeavesOneRowForItself_AndOneForTheOther()
    {
        // Arrange
        await SignInAsync("first", Instagram(userName: "", Pat));
        await SignInAsync("second", Instagram(userName: "", Mira));

        // Act
        await SignInAsync("again", Instagram(userName: "", Mira, Alex), beforeTheJoin: () => _cache.FailTheEncryptionAfter(successfulOnes: 0));

        // Assert
        _sessions.List().Should().HaveCount(3);
        _manager.ListResumableSessions().Select(session => session.SessionId).Should().Equal("again", "first");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnImportOverASessionWhoseChatsCanNoLongerBeRead_JoinsIt_ByTheName(bool isKeyLost)
    {
        // Arrange
        await SignInAsync("first", Instagram(userName: "", Pat));
        if (isKeyLost)
            _sessions.Get("first")!.IsKeyLost = true;
        else
            await StoreAsOfAnotherSchemaAsync("first");

        // Act
        await SignInAsync("again", Instagram(userName: "", Mira));

        // Assert
        _sessions.List().Select(session => session.SessionId).Should().Equal("first");
        (await PartnersOfAsync("first")).Should().Equal(Mira);
    }

    [Fact]
    public async Task ASessionThatCannotBeCompared_StaysAsItWas_BesideTheNewOne()
    {
        // Arrange
        await SignInAsync("first", Instagram(userName: "", Pat));
        await _cache.ProviderCacheOf(_sessions.Get("first")!).DeleteData(ExportCorpusKeys.Conversations, TestContext.Current.CancellationToken);

        // Act
        await SignInAsync("again", Instagram(userName: "", Pat));

        // Assert
        _manager.ListResumableSessions().Select(session => session.SessionId).Should().Equal("again", "first");
    }

    [Fact]
    public async Task TheUsername_StaysWithTheSession_WhenALaterFileDoesNotTellIt()
    {
        // Act
        await SignInAsync("first", Instagram("first.account", Pat));
        await SignInAsync("again", Instagram(userName: "", Pat));

        // Assert
        _sessions.Get("first")!.UserName.Should().Be("first.account");
    }

    private static InstagramArchive Instagram(string userName, params string[] partners) => partners
        .Aggregate(new InstagramArchive(), (archive, partner) => archive.Chat(FolderOf(partner), ChatWith(partner)))
        .Owner(username: userName);

    private static byte[] Messenger(int part, params string[] partners) => part == MessengerExportParts.Export
        ? partners.Aggregate(new MessengerExportArchive(), (archive, partner) => archive.Chat(FolderOf(partner), ChatWith(partner))).Build()
        : partners.Aggregate(new SecureStorageArchive(), (archive, partner) => archive.Chat($"{partner}_1", SecureStorageJson.Thread(
            $"{partner}_1", [MetaJson.Owner, partner], SecureStorageJson.Message(partner, MetaJson.FirstTimestampMs, text: "hi")))).Build();

    // The number a folder's name ends with is the chat's id.
    private static string FolderOf(string partner) => partner switch
    {
        Pat => "patpartner_1000000000000001",
        Mira => "miramember_1000000000000002",
        _ => "alexfox_1000000000000003",
    };

    private static string ChatWith(string partner) => MetaJson.Private(partner, MetaJson.Conversation(2, partner));

    private static string Team() => MetaJson.Group("Team", [MetaJson.Owner, Pat, Mira], MetaJson.Conversation(2, Pat));

    private static string OwnChat() => MetaJson.Thread(
        MetaJson.Owner, [MetaJson.Owner], [MetaJson.Message(MetaJson.Owner, MetaJson.FirstTimestampMs, "a note")]);

    private Task SignInAsync(string sessionId, InstagramArchive archive, Action? beforeTheJoin = null) =>
        SignInAsync(sessionId, InstagramConversationProviderInfo.Name, archive.Build(), beforeTheJoin);

    private Task SignInAsync(string sessionId, byte[] messengerArchive) =>
        SignInAsync(sessionId, MessengerConversationProviderInfo.Name, messengerArchive);

    private async Task SignInAsync(string sessionId, string providerName, byte[] archive, Action? beforeTheJoin = null)
    {
        var session = SigningIn(sessionId);
        session.ProviderName = providerName;
        _sessions.Upsert(session);
        var provider = await OpenAsync(session);
        var imported = await provider.GetNextAuthProvider(
            new FileImportAuthProvider { Content = ZipArchives.Upload(archive) }, TestContext.Current.CancellationToken);
        imported.Should().BeOfType<FileImportedAuthProvider>();
        beforeTheJoin?.Invoke();
        await _manager.FinalizeLogin(sessionId, await provider.GetUserInfo(TestContext.Current.CancellationToken), TimeZoneInfo.Utc);
    }

    private Task<IDataProvider> OpenAsync(SessionInfo session)
    {
        IDataProviderFactory factory = session.ProviderName == InstagramConversationProviderInfo.Name ? new InstagramProviderFactory() : new MessengerProviderFactory();
        return factory.Create(session.SessionId, _cache.ProviderCacheOf(session), TestContext.Current.CancellationToken);
    }

    private async Task<IEnumerable<string?>> PartnersOfAsync(string sessionId)
    {
        var provider = await OpenAsync(_sessions.Get(sessionId)!);
        var conversations = await provider.GetUserConversations(TestContext.Current.CancellationToken);
        return conversations.Dialogs.Select(dialog => dialog.Recipient?.FullName);
    }

    private async Task StoreAsOfAnotherSchemaAsync(string sessionId)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = _cache.ProviderCacheOf(_sessions.Get(sessionId)!);
        var meta = (await new ExportCorpusStore(cache).ReadMetaAsync(cancellationToken))!;
        await cache.SetData(
            [(ExportCorpusKeys.Meta, ExportCorpusWriter.Serialize(meta with { SchemaVersion = ExportCorpusMeta.CurrentSchemaVersion + 1 }))], cancellationToken);
    }
}

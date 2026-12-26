using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger.MessengerJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;

/// <summary>The two archives of an account as the two parts of one export: the chat a part of the regular export began
/// is the chat its part in secure storage goes on with.</summary>
public class MessengerPartsTests
{
    private const string Cutover = "e2ee_cutover";

    private static readonly string OwnerId = MetaPeople.IdOf(Owner);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>The partner's chat began before it was encrypted, and a chat with someone else never was.</summary>
    private static byte[] Export() => new MessengerExportArchive()
        .Chat(PartnerFolder, Private(Partner, Conversation(3, Partner)), box: Cutover)
        .Chat(OtherFolder, Private(Other, Conversation(2, Other)))
        .Build();

    /// <summary>The partner's chat goes on after the export's part of it ends, and the owner wrote to themself.</summary>
    private static byte[] SecureStorage(params (string ThreadName, string Json)[] more)
    {
        var archive = new SecureStorageArchive()
            .Chat($"{Partner}_2", SecureStorageJson.Thread($"{Partner}_2", [Owner, Partner],
                SecureStorageJson.Message(Partner, FirstTimestampMs + 60_000, text: "later", reactions: [(Owner, "👍")]),
                SecureStorageJson.Message(Owner, FirstTimestampMs + 61_000, text: "much later", reactions: [(Partner, "❤️")])))
            .Chat($"{Owner}_1", SecureStorageJson.Thread($"{Owner}_1", [Owner, Owner], SecureStorageJson.Message(Owner, FirstTimestampMs, text: "note")));
        foreach (var (threadName, json) in more)
            archive.Chat(threadName, json);

        return archive.Build();
    }

    private static FileImportAuthProvider File(byte[] archive) => new() { Content = new MemoryStream(archive) };

    private static async Task<IDataProvider> SignedInAsync(RecordingConversationProviderCache cache, byte[] first, byte[] second)
    {
        var provider = await new MessengerProviderFactory().Create("session", cache, Cancellation);
        (await provider.GetNextAuthProvider(File(first), Cancellation)).Should().BeOfType<FileImportedAuthProvider>();
        var review = (await provider.GetNextAuthProvider(File(second), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        (await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation)).Should().BeOfType<FileImportedAuthProvider>();
        return provider;
    }

    private static async Task<List<DtoMessage>> MessagesAsync(IDataProvider provider, string dialogId)
    {
        var peer = new DtoInputPeer { Id = dialogId, PeerType = DtoInputPeerType.User };
        var messages = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = peer }, Cancellation);
        return [.. messages.Reverse()];
    }

    private static async Task<List<(string Id, int? Count)>> DialogsAsync(IDataProvider provider) =>
        [.. (await provider.GetUserConversations(Cancellation)).Dialogs.Select(dialog => (dialog.Id.Id, dialog.MessagesCount))];

    [Fact]
    public async Task SecureStorageAfterTheExport_GoesOnWithTheChatItBegan_ThePartnerOneAndTheSame()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();

        // Act
        var provider = await SignedInAsync(cache, Export(), SecureStorage());

        // Assert
        (await DialogsAsync(provider)).Should().Equal((PartnerChatId, 5), (OtherChatId, 2), (OwnerId, 1));
        var messages = await MessagesAsync(provider, PartnerChatId);
        messages.Select(message => message.Text).Should().Equal("message 0", "message 1", "message 2", "later", "much later");
        messages.Select(message => message.FromId).Should().Equal(OwnerId, PartnerChatId, OwnerId, PartnerChatId, OwnerId);
        messages[^1].Reactions!.Single().ReactorUserIds.Should().Equal(PartnerChatId);
        messages[^2].Reactions!.Single().ReactorUserIds.Should().Equal(OwnerId);
        var summary = (await new ExportCorpusStore(cache).ReadMetaAsync(Cancellation))!.Summary;
        summary.Should().BeEquivalentTo(new { Parts = new[] { 1, 2 }, JoinedChats = 1, HasSavedMessages = true, PrivateChats = 2 });
    }

    [Fact]
    public async Task TheExportAfterSecureStorage_GivesTheSameChats()
    {
        // Arrange
        var inOrder = await SignedInAsync(new RecordingConversationProviderCache(), Export(), SecureStorage());

        // Act
        var reversed = await SignedInAsync(new RecordingConversationProviderCache(), SecureStorage(), Export());

        // Assert
        (await DialogsAsync(reversed)).Should().BeEquivalentTo(await DialogsAsync(inOrder));
        (await MessagesAsync(reversed, PartnerChatId)).Select(message => (message.FromId, message.Text))
            .Should().Equal((await MessagesAsync(inOrder, PartnerChatId)).Select(message => (message.FromId, message.Text)));
    }

    [Fact]
    public async Task ChatWithOneselfInBothParts_IsOneChat()
    {
        // Arrange
        var export = new MessengerExportArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat(SelfFolder, Thread(Owner, [Owner], [Message(Owner, FirstTimestampMs - 1000, "an older note")]))
            .Build();

        // Act
        var provider = await SignedInAsync(new RecordingConversationProviderCache(), export, SecureStorage());

        // Assert
        (await MessagesAsync(provider, OwnerId)).Select(message => message.Text).Should().Equal("an older note", "note");
    }

    [Fact]
    public async Task ChatOfSecureStorageWithNoPartInTheExport_StaysAChatOfItsOwn()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var stranger = ("Sam Stranger_4", SecureStorageJson.Thread(
            "Sam Stranger_4", [Owner, "Sam Stranger"], SecureStorageJson.Message("Sam Stranger", FirstTimestampMs, text: "hi")));

        // Act
        var provider = await SignedInAsync(cache, Export(), SecureStorage(stranger));

        // Assert
        (await DialogsAsync(provider)).Select(dialog => dialog.Id).Should().Contain(MetaPeople.IdOf("Sam Stranger"));
    }
}

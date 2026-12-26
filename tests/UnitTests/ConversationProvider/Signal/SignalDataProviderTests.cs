using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal.SignalExport;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;

public class SignalDataProviderTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static FileImportAuthProvider File(SignalExport export) => File(export.Build());

    private static FileImportAuthProvider File(byte[] content) => new() { Content = ZipArchives.Upload(content) };

    private static Task<SignalDataProvider> OpenAsync(RecordingConversationProviderCache? cache = null) =>
        FileImports.OpenAsync(new SignalDataProvider(cache ?? new RecordingConversationProviderCache()));

    private static async Task<FileImportRejectedException> RejectionAsync(byte[] content) =>
        await FileImports.RejectionAsync(await OpenAsync(), File(content));

    [Fact]
    public void TheProvider_IsOfferedAsAFileToImport_NotAsAnAccountToSignInTo()
    {
        // Act
        var info = new SignalConversationProvider().GetConversationProviderInfo();

        // Assert
        info.ProviderName.Should().Be("Signal export");
        info.MessengerName.Should().Be("Signal");
        info.ImageSrc.Should().StartWith("data:image/png;base64,", "the first screen of sign-in shows the messenger's logo");
        info.ImportsFile.Should().BeTrue();
        info.AcceptsOwnApiCredentials.Should().BeFalse();
        info.ImportGuide!.Extensions.Should().Equal(".jsonl");
        info.ImportGuide.Ways.Should().BeEmpty("the export is one file");
        info.ImportGuide.Places.Select(place => place.Title).Should().Equal("Computer", "Android", "iPhone");
    }

    [Fact]
    public async Task Profile_TheFileCanBeAskedForNothingMore_AndNamesItsSource()
    {
        // Act
        var profile = (await OpenAsync()).Profile;

        // Assert
        profile.SourceName.Should().Be("A Signal export");
        profile.Capabilities.Should().Be(ProviderCapabilities.None);
        profile.ConversationKinds.Should().Be(ConversationKinds.Private | ConversationKinds.Groups);
        profile.MessengerName.Should().Be("Signal");
        profile.OwnChatName.Should().Be("Note to Self");
        profile.CustomReactionEmoji.Should().BeNull("a reaction is a plain emoji");
        profile.UnattributedReactions.Should().BeNull("every reaction names who left it");
        profile.OwnNotes.Keys.Should().BeEquivalentTo([ProviderData.Albums, ProviderData.Forwards]);
        profile.OwnNotes.Keys.Should().OnlyContain(kind => !profile.Data.HasFlag(kind), "a note is about a kind of data the provider lacks");
    }

    [Fact]
    public async Task GetNextAuthProvider_AFile_IsImportedAtOnce_AsTheAccountItNames()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var imported = (await provider.GetNextAuthProvider(File(EveryKindOfMessage()), Cancellation)).Should().BeOfType<FileImportedAuthProvider>().Subject;
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        imported.Summary.PrivateChats.Should().Be(2);
        imported.Summary.Groups.Should().Be(1);
        imported.Summary.Messages.Should().Be(9, "Daria leaving the group is no one's message");
        owner.Id.Id.Should().Be(OwnerId);
        owner.FullName.Should().Be(Owner);
    }

    [Fact]
    public async Task GetNextAuthProvider_TheSameFileAgain_ChangesNothing()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(EveryKindOfMessage()));

        // Act
        var review = (await provider.GetNextAuthProvider(File(EveryKindOfMessage()), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;

        // Assert
        review.Changes.Added.Should().BeEmpty();
        review.Changes.Updated.Should().BeEmpty();
        review.Changes.Removed.Should().BeEmpty();
        review.Changes.Unchanged.Should().Be(3);
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileWhereOnlyAContactsNameChanged_UpdatesThatChat_WhoseNameApplyTakes()
    {
        // Arrange
        static SignalExport WithAlexNamed(string given) => new SignalExport()
            .Account()
            .Self()
            .Contact(AlexRecipient, AlexAci, given, "Brook")
            .Chat(AlexChat, AlexRecipient)
            .Text(AlexChat, AlexRecipient, FirstSentMs, "hi");
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(WithAlexNamed("Alex")));

        // Act
        var review = (await provider.GetNextAuthProvider(File(WithAlexNamed("Sasha")), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        review.Changes.Updated.Select(chat => chat.Name).Should().Equal("Sasha Brook");
        review.Changes.Unchanged.Should().Be(0);
        (await provider.GetUserConversations(Cancellation)).Dialogs.Single().Recipient!.FullName.Should().Be("Sasha Brook");
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileOfAnotherAccount_IsTurnedDownWithItsName()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(EveryKindOfMessage()));
        var stranger = new SignalExport().Account("Sam", "Stranger").Self().Contact(AlexRecipient, AlexAci, "Alex")
            .Chat(AlexChat, AlexRecipient).Text(AlexChat, AlexRecipient, FirstSentMs, "hi");

        // Act
        var reading = () => provider.GetNextAuthProvider(File(stranger), Cancellation);

        // Assert
        var rejection = (await reading.Should().ThrowAsync<FileImportRejectedException>()).Which;
        rejection.Reason.Should().Be(FileImportRejection.AnotherAccount);
        rejection.AccountName.Should().Be("Sam Stranger");
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileThatIsNoText_IsTakenForAnEncryptedBackup()
    {
        // Arrange
        byte[] backup = [0x00, 0x00, 0x01, 0x2A, 0x0A, 0x20, .. Enumerable.Range(0, 2000).Select(index => (byte)((index * 37) + 11))];

        // Act
        var rejection = await RejectionAsync(backup);

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.OtherExportFormat);
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileOfInvalidUtf8_IsNoText()
    {
        // Arrange
        byte[] latin1 = [.. Enumerable.Repeat((byte)0xE9, 40), (byte)'\n'];

        // Act
        var rejection = await RejectionAsync(latin1);

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.OtherExportFormat);
    }

    [Theory]
    [InlineData("""{"version":1}""", FileImportRejection.UnknownContent)]
    [InlineData("""{"about":"Here is the data you requested.","chats":{"list":[]}}""", FileImportRejection.UnknownContent)]
    [InlineData("Chat with Alex, 2026", FileImportRejection.WrongFileType)]
    public async Task GetNextAuthProvider_TextThatIsNotTheExport_IsTurnedDownForWhatItIs(string content, FileImportRejection expected)
    {
        // Act
        var rejection = await RejectionAsync(Encoding.UTF8.GetBytes(content + "\n"));

        // Assert
        rejection.Reason.Should().Be(expected);
    }

    [Fact]
    public async Task GetNextAuthProvider_ACharacterCutAtTheEndOfTheBytesLookedAt_IsStillText()
    {
        // Arrange: the owner's name runs past the first kilobyte, with a two-byte character across its end.
        const int LookedAtBytes = 1024;
        const string NameStart = "{\"account\":{\"givenName\":\"";
        var bytesBeforeName = Encoding.UTF8.GetByteCount(Header) + 1 + NameStart.Length;
        var name = new string('a', LookedAtBytes - 1 - bytesBeforeName) + "é";
        var export = new SignalExport().Line($$$"""{"account":{"givenName":"{{{name}}}","familyName":"Testovyi"}}""").Self()
            .Contact(AlexRecipient, AlexAci, "Alex").Chat(AlexChat, AlexRecipient).Text(AlexChat, AlexRecipient, FirstSentMs, "hi");
        var content = export.Build();

        // Act
        var imported = await (await OpenAsync()).GetNextAuthProvider(File(content), Cancellation);

        // Assert
        content[LookedAtBytes - 1].Should().Be(0xC3, "the first byte of the character is the last one looked at");
        imported.Should().BeOfType<FileImportedAuthProvider>();
    }

    [Fact]
    public async Task JoinAsync_RepeatSignInWithANewerFile_BringsItsMessagesIntoTheEarlierSession()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        var signingIn = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(File(EveryKindOfMessage()), Cancellation);
        await (await OpenAsync(signingIn)).GetNextAuthProvider(File(EveryKindOfMessage().Text(DariaChat, SelfRecipient, FirstSentMs + 9000, "later")), Cancellation);

        // Act
        await new SignalProviderFactory().JoinAsync(signingIn, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        var joined = await (await OpenAsync(earlier)).GetUserConversations(Cancellation);
        joined.Dialogs.Single(dialog => dialog.Id.Id == DariaId).MessagesCount.Should().Be(2);
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;

public class MessengerDataProviderTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static FileImportAuthProvider File(byte[] archive) => new() { Content = ZipArchives.Upload(archive) };

    private static Task<MessengerDataProvider> OpenAsync(RecordingConversationProviderCache? cache = null) =>
        FileImports.OpenAsync(new MessengerDataProvider(cache ?? new RecordingConversationProviderCache()));

    [Fact]
    public void TheProvider_IsOfferedAsArchivesToImport_NotAsAnAccountToSignInTo()
    {
        // Act
        var info = new MessengerConversationProvider().GetConversationProviderInfo();

        // Assert
        info.ProviderName.Should().Be("Messenger export");
        info.MessengerName.Should().Be("Facebook Messenger");
        info.ImageSrc.Should().StartWith("data:image/png;base64,", "the first screen of sign-in shows the messenger's logo");
        info.ImportsFile.Should().BeTrue();
        info.AcceptsOwnApiCredentials.Should().BeFalse();
        info.ImportGuide!.Extensions.Should().Equal(".zip");
    }

    [Fact]
    public async Task Profile_TheArchivesCanBeAskedForNothingMore_AndNameTheirSource()
    {
        // Act
        var profile = (await OpenAsync()).Profile;

        // Assert
        profile.SourceName.Should().Be("A Messenger export");
        profile.Capabilities.Should().Be(ProviderCapabilities.None);
        profile.Data.Should().Be(ProviderData.CallDurations | ProviderData.Reactions | ProviderData.Seconds | ProviderData.Calls);
        profile.ConversationKinds.Should().Be(ConversationKinds.Private | ConversationKinds.Groups);
        profile.MessengerName.Should().Be("Facebook Messenger");
        profile.OwnChatName.Should().Be("Your own chat");
        profile.UnattributedReactions.Should().BeNull("every reaction in either archive names who left it");
    }

    [Fact]
    public async Task Profile_SaysInItsOwnWordsWhatTheGeneralSentencesWouldGetWrong()
    {
        // Act
        var profile = (await OpenAsync()).Profile;

        // Assert
        profile.OwnNotes.Keys.Should().BeEquivalentTo([ProviderData.Roster, ProviderData.CallKinds, ProviderData.Albums]);
        profile.OwnNotes.Values.Should().OnlyContain(note => note.Contains("Messenger export", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetNextAuthProvider_TheSecondArchiveAfterTheFirst_JoinsTheChatTheyShare_AndSaysBothPartsAreIn()
    {
        // Arrange
        var provider = await OpenAsync();
        var first = (await provider.GetNextAuthProvider(File(MessengerArchives.EveryKindOfExportMessage()), Cancellation)).Should().BeOfType<FileImportedAuthProvider>().Subject;

        // Act
        var review = (await provider.GetNextAuthProvider(File(MessengerArchives.EveryKindOfSecureStorageMessage()), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        var applied = (await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation)).Should().BeOfType<FileImportedAuthProvider>().Subject;

        // Assert
        first.Summary.Parts.Should().Equal(MessengerExportParts.Export);
        applied.Summary.Parts.Should().Equal(MessengerExportParts.Export, MessengerExportParts.SecureStorage);
        applied.Summary.JoinedChats.Should().Be(2, "the chat with the partner and the group went on in secure storage");
        review.Changes.Updated.Should().HaveCount(2);
        review.Changes.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUserInfo_AfterAnImport_IsTheOwnerTheChatsShare()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(MessengerArchives.EveryKindOfExportMessage()));

        // Act
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        owner.Id.Id.Should().Be(MetaPeople.IdOf(Owner));
        owner.FullName.Should().Be(Owner);
    }

    [Fact]
    public async Task JoinAsync_RepeatSignInWithTheOtherArchive_KeepsTheEarlierPart()
    {
        // Arrange
        var earlier = new RecordingConversationProviderCache();
        var signingIn = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(File(MessengerArchives.EveryKindOfExportMessage()), Cancellation);
        await (await OpenAsync(signingIn)).GetNextAuthProvider(File(MessengerArchives.EveryKindOfSecureStorageMessage()), Cancellation);

        // Act
        await new MessengerProviderFactory().JoinAsync(signingIn, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        var joined = await (await OpenAsync(earlier)).GetUserConversations(Cancellation);
        joined.Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(18, "ten messages of the export and eight of secure storage");
    }
}

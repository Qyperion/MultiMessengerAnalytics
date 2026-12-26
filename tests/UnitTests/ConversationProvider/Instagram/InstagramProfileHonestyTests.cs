using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram.InstagramJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram;

public class InstagramProfileHonestyTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static Task<InstagramDataProvider> OpenAsync() => FileImports.OpenAsync(new InstagramDataProvider(new RecordingConversationProviderCache()));

    private static async Task<InstagramDataProvider> ImportedAsync(InstagramArchive archive) =>
        await FileImports.ImportedAsync(await OpenAsync(), new FileImportAuthProvider { Content = ZipArchives.Upload(archive.Build()) });

    [Fact]
    public async Task TheMessagesOfAnArchive_CarryExactlyTheKindsItsProviderLists()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var (messages, _) = await ReadChatAsync(
            Message(Owner, At(0), "see https://example.org #tag @pat", $"\"reactions\": [ {Reaction("😂", Partner)} ]"),
            Message(Partner, At(1), "Audio call ended", "\"call_duration\": 59"),
            Message(Owner, At(1), "Video chat ended", "\"call_duration\": 600"),
            Message(Owner, At(2), OwnUkrainianLine, """ "photos": [ { "uri": "a" }, { "uri": "b" } ] """),
            Message(Partner, At(3), PartnersUkrainianLine, Share(Reel)));
        var (groupMessages, _) = await ReadGroupAsync(Message(Partner, At(0), "hi all"), Message("Mira Member", At(1), "Mira Member left the group."));
        messages.AddRange(groupMessages);

        // Assert
        messages.Should().Contain(message => message.Call.Type != DtoCallType.None, "the archive holds a call");
        messages.Should().Contain(message => message.Media.Type == DtoMediaType.SharedReel, "the archive holds a shared reel");
        ProviderDataEvidence.ShouldMatch(provider.Profile, messages);
    }

    [Fact]
    public async Task TheMediaOfAnArchive_IsExactlyWhatItsProviderLists()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var (messages, _) = await ReadChatAsync(
            Message(Owner, At(0), extra: """ "photos": [ { "uri": "a" } ] """),
            Message(Owner, At(1), extra: """ "videos": [ { "uri": "a" } ] """),
            Message(Owner, At(2), extra: """ "audio_files": [ { "uri": "a" } ] """),
            Message(Owner, At(3), extra: """ "gifs": [ { "uri": "a" } ] """),
            Message(Owner, At(3), extra: """ "sticker": { "uri": "a" } """),
            Message(Partner, At(4), extra: Share("https://example.org/article")),
            Message(Partner, At(5), extra: Share("https://www.instagram.com/poster.name", """ "profile_share_username": "poster.name" """)),
            Message(Partner, At(6)),
            Message(Partner, At(7), extra: Share(Reel)),
            Message(Partner, At(8), extra: Share("https://www.instagram.com/p/AbC123/")),
            Message(Partner, At(9), extra: Share("https://www.instagram.com/stories/poster.name/123/")));

        // Assert
        messages.Select(message => message.Media.Type).Should().BeEquivalentTo(provider.Profile.MediaTypes);
    }

    [Fact]
    public async Task TheChatsOfAnArchive_GiveNoContactsOfOtherPeople()
    {
        // Arrange
        var provider = await ImportedAsync(new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner, Conversation(3, Partner)))
            .Chat(SelfFolder, Thread(Owner, [Owner], [Message(Owner, FirstTimestampMs + 9000, "a note to myself")]))
            .Owner());

        // Act
        var dialogs = (await provider.GetUserConversations(Cancellation)).Dialogs;

        // Assert
        ProviderDataEvidence.InContacts(dialogs, MetaPeople.IdOf(Owner)).Should().BeFalse();
        provider.Profile.Data.Should().NotHaveFlag(ProviderData.PeopleContacts);
    }
}

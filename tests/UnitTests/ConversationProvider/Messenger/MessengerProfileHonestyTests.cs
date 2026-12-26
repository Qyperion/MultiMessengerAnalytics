using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;

public class MessengerProfileHonestyTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static FileImportAuthProvider File(byte[] archive) => new() { Content = ZipArchives.Upload(archive) };

    private static Task<MessengerDataProvider> OpenAsync() => FileImports.OpenAsync(new MessengerDataProvider(new RecordingConversationProviderCache()));

    [Fact]
    public async Task TheMessagesOfBothArchives_CarryExactlyTheKindsItsProviderLists()
    {
        // Arrange
        var profile = (await OpenAsync()).Profile;
        var export = new RecordingCorpusSink();
        var secureStorage = new RecordingCorpusSink();

        // Act
        await MessengerArchives.ReadAsync(MessengerArchives.EveryKindOfExportMessage(), export);
        await MessengerArchives.ReadAsync(MessengerArchives.EveryKindOfSecureStorageMessage(), secureStorage);
        List<DtoMessage> messages = [.. export.Started.Concat(secureStorage.Started).SelectMany(conversation => conversation.Messages)];

        // Assert
        messages.Should().Contain(message => message.Call.Type != DtoCallType.None, "the export holds a call");
        messages.Should().Contain(message => message.Media.Type == DtoMediaType.Sticker, "secure storage holds a sticker");
        ProviderDataEvidence.ShouldMatch(profile, messages);
        ProviderDataEvidence.ShouldListTheMediaOf(profile, messages);
    }

    [Fact]
    public async Task TheMemberListOfAGroup_HasNoJoinDatesInvitersOrRanks_AsItsProviderSays()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(MessengerArchives.EveryKindOfExportMessage()));

        // Act
        var roster = await provider.GetChatRoster(GroupChatId, Cancellation);

        // Assert
        roster.Users.Should().NotBeEmpty("a group's members are listed");
        ProviderDataEvidence.InRoster(roster.Participants).Should().Be(provider.Profile.Data.HasFlag(ProviderData.Roster));
        ProviderDataEvidence.InRosterJoins(roster.Participants).Should().Be(provider.Profile.Data.HasFlag(ProviderData.RosterJoins));
    }

    [Fact]
    public async Task TheChatsOfBothArchives_GiveNoContactsOfOtherPeople()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(MessengerArchives.EveryKindOfExportMessage()));
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(File(MessengerArchives.EveryKindOfSecureStorageMessage()), Cancellation))!;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Act
        var dialogs = (await provider.GetUserConversations(Cancellation)).Dialogs;

        // Assert
        ProviderDataEvidence.InContacts(dialogs, MetaPeople.IdOf(Owner)).Should().BeFalse();
        provider.Profile.Data.Should().NotHaveFlag(ProviderData.PeopleContacts);
    }
}

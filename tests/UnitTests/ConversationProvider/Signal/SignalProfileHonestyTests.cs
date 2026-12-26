using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal.SignalExport;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;

public class SignalProfileHonestyTests
{
    private static readonly string TeamId = ExportIds.Of("Team");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static FileImportAuthProvider File(SignalExport export) => new() { Content = ZipArchives.Upload(export.Build()) };

    private static Task<SignalDataProvider> OpenAsync() => FileImports.OpenAsync(new SignalDataProvider(new RecordingConversationProviderCache()));

    [Fact]
    public async Task TheMessagesOfTheFile_CarryExactlyTheKindsItsProviderLists()
    {
        // Arrange
        var profile = (await OpenAsync()).Profile;
        var sink = new RecordingCorpusSink();

        // Act
        await EveryKindOfMessage().ReadAsync(sink);
        List<DtoMessage> messages = [.. sink.Started.SelectMany(conversation => conversation.Messages)];

        // Assert
        messages.Should().ContainSingle(message => message.Media.Type == DtoMediaType.Photo, "two photos sent together are one message");
        ProviderDataEvidence.ShouldMatch(profile, messages);
        ProviderDataEvidence.ShouldListTheMediaOf(profile, messages);
    }

    [Fact]
    public async Task TheMemberListOfAGroup_HoldsEveryMemberWithTheirRank()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(EveryKindOfMessage()));

        // Act
        var roster = await provider.GetChatRoster(TeamId, Cancellation);

        // Assert
        roster.Participants.Select(participant => (participant.UserId, participant.Rank)).Should().BeEquivalentTo(
        [
            (OwnerId, DtoChatParticipantRank.Admin),
            (AlexId, DtoChatParticipantRank.Member),
            (DariaId, DtoChatParticipantRank.Member),
        ]);
        roster.Participants.Should().OnlyContain(participant => participant.JoinedDate == null && participant.InviterUserId == null);
        ProviderDataEvidence.InRoster(roster.Participants).Should().Be(provider.Profile.Data.HasFlag(ProviderData.Roster));
        provider.Profile.Data.Should().NotHaveFlag(ProviderData.RosterJoins, "a join is dated only where the history shows it");
    }

    [Fact]
    public async Task TheChats_GiveTheContactsOfOtherPeople_AsItsProviderSays()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(EveryKindOfMessage()));

        // Act
        var dialogs = (await provider.GetUserConversations(Cancellation)).Dialogs;

        // Assert
        ProviderDataEvidence.InContacts(dialogs, OwnerId).Should().BeTrue();
        provider.Profile.Data.Should().HaveFlag(ProviderData.PeopleContacts);
    }
}

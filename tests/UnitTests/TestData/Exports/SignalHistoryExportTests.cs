using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Exports;

public sealed class SignalSmallWorldImport : IAsyncLifetime
{
    public World World { get; } = WorldGenerator.Create(WorldGenerator.StandardSeed);

    // null!: xUnit runs InitializeAsync before any test of the class.
    internal ImportedExport Imported { get; private set; } = null!;

    public async ValueTask InitializeAsync() =>
        Imported = await ImportedExport.OfAsync(new SignalDataProvider(new RecordingConversationProviderCache()), SignalHistoryExport.Write(World));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public class SignalHistoryExportTests(SignalSmallWorldImport smallWorld) : IClassFixture<SignalSmallWorldImport>
{
    [Fact]
    public void TheSmallWorld_IsImportedWithEveryChatSignalHas_AndNothingPassedOverOrCutShort()
    {
        // Arrange
        var kept = smallWorld.World.Chats.Where(chat => chat.Kind is ChatKind.Private or ChatKind.Self or ChatKind.Group && !chat.OwnerHasLeft).ToList();

        // Act
        var imported = smallWorld.Imported;

        // Assert
        imported.Summary.Skipped.Should().BeEmpty();
        imported.Summary.CutShort.Should().BeEmpty();
        imported.Conversations.Select(conversation => conversation.Conversation.Title)
            .Should().BeEquivalentTo(kept.Select(chat => chat.Kind == ChatKind.Self ? smallWorld.World.Owner.FullName : chat.Name));
    }

    [Fact]
    public void TheSmallWorld_HoldsEveryKindOfDataItsProviderLists_AndNoneItDoesNot()
    {
        // Arrange
        var profile = smallWorld.Imported.Provider.Profile;

        // Act
        List<DtoMessage> messages = [.. smallWorld.Imported.Messages];

        // Assert
        ProviderDataEvidence.ShouldMatch(profile, messages);
        ProviderDataEvidence.ShouldListTheMediaOf(profile, messages);
    }

    [Fact]
    public async Task TheGroupsOfTheSmallWorld_ListTheirMembersWithRanks()
    {
        // Arrange
        var imported = smallWorld.Imported;

        // Act
        List<DtoChatParticipant> participants = [];
        foreach (var group in imported.Conversations.Where(conversation => conversation.Conversation.Kind == ConversationKind.Group))
            participants.AddRange((await imported.Provider.GetChatRoster(group.Conversation.Id, TestContext.Current.CancellationToken)).Participants);

        // Assert
        ProviderDataEvidence.InRoster(participants).Should().BeTrue();
    }

    [Fact]
    public async Task TheChatsOfTheSmallWorld_GiveTheContactsOfOtherPeople()
    {
        // Arrange
        var provider = smallWorld.Imported.Provider;

        // Act
        var dialogs = (await provider.GetUserConversations(TestContext.Current.CancellationToken)).Dialogs;
        var owner = await provider.GetUserInfo(TestContext.Current.CancellationToken);

        // Assert
        ProviderDataEvidence.InContacts(dialogs, owner.Id.Id).Should().BeTrue();
    }

    [Fact]
    public async Task EveryChatOfTheSmallWorld_IsAnalyzedWithoutAnError()
    {
        // Arrange
        var imported = smallWorld.Imported;

        // Act
        List<int> participants = [];
        foreach (var conversation in imported.Conversations)
            participants.Add((await imported.AnalyzeAsync(conversation)).ParticipantsStatistics.Count);

        // Assert
        participants.Should().OnlyContain(count => count > 0);
    }

    [Fact]
    public void TheSameWorld_GivesTheSameFile()
    {
        // Act
        var again = SignalHistoryExport.Write(WorldGenerator.Create(WorldGenerator.StandardSeed));

        // Assert
        again.Content.Should().Equal(SignalHistoryExport.Write(smallWorld.World).Content);
    }
}

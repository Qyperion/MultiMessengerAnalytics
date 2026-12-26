using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Exports;

public sealed class InstagramSmallWorldImport : IAsyncLifetime
{
    public World World { get; } = WorldGenerator.Create(WorldGenerator.StandardSeed);

    // null!: xUnit runs InitializeAsync before any test of the class.
    internal ImportedExport Imported { get; private set; } = null!;

    public async ValueTask InitializeAsync() =>
        Imported = await ImportedExport.OfAsync(new InstagramDataProvider(new RecordingConversationProviderCache()), InstagramExport.Write(World));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public class InstagramExportTests(InstagramSmallWorldImport smallWorld) : IClassFixture<InstagramSmallWorldImport>
{
    [Fact]
    public void TheSmallWorld_IsImportedWithEveryChatInstagramHas_PassingOverOnlyTheLinesThatStartACall()
    {
        // Arrange
        var world = smallWorld.World;
        var kept = world.Chats.Where(chat => chat.Kind is ChatKind.Private or ChatKind.Self or ChatKind.Group && !chat.OwnerHasLeft).ToList();

        // Act
        var imported = smallWorld.Imported;

        // Assert
        imported.Summary.CutShort.Should().BeEmpty();
        imported.Summary.Skipped.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Count = kept.Sum(chat => chat.History.OfType<Call>().Count()), Singular = "line Instagram wrote itself" },
            options => options.ExcludingMissingMembers(),
            "Meta writes the start of every call as a line of its own, and nothing else is passed over");
        imported.Conversations.Select(conversation => conversation.Conversation.Title)
            .Should().BeEquivalentTo(kept.Select(chat => chat.Kind == ChatKind.Self ? world.Owner.FullName : chat.Name));
        imported.Conversations.Should().OnlyContain(conversation => conversation.Messages.Count > 0);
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
    public async Task EveryChatOfTheSmallWorld_IsAnalyzedWithoutAnError()
    {
        // Arrange
        var imported = smallWorld.Imported;

        // Act
        List<int> participants = [];
        foreach (var conversation in imported.Conversations.Where(conversation => conversation.Conversation.Kind != ConversationKind.Channel))
            participants.Add((await imported.AnalyzeAsync(conversation)).ParticipantsStatistics.Count);

        // Assert
        participants.Should().HaveCount(imported.Conversations.Count).And.OnlyContain(count => count > 0);
    }

    [Fact]
    public void TheSameWorld_GivesTheSameArchive()
    {
        // Act
        var again = InstagramExport.Write(WorldGenerator.Create(WorldGenerator.StandardSeed));

        // Assert
        again.Content.Should().Equal(InstagramExport.Write(smallWorld.World).Content);
    }
}

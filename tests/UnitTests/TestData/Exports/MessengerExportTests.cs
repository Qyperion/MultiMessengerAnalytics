using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Messenger;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Exports;

public sealed class MessengerSmallWorldImport : IAsyncLifetime
{
    public World World { get; } = WorldGenerator.Create(WorldGenerator.StandardSeed);

    // null!: xUnit runs InitializeAsync before any test of the class.
    internal ImportedExport Imported { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Imported = await ImportedExport.OfAsync(
        new MessengerDataProvider(new RecordingConversationProviderCache()), MessengerExport.Account(World), MessengerExport.SecureStorage(World));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public class MessengerExportTests(MessengerSmallWorldImport smallWorld) : IClassFixture<MessengerSmallWorldImport>
{
    [Fact]
    public void BothArchivesOfTheSmallWorld_AreImportedAsOneExport_EachChatOnceAndNothingPassedOver()
    {
        // Arrange
        var world = smallWorld.World;
        var kept = world.Chats.Where(chat => chat.Kind is ChatKind.Private or ChatKind.Self or ChatKind.Group && !chat.OwnerHasLeft).ToList();

        // Act
        var imported = smallWorld.Imported;

        // Assert
        imported.Summary.Skipped.Should().BeEmpty();
        imported.Summary.CutShort.Should().BeEmpty();
        imported.Conversations.Select(conversation => conversation.Conversation.Title)
            .Should().BeEquivalentTo(kept.Select(chat => chat.Kind == ChatKind.Self ? world.Owner.FullName : chat.Name), "a chat in both archives is one chat");
    }

    [Fact]
    public async Task BothArchivesOfTheSmallWorld_HoldNothingTheReaderDoesNotKnow()
    {
        // Act
        ExportSummary[] summaries =
        [
            await MessengerArchives.ReadAsync(MessengerExport.Account(smallWorld.World).Content, new RecordingCorpusSink()),
            await MessengerArchives.ReadAsync(MessengerExport.SecureStorage(smallWorld.World).Content, new RecordingCorpusSink()),
        ];

        // Assert
        ExportUnknowns.Of(summaries).Should().BeNull("the log of an import names what a real archive has and the reader is yet to learn");
    }

    [Fact]
    public void AChatInBothArchives_HoldsItsMessagesFromBeforeTheEncryptionAndFromAfter()
    {
        // Arrange
        var daily = smallWorld.World.Chats.Single(chat => chat.Id == WorldGenerator.DailyPartner.Id);

        // Act
        var messages = smallWorld.Imported.Conversations.Single(conversation => conversation.Conversation.Title == daily.Name).Messages;

        // Assert
        messages.Should().Contain(message => message.Date < MessengerExport.EncryptedFromUtc)
            .And.Contain(message => message.Date >= MessengerExport.EncryptedFromUtc);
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
        foreach (var conversation in imported.Conversations)
            participants.Add((await imported.AnalyzeAsync(conversation)).ParticipantsStatistics.Count);

        // Assert
        participants.Should().OnlyContain(count => count > 0);
    }
}

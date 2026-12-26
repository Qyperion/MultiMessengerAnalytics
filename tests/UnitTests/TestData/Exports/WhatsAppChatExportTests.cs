using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Exports;

public sealed class WhatsAppSmallWorldImport : IAsyncLifetime
{
    private static readonly WhatsAppDevice[] PrivateDevices = [WhatsAppDevice.Android, WhatsAppDevice.IPhone, WhatsAppDevice.Web];
    private static readonly WhatsAppDevice[] GroupDevices = [WhatsAppDevice.Web, WhatsAppDevice.IPhone, WhatsAppDevice.Android];

    public World World { get; } = WorldGenerator.Create(WorldGenerator.StandardSeed);

    // null!: xUnit runs InitializeAsync before any test of the class.
    internal ImportedExport Imported { get; private set; } = null!;

    /// <summary>Every chat WhatsApp has, each from a device in turn, so that every device writes a chat with people and a
    /// group; a private chat from Android goes first, as it tells the owner the groups after it need.</summary>
    public IReadOnlyList<(Chat Chat, WhatsAppDevice Device)> Files { get; private set; } = [];

    public async ValueTask InitializeAsync()
    {
        var privates = World.Chats.Where(chat => chat.Kind == ChatKind.Private).ToList();
        var groups = World.Chats.Where(chat => chat.Kind == ChatKind.Group && !chat.OwnerHasLeft).ToList();
        Files =
        [
            .. privates.Select((chat, index) => (chat, PrivateDevices[index % PrivateDevices.Length])),
            .. World.Chats.Where(chat => chat.Kind == ChatKind.Self).Select(chat => (chat, WhatsAppDevice.Android)),
            .. groups.Select((chat, index) => (chat, GroupDevices[index % GroupDevices.Length])),
        ];

        Imported = await ImportedExport.OfChosenTogetherAsync(
            new WhatsAppDataProvider(new RecordingConversationProviderCache()), Files.Select(file => WhatsAppChatExport.Write(World, file.Chat, file.Device)));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public class WhatsAppChatExportTests(WhatsAppSmallWorldImport smallWorld) : IClassFixture<WhatsAppSmallWorldImport>
{
    [Fact]
    public void TheSmallWorldsChats_ChosenTogether_AreImportedEach_PassingOverOnlyTheLinesWhatsAppWroteItself()
    {
        // Act
        var imported = smallWorld.Imported;

        // Assert
        imported.Summary.CutShort.Should().BeEmpty();
        imported.Summary.Skipped.Should().ContainSingle().Which.Singular.Should().Be("line WhatsApp wrote itself");
        imported.Conversations.Should().HaveCount(smallWorld.Files.Count).And.OnlyContain(conversation => conversation.Messages.Count > 0);
    }

    [Fact]
    public void EveryChat_CarriesOnlyWhatItsDeviceTells_AndTheChatsTogetherHoldEveryKindTheProviderLists()
    {
        // Arrange
        var imported = smallWorld.Imported;
        var profile = imported.Provider.Profile;
        var evidence = ProviderDataEvidence.InMessage.Concat(ProviderDataEvidence.InSomeMessages).ToList();

        // Act
        var told = imported.Conversations.Aggregate(ProviderData.None, (all, conversation) => all | (conversation.Data ?? ProviderData.None));
        var carried = evidence.Where(entry => imported.Messages.Any(entry.Value)).Aggregate(ProviderData.None, (all, entry) => all | entry.Key);

        // Assert
        foreach (var conversation in imported.Conversations)
        {
            var listed = profile.DataOf(conversation.Data);
            foreach (var (kind, shows) in evidence.Where(entry => conversation.Messages.Any(entry.Value)))
                listed.Should().HaveFlag(kind, "{0} carries {1} only where its device tells it", conversation.Conversation.Title, kind);
        }

        told.Should().Be(profile.Data, "the small world has a chat of each device, and each device has what it alone tells");
        carried.Should().Be(profile.Data, "a chat of a device that tells a kind holds it somewhere in the small world");
        ProviderDataEvidence.ShouldListTheMediaOf(profile, imported.Messages);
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

    [Theory]
    [InlineData(WhatsAppDevice.Android)]
    [InlineData(WhatsAppDevice.IPhone)]
    [InlineData(WhatsAppDevice.Web)]
    public void TheSameChat_GivesTheSameFile(WhatsAppDevice device)
    {
        // Arrange
        var chat = smallWorld.World.Chats.First(chat => chat.Kind == ChatKind.Group);
        var again = WorldGenerator.Create(WorldGenerator.StandardSeed);

        // Act
        var file = WhatsAppChatExport.Write(again, again.Chats.Single(other => other.Id == chat.Id), device);

        // Assert
        file.Content.Should().Equal(WhatsAppChatExport.Write(smallWorld.World, chat, device).Content);
    }
}

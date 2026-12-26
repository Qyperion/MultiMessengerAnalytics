using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestData.Exports;

public sealed class SmallWorldImport : IAsyncLifetime
{
    public World World { get; } = WorldGenerator.Create(WorldGenerator.StandardSeed);

    // null!: xUnit runs InitializeAsync before any test of the class.
    internal ImportedExport Imported { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Imported = await ImportedTelegramExport.OfAsync(World);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public class TelegramDesktopExportTests(SmallWorldImport smallWorld) : IClassFixture<SmallWorldImport>
{
    [Fact]
    public async Task TheTinyWorld_IsImportedWhole_BothChatsWithEveryMessageAndNothingPassedOver()
    {
        // Arrange
        var cancellation = TestContext.Current.CancellationToken;
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
        var file = new FileImportAuthProvider { Content = new MemoryStream(TelegramDesktopExport.Write(TinyWorld.Create())) };

        // Act
        var step = await provider.GetNextAuthProvider(file, cancellation);

        // Assert
        var summary = step.Should().BeOfType<FileImportedAuthProvider>().Which.Summary;
        summary.Should().BeEquivalentTo(new
        {
            PrivateChats = 1,
            Groups = 1,
            Channels = 0,
            Messages = TinyWorld.PrivateChatMessages + TinyWorld.GroupMessages,
            Skipped = Array.Empty<FileImportSkip>(),
            CutShort = Array.Empty<FileImportSkip>(),
        });

        var conversations = await provider.GetUserConversations(cancellation);
        conversations.Dialogs.Select(dialog => (dialog.Id.Id, dialog.MessagesCount))
            .Should().Equal((TinyWorld.Partner.Id.ToString(CultureInfo.InvariantCulture), TinyWorld.PrivateChatMessages));
        conversations.Chats.Select(chat => (chat.Id, chat.Title, chat.MembersCount, chat.MessagesCount))
            .Should().Equal((TinyWorld.GroupId.ToString(CultureInfo.InvariantCulture), TinyWorld.GroupName, 3, TinyWorld.GroupMessages));
        (await provider.GetUserInfo(cancellation)).FullName.Should().Be(TinyWorld.Owner.FullName);
    }

    [Fact]
    public void TheSmallWorld_IsImportedWhole_EveryChatWithEveryLineAndNothingPassedOverOrCutShort()
    {
        // Arrange
        var world = smallWorld.World;

        // Act
        var imported = smallWorld.Imported;

        // Assert
        imported.Summary.Should().BeEquivalentTo(WholeImportOf(world));
        imported.Conversations.Select(conversation => (conversation.Conversation.Title, conversation.Messages.Count))
            .Should().BeEquivalentTo(world.Chats.Select(chat => (TitleOf(chat), chat.History.Count)));
    }

    [Fact]
    public async Task TheLargeWorldOfTheDemo_IsImportedWhole_NothingPassedOverOrCutShort()
    {
        // Arrange
        var world = WorldGenerator.Create(WorldGenerator.StandardSeed, WorldSize.Large);
        var provider = await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
        var file = new FileImportAuthProvider { Content = new MemoryStream(TelegramDesktopExport.Write(world)) };

        // Act
        var step = await provider.GetNextAuthProvider(file, TestContext.Current.CancellationToken);

        // Assert
        step.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.Should().BeEquivalentTo(WholeImportOf(world));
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
    public void TheSmallWorld_HoldsEveryMediaTypeItsProviderLists_ButALinkPreviewTheExportDoesNotKeep()
    {
        // Arrange
        var profile = smallWorld.Imported.Provider.Profile;

        // Act
        var types = smallWorld.Imported.Messages.Select(message => message.Media.Type).ToHashSet();

        // Assert
        types.Should().Contain(profile.MediaTypes.Except([DtoMediaType.WebLink]));
    }

    [Fact]
    public async Task EveryChatWithPeopleOfTheSmallWorld_IsAnalyzedWithoutAnError()
    {
        // Arrange
        var imported = smallWorld.Imported;

        // Act
        List<int> participants = [];
        foreach (var conversation in imported.Conversations.Where(conversation => conversation.Conversation.Kind != ConversationKind.Channel))
            participants.Add((await imported.AnalyzeAsync(conversation)).ParticipantsStatistics.Count);

        // Assert
        participants.Should().HaveCount(smallWorld.World.Chats.Count(chat => chat.Kind != ChatKind.Channel)).And.OnlyContain(count => count > 0);
    }

    private static object WholeImportOf(World world) => new
    {
        PrivateChats = world.Chats.Count(chat => chat.Kind is ChatKind.Private or ChatKind.Bot or ChatKind.Self),
        Groups = world.Chats.Count(chat => chat.Kind == ChatKind.Group),
        Channels = world.Chats.Count(chat => chat.Kind == ChatKind.Channel),
        Messages = world.Chats.Sum(chat => (long)chat.History.Count(entry => entry is Message or Call)),
        MemberEvents = world.Chats.Sum(chat => (long)chat.History.Count(entry => entry is GroupEvent)),
        Skipped = Array.Empty<FileImportSkip>(),
        CutShort = Array.Empty<FileImportSkip>(),
    };

    // The export names a chat with oneself by no name; the provider gives it the owner's.
    private static string TitleOf(Chat chat) => chat.Kind == ChatKind.Self ? WorldGenerator.Owner.FullName : chat.Name;
}

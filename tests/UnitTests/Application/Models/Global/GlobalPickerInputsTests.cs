using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalPickerInputsTests
{
    [Fact]
    public async Task ReadAsync_TakesTheSavedSelection_AndOnlyTheCurrentManifestsOfEachKindsOwnStore()
    {
        // Arrange
        var cache = new FakeCacheService();
        cache.Seed("1", CacheConstants.MessagesMetaStoreName, new CachedMessagesManifest { SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion, ChunkCount = 1, MessageCount = 40 });
        cache.Seed("2", CacheConstants.MessagesMetaStoreName, "not a manifest");
        cache.Seed("4", CacheConstants.MessagesMetaStoreName, new CachedMessagesManifest { SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion - 1, ChunkCount = 1, MessageCount = 90 });
        cache.Seed("3", CacheConstants.GlobalSelectionStoreName, new CachedMessagesManifest { ChunkCount = 1, MessageCount = 70 });
        cache.Seed("9", CacheConstants.GroupMessagesMetaStoreName, new CachedMessagesManifest { SchemaVersion = CachedMessagesManifest.CurrentSchemaVersion, ChunkCount = 2, MessageCount = 150 });
        var selectionStore = new GlobalChatSelectionStore(() => cache);
        await selectionStore.Save(
            [new GlobalSelectionOverride { Kind = DialogKind.Private, DialogId = "1", Included = false }],
            TestContext.Current.CancellationToken);

        // Act
        var inputs = await GlobalPickerInputs.ReadAsync(selectionStore, cache, cachedMessages: true);

        // Assert
        inputs.CachedBases[ConversationKind.Private].Keys.Should().Equal("1");
        inputs.CachedBases[ConversationKind.Group].Keys.Should().Equal("9");
        inputs.Selection.IsSelected(new GlobalChatPickerRow { Id = "1", Name = "1" }).Should().BeFalse();
    }

    [Fact]
    public void CachedCountOf_ClampsTheCachedBaseToTheScoutedCount_AndIsZeroWithoutOne()
    {
        // Arrange
        var inputs = InputsCaching((ConversationKind.Private, "1", 40));

        // Act & Assert
        inputs.CachedCountOf(ConversationKind.Private, "1", scoutedCount: 30).Should().Be(30);
        inputs.CachedCountOf(ConversationKind.Private, "1", scoutedCount: 100).Should().Be(40);
        inputs.CachedCountOf(ConversationKind.Private, "2", scoutedCount: 100).Should().Be(0);
        inputs.CachedCountOf(ConversationKind.Private, null, scoutedCount: 100).Should().Be(0);
    }

    [Fact]
    public void CachedCountOf_KeepsAPrivateChatAndAGroupOfTheSameIdApart()
    {
        // Arrange
        var inputs = InputsCaching((ConversationKind.Private, "1", 40), (ConversationKind.Group, "1", 70));

        // Act & Assert
        inputs.CachedCountOf(ConversationKind.Private, "1", scoutedCount: 100).Should().Be(40);
        inputs.CachedCountOf(ConversationKind.Group, "1", scoutedCount: 100).Should().Be(70);
        inputs.CachedCountOf(ConversationKind.Channel, "1", scoutedCount: 100).Should().Be(0);
    }

    [Fact]
    public void RowsFor_ProjectsTheKindsList_WithTheCachedCountAndTheStateOfEachChat()
    {
        // Arrange
        var lastMessageUtc = new DateTime(2026, 3, 1, 22, 30, 0, DateTimeKind.Utc);
        var appState = new ScopedAppState
        {
            User = new DtoUser { Id = TestPeople.OwnerId },
            Dialogs =
            [
                new DtoDialog { Id = "1", Recipient = new DtoUser { Id = "1", FirstName = "Ada" }, MessagesCount = 100, LastMessageId = "77", LastMessageDate = lastMessageUtc },
                new DtoDialog { Id = "2", Recipient = new DtoUser { Id = "2", FirstName = "Bob" }, MessagesCount = 10 },
            ],
            Chats = [new DtoChat { Id = "9", Title = "Team", MessagesCount = 500 }],
        };
        var scouted = new Dictionary<string, ScoutedSignal>();

        // Act
        var rows = InputsCaching((ConversationKind.Private, "1", 40), (ConversationKind.Group, "9", 100)).RowsFor(appState, ConversationKind.Private, (id, signal) =>
        {
            scouted[id!] = signal;
            return id == "1" ? GlobalSummaryState.Stale : GlobalSummaryState.None;
        });

        // Assert
        rows.Select(row => (row.DialogId, row.Name, row.CachedMessagesCount, row.SummaryState)).Should().Equal(
            ("1", "Ada", 40, GlobalSummaryState.Stale),
            ("2", "Bob", 0, GlobalSummaryState.None));
        scouted["1"].Should().Be(new ScoutedSignal("77", lastMessageUtc, null));
    }

    [Fact]
    public void RowsFor_Groups_ReadsTheChatList()
    {
        // Arrange
        var appState = new ScopedAppState
        {
            Dialogs = [new DtoDialog { Id = "1", Recipient = new DtoUser { Id = "1" } }],
            Chats = [new DtoChat { Id = "9", Title = "Team", MessagesCount = 500 }],
        };

        // Act
        var rows = InputsCaching((ConversationKind.Group, "9", 100)).RowsFor(appState, ConversationKind.Group, (_, _) => GlobalSummaryState.None);

        // Assert
        rows.Should().ContainSingle().Which.Should().Match<GlobalChatPickerRow>(row =>
            row.Kind == ConversationKind.Group && row.DialogId == "9" && row.CachedMessagesCount == 100);
    }

    [Fact]
    public void EstimateOnceCounted_WaitsForARowStillCounted_AndGoesOnWithoutOneThatNeverWillBe()
    {
        // Arrange
        var counted = new GlobalChatPickerRow { Id = "1", Name = "1", ScoutedMessagesCount = 150 };
        var uncounted = new GlobalChatPickerRow { Id = "2", Name = "2" };
        var upToDate = uncounted with { SummaryState = GlobalSummaryState.Fresh };
        var downloads = new GlobalRunWording(Downloads: true);
        var ofTheCounted = GlobalDownloadEstimate.For([counted], downloads);

        // Act & Assert
        GlobalPickerInputs.EstimateOnceCounted([counted, uncounted], downloads, stillCounting: true).Should().BeNull();
        GlobalPickerInputs.EstimateOnceCounted([counted], downloads, stillCounting: true).Should().Be(ofTheCounted);
        GlobalPickerInputs.EstimateOnceCounted([], downloads, stillCounting: true).Should().Be(new GlobalDownloadEstimate());
        GlobalPickerInputs.EstimateOnceCounted([counted, uncounted], downloads, stillCounting: false)
            .Should().Be(ofTheCounted with { UncountedChats = 1 });
        GlobalPickerInputs.EstimateOnceCounted([counted, upToDate], downloads, stillCounting: false)
            .Should().Be(ofTheCounted, "a run does not read a chat that is up to date");
    }

    private static GlobalPickerInputs InputsCaching(params (ConversationKind Kind, string Id, int Messages)[] cached) => new(
        new GlobalChatSelectionState(),
        cached.GroupBy(entry => entry.Kind).ToDictionary(
            kind => kind.Key,
            IReadOnlyDictionary<string, CachedMessagesManifest> (kind) => kind.ToDictionary(
                entry => entry.Id, entry => new CachedMessagesManifest { ChunkCount = 1, MessageCount = entry.Messages })));
}

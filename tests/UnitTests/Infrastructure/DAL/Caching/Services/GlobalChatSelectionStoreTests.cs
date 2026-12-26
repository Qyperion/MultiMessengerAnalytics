using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Services;

public sealed class GlobalChatSelectionStoreTests
{
    [Fact]
    public async Task Get_WithNothingSaved_ReturnsEmpty()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());

        // Act
        var store = new GlobalChatSelectionStore(() => cache);

        // Assert
        (await store.Get(TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task Save_ThenGetAcrossNewLiteDbSession_RoundTripsKindAndInclusion()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var overrides = new List<GlobalSelectionOverride>
        {
            new() { Kind = DialogKind.Private, DialogId = "bot-1", Included = true },
            new() { Kind = DialogKind.Private, DialogId = "dialog-2", Included = false },
            new() { Kind = DialogKind.Group, DialogId = "group-3", Included = false },
        };

        using (var writeCache = TestCaches.Open(database.Open()))
            await new GlobalChatSelectionStore(() => writeCache).Save(overrides, TestContext.Current.CancellationToken);

        using var readCache = TestCaches.Open(database.Open());

        // Act
        var restored = await new GlobalChatSelectionStore(() => readCache).Get(TestContext.Current.CancellationToken);

        // Assert
        restored.Should().BeEquivalentTo(overrides);
    }

    [Fact]
    public async Task Save_OverwritesThePreviousSelection()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalChatSelectionStore(() => cache);

        await store.Save([new GlobalSelectionOverride { Kind = DialogKind.Private, DialogId = "a", Included = false }], cancellationToken);
        await store.Save([new GlobalSelectionOverride { Kind = DialogKind.Group, DialogId = "b", Included = true }], cancellationToken);

        var restored = await store.Get(cancellationToken);

        // Act
        using var _ = new AssertionScope();

        // Assert
        restored.Should().HaveCount(1);
        restored[0].DialogId.Should().Be("b");
        restored[0].Kind.Should().Be(DialogKind.Group);
    }

    [Fact]
    public async Task Save_EmptySelection_ClearsToEmpty()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var store = new GlobalChatSelectionStore(() => cache);

        await store.Save([new GlobalSelectionOverride { Kind = DialogKind.Private, DialogId = "a", Included = false }], cancellationToken);

        // Act
        await store.Save([], cancellationToken);

        // Assert
        (await store.Get(cancellationToken)).Should().BeEmpty();
    }
}

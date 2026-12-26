using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class SessionScopedCacheServiceTests
{
    [Theory]
    [InlineData("sessions:s1:dialog-1", "s1")]
    [InlineData("sessions:s1:", "s1")]
    [InlineData("sessions::dialog-1", null)]
    [InlineData("sessions:s1", null)]
    [InlineData("unscoped", null)]
    public void SessionIdOf_ReadsTheSessionAnIdWasScopedTo(string id, string? sessionId) =>
        SessionScopedCacheService.SessionIdOf(id).Should().Be(sessionId);

    [Fact]
    public async Task GetIds_ReturnsOnlyThisSessionsIdsWithThePrefix_Unscoped()
    {
        // Arrange
        var inner = new FakeCacheService();
        inner.Seed("sessions:s1:dialog-1", "Store", 1);
        inner.Seed("sessions:s1:photo-1", "Store", 2);
        inner.Seed("sessions:s2:dialog-2", "Store", 3);
        var cache = new SessionScopedCacheService(inner, "s1");

        // Act
        var ids = await cache.GetIds("dialog-", "Store", TestContext.Current.CancellationToken);

        // Assert
        ids.Should().Equal("dialog-1");
    }

    [Fact]
    public async Task TryGet_ReadsEntrySavedThroughTheSameSession()
    {
        // Arrange
        var inner = new FakeCacheService();
        var cache = new SessionScopedCacheService(inner, "s1");

        await cache.Save("dialog-1", 42, "Store", TestContext.Current.CancellationToken);

        // Act
        var (found, value) = await cache.TryGet("dialog-1", "Store", TestContext.Current.CancellationToken);

        // Assert
        found.Should().BeTrue();
        value.Should().Be(42);
        inner.SavedEntries.Should().ContainSingle(entry => entry.Id == "sessions:s1:dialog-1");
    }

    [Fact]
    public async Task SaveRawBatch_KeepsEveryRowInsideThisSession()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var inner = new FakeCacheService();
        var cache = new SessionScopedCacheService(inner, "s1");

        // Act
        var saved = await cache.SaveRawBatch([("page:0", [7]), ("page:1", [8])], "Store", cancellationToken);

        // Assert
        saved.Should().BeTrue();
        inner.RawKeys.Should().BeEquivalentTo([("sessions:s1:page:0", "Store"), ("sessions:s1:page:1", "Store")]);
        (await cache.GetRaw("page:1", "Store", cancellationToken)).Should().Equal(8);
    }

    [Fact]
    public async Task ReplaceRaw_WithAnEmptyPrefix_SwapsAllOfThisSessionsRows_LeavingOtherSessionsIntact()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var inner = new FakeCacheService();
        var cache = new SessionScopedCacheService(inner, "s1");
        var other = new SessionScopedCacheService(inner, "s2");
        await cache.SaveRaw("old", [1], "Store", cancellationToken);
        await other.SaveRaw("old", [2], "Store", cancellationToken);

        // Act
        var replaced = await cache.ReplaceRaw("", [("new", [7])], "Store", cancellationToken);

        // Assert
        replaced.Should().BeTrue();
        inner.RawKeys.Should().BeEquivalentTo([("sessions:s1:new", "Store"), ("sessions:s2:old", "Store")]);
        (await cache.GetRaw("new", "Store", cancellationToken)).Should().Equal(7);
        (await other.GetRaw("old", "Store", cancellationToken)).Should().Equal(2);
    }

    [Fact]
    public async Task GetAll_ReturnsOnlyThisSessionsEntriesWithIdsUnscoped()
    {
        // Arrange
        var inner = new FakeCacheService();
        inner.Seed("sessions:s1:a", "Store", 1);
        inner.Seed("sessions:s1:b", "Store", 2);
        inner.Seed("sessions:s2:c", "Store", 3);
        inner.Seed("unscoped", "Store", 4);
        var cache = new SessionScopedCacheService(inner, "s1");

        // Act
        var entries = await cache.GetAll("", "Store", TestContext.Current.CancellationToken);

        // Assert
        entries.Should().BeEquivalentTo(
        [
            (Id: "a", Entry: 1),
            (Id: "b", Entry: (object)2),
        ]);
    }

    [Fact]
    public async Task GetAll_WithAPrefix_ReadsOnlyThoseOfThisSession()
    {
        // Arrange
        var inner = new FakeCacheService();
        inner.Seed("sessions:s1:dialog-1", "Store", 1);
        inner.Seed("sessions:s1:chat-2", "Store", 2);
        inner.Seed("sessions:s2:dialog-3", "Store", 3);
        var cache = new SessionScopedCacheService(inner, "s1");

        // Act
        var entries = await cache.GetAll("dialog-", "Store", TestContext.Current.CancellationToken);

        // Assert
        entries.Should().BeEquivalentTo([(Id: "dialog-1", Entry: (object)1)]);
    }

    [Fact]
    public async Task GetByIds_ReadsOnlyThisSessionsEntriesWithIdsUnscoped()
    {
        // Arrange
        var inner = new FakeCacheService();
        inner.Seed("sessions:s1:a", "Store", 1);
        inner.Seed("sessions:s2:b", "Store", 2);
        inner.Seed("b", "Store", 3);
        var cache = new SessionScopedCacheService(inner, "s1");

        // Act
        var entries = await cache.GetByIds(["a", "b"], "Store", TestContext.Current.CancellationToken);

        // Assert
        entries.Should().Equal([(Id: "a", Entry: 1)]);
    }

    [Fact]
    public async Task ClearAll_RemovesOnlyThisSessionsRows_LeavingOtherSessionsIntact()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var inner = new FakeCacheService();
        var cacheA = new SessionScopedCacheService(inner, "s1");
        var cacheB = new SessionScopedCacheService(inner, "s2");
        await cacheA.Save("row", 1, "Store", cancellationToken);
        await cacheB.Save("row", 2, "Store", cancellationToken);

        // Act
        await cacheA.ClearAll("Store", cancellationToken);

        // Assert
        (await cacheA.TryGet("row", "Store", cancellationToken)).Found.Should().BeFalse();
        var otherSession = await cacheB.TryGet("row", "Store", cancellationToken);
        otherSession.Found.Should().BeTrue();
        otherSession.Value.Should().Be(2);
    }

    [Fact]
    public async Task GetEntrySizes_ReturnsOnlyThisSessionsEntriesWithIdsUnscoped()
    {
        // Arrange
        var inner = new FakeCacheService();
        inner.Seed("sessions:s1:a", "Store", 1);
        inner.Seed("sessions:s2:c", "Store", 3);
        var cache = new SessionScopedCacheService(inner, "s1");

        // Act
        var sizes = await cache.GetEntrySizes("", "Store", TestContext.Current.CancellationToken);

        // Assert
        sizes.Should().ContainSingle().Which.Id.Should().Be("a");
    }
}

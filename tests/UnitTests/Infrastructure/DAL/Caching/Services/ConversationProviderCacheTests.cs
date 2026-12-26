using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Services;

public class ConversationProviderCacheTests
{
    [Fact]
    public async Task ProviderData_IsKeptApartFromTheSignIn_AndListedAndDeletedByKeyPrefix()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        var store = TestCaches.Open(database.Open());
        var cache = new ConversationProviderCache(store);
        await cache.SetAuth("session", [7]);

        // Act
        var stored = await cache.SetData([("page:1", [1, 2, 3]), ("page:2", [4]), ("meta", [5])], cancellationToken);
        var pageKeys = await cache.GetDataKeys("page:", cancellationToken);
        await cache.DeleteData("page:", cancellationToken);

        // Assert
        stored.Should().BeTrue();
        pageKeys.Should().BeEquivalentTo("page:1", "page:2");
        (await cache.GetDataKeys(string.Empty, cancellationToken)).Should().Equal("meta");
        (await cache.GetData("meta", cancellationToken)).Should().Equal(5);
        (await cache.GetData("page:1", cancellationToken)).Should().BeNull();
        (await cache.GetData("session", cancellationToken)).Should().BeNull("the sign-in lives in its own store");
        (await cache.GetAuth("session")).Should().Equal(7);
        (await store.GetIds(string.Empty, CacheConstants.ProviderCorpusStoreName, cancellationToken)).Should().Equal("meta");
    }

    [Fact]
    public async Task GetData_OfARowThatCannotBeRead_Throws_WhileTheSignInReadsSuchARowAsMissing()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        TestCaches.SeedRaw(database.Path, CacheConstants.ProviderCorpusStoreName, "meta", [1, 2, 3]);
        TestCaches.SeedRaw(database.Path, CacheConstants.AuthStoreName, "session", [1, 2, 3]);
        var cache = new ConversationProviderCache(TestCaches.Open(database.Open()));

        // Act
        var data = () => cache.GetData("meta", cancellationToken);

        // Assert
        await data.Should().ThrowAsync<Exception>("a lost row of the corpus must not pass for one never written");
        (await cache.GetData("conversations", cancellationToken)).Should().BeNull();
        (await cache.GetAuth("session")).Should().BeNull();
    }

    [Fact]
    public async Task DeleteData_WithAnEmptyPrefix_DeletesNothing()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        var cache = new ConversationProviderCache(TestCaches.Open(database.Open()));
        await cache.SetData([("meta", [5])], cancellationToken);

        // Act
        await cache.DeleteData(string.Empty, cancellationToken);

        // Assert
        (await cache.GetData("meta", cancellationToken)).Should().Equal(5);
    }
}

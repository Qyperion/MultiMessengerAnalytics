using AwesomeAssertions;

using LiteDB;

using MultiMessengerAnalytics.Infrastructure.DAL.Auth;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Auth;

public class LiteDbAuthTokenStoreTests
{
    [Fact]
    public async Task StoreToken_ThenGetToken_RoundTripsToken()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var store = new LiteDbAuthTokenStore(database.Open());

        // Act
        await store.StoreToken("jwt-token");
        var token = await store.GetToken();

        // Assert
        token.Should().Be("jwt-token");
    }

    [Fact]
    public async Task GetToken_WhenNoTokenStored_ReturnsNull()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var store = new LiteDbAuthTokenStore(database.Open());

        // Act
        var token = await store.GetToken();

        // Assert
        token.Should().BeNull();
    }

    [Fact]
    public async Task GetToken_StoredByAnotherWindowsAccount_IsNoToken()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        database.Open().GetCollection("auth_tokens").Insert(new BsonDocument { ["_id"] = "current", ["Jwt"] = "dpapi:AQAAANCMnd8B" });

        // Act
        var token = await new LiteDbAuthTokenStore(database.Open()).GetToken();

        // Assert
        token.Should().BeNull();
    }

    [Fact]
    public async Task ClearToken_WhenTokenExists_RemovesToken()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var store = new LiteDbAuthTokenStore(database.Open());
        await store.StoreToken("jwt-token");

        // Act
        await store.ClearToken();
        var token = await store.GetToken();

        // Assert
        token.Should().BeNull();
    }

    [Fact]
    public async Task StoreToken_WhenTokenAlreadyExists_ReplacesToken()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var store = new LiteDbAuthTokenStore(database.Open());

        // Act
        await store.StoreToken("first-token");
        await store.StoreToken("second-token");
        var token = await store.GetToken();

        // Assert
        token.Should().Be("second-token");
    }

    [Fact]
    public async Task StoreToken_WithSeparateDatabaseFiles_KeepsTokensIsolated()
    {
        // Arrange
        using var firstDatabase = TemporaryLiteDatabase.Create();
        using var secondDatabase = TemporaryLiteDatabase.Create();
        var firstStore = new LiteDbAuthTokenStore(firstDatabase.Open());
        var secondStore = new LiteDbAuthTokenStore(secondDatabase.Open());

        // Act
        await firstStore.StoreToken("first-token");
        await secondStore.StoreToken("second-token");

        var firstToken = await firstStore.GetToken();
        var secondToken = await secondStore.GetToken();

        // Assert
        firstToken.Should().Be("first-token");
        secondToken.Should().Be("second-token");
    }

    [Fact]
    public async Task TokenAndSessionStores_WithSameDatabase_CanReadConcurrently()
    {
        // Arrange — both stores borrow one database, the DI shape both hosts use.
        using var database = TemporaryLiteDatabase.Create();
        var sharedDb = database.Open();
        var tokenStore = new LiteDbAuthTokenStore(sharedDb);
        var sessionStore = new LiteDbSessionStore(sharedDb);

        // Act
        await tokenStore.GetToken();
        var readSessions = () => sessionStore.List();

        // Assert
        readSessions.Should().NotThrow();
    }
}

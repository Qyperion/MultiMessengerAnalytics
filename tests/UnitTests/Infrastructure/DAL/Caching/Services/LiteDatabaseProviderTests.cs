using AwesomeAssertions;

using LiteDB;

using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Services;

public sealed class LiteDatabaseProviderTests
{
    [Fact]
    public void Get_WithSamePath_ReturnsSameInstance()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var provider = new LiteDatabaseProvider();

        var first = provider.Get(database.Path);

        // Act
        var second = provider.Get(database.Path);

        // Assert
        first.Should().BeSameAs(second);
    }

    [Fact]
    public void Get_WithDifferentPaths_ReturnsDistinctInstances()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        using var provider = new LiteDatabaseProvider();

        var first = provider.Get(directory.GetFilePath("a.db"));

        // Act
        var second = provider.Get(directory.GetFilePath("b.db"));

        // Assert
        first.Should().NotBeSameAs(second);
    }

    [Fact]
    public void Get_WithMissingParentDirectory_CreatesItAndOpensAUsableDatabase()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        var nestedPath = Path.Combine(directory.DirectoryPath, "nested", "cache.db");
        using var provider = new LiteDatabaseProvider();

        var database = provider.Get(nestedPath);
        // Shared mode defers the datafile open until the first operation, so exercise one to prove usability.

        // Act
        database.GetCollection("probe").Insert(new BsonDocument { ["_id"] = 1 });

        // Assert
        Directory.Exists(Path.GetDirectoryName(nestedPath)!).Should().BeTrue();
        File.Exists(nestedPath).Should().BeTrue();
    }

    [Fact]
    public void Dispose_CanBeCalledTwice()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var provider = new LiteDatabaseProvider();
        provider.Get(database.Path);

        provider.Dispose();

        // Act
        var act = () => provider.Dispose();

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void Get_AfterDispose_Throws()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var provider = new LiteDatabaseProvider();
        provider.Dispose();

        // Act
        var act = () => provider.Get(database.Path);

        // Assert
        act.Should().Throw<ObjectDisposedException>();
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class StorageUsageTests
{
    [Fact]
    public void Of_LeavesTheCacheFileWithoutTheSummariesToTheDownloadedChats()
    {
        // Act
        var usage = StorageUsage.Of(new DataFolderFiles(Total: 10_000, Cache: 8_000, Diagnostics: 1_500), summaries: 500, importedExports: 0);

        // Assert
        usage.Should().Be(new StorageUsage(
            Total: 10_000, DownloadedChats: 7_500, ImportedExports: 0, GlobalSummaries: 500, Diagnostics: 1_500, WindowCache: 0));
        usage.HasImportedExports.Should().BeFalse();
        usage.HasWindowCache.Should().BeFalse();
    }

    [Fact]
    public void Of_KeepsTheWindowCacheApartFromTheChats()
    {
        // Act
        var usage = StorageUsage.Of(
            new DataFolderFiles(Total: 10_000, Cache: 6_000, Diagnostics: 1_000, WindowCache: 3_000), summaries: 500, importedExports: 0);

        // Assert
        usage.WindowCache.Should().Be(3_000);
        usage.DownloadedChats.Should().Be(5_500);
        usage.HasWindowCache.Should().BeTrue();
    }

    [Fact]
    public void Of_SummariesMeasuredLargerThanTheCacheFile_NeverLeaveTheChatsBelowZero()
    {
        // Act
        var usage = StorageUsage.Of(new DataFolderFiles(Total: 1_000, Cache: 400, Diagnostics: 0), summaries: 600, importedExports: 0);

        // Assert
        usage.DownloadedChats.Should().Be(0);
        usage.GlobalSummaries.Should().Be(400);
    }

    [Fact]
    public void Of_TakesTheImportedExportsOutOfTheDownloadedChats()
    {
        // Act
        var usage = StorageUsage.Of(new DataFolderFiles(Total: 10_000, Cache: 8_000, Diagnostics: 0), summaries: 500, importedExports: 5_000);

        // Assert
        usage.ImportedExports.Should().Be(5_000);
        usage.DownloadedChats.Should().Be(2_500);
        usage.HasImportedExports.Should().BeTrue();
    }

    [Fact]
    public void Of_ExportsMeasuredLargerThanTheRestOfTheCacheFile_NeverLeaveTheChatsBelowZero()
    {
        // Act
        var usage = StorageUsage.Of(new DataFolderFiles(Total: 1_000, Cache: 400, Diagnostics: 0), summaries: 100, importedExports: 900);

        // Assert
        usage.DownloadedChats.Should().Be(0);
        usage.ImportedExports.Should().Be(300);
    }

    [Fact]
    public async Task ReadAsync_CountsTheImportedExportsOfEveryAccountApart()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        TestCaches.SeedRaw(database.Path, CacheConstants.ProviderCorpusStoreName, "sessions:first:page:private:1:0", new byte[2_000]);
        TestCaches.SeedRaw(database.Path, CacheConstants.ProviderCorpusStoreName, "sessions:second:meta", new byte[500]);
        TestCaches.SeedRaw(database.Path, CacheConstants.MessagesStoreName, "sessions:third:1:0", new byte[1_000]);

        using var cache = TestCaches.Open(database.Open());
        var reader = new StorageUsageReader(new MeasuredFolder(new DataFolderFiles(Total: 10_000, Cache: 8_000, Diagnostics: 0)), cache);

        // Act
        var usage = await reader.ReadAsync(TestContext.Current.CancellationToken);

        // Assert
        usage.ImportedExports.Should().Be(2_500);
        usage.DownloadedChats.Should().Be(5_500);
    }

    [Fact]
    public async Task ReadAsync_CountsTheSummariesOfEveryAccount_InBothSummaryStores()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        TestCaches.SeedRaw(database.Path, CacheConstants.DialogSummariesStoreName, "sessions:first:1", new byte[300]);
        TestCaches.SeedRaw(database.Path, CacheConstants.DialogSummariesStoreName, "sessions:second:1", new byte[100]);
        TestCaches.SeedRaw(database.Path, CacheConstants.GroupSummariesStoreName, "sessions:first:2", new byte[200]);
        TestCaches.SeedRaw(database.Path, CacheConstants.MessagesStoreName, "sessions:first:1:0", new byte[4_000]);

        using var cache = TestCaches.Open(database.Open());
        var reader = new StorageUsageReader(new MeasuredFolder(new DataFolderFiles(Total: 10_000, Cache: 8_000, Diagnostics: 0)), cache);

        // Act
        var usage = await reader.ReadAsync(TestContext.Current.CancellationToken);

        // Assert
        usage.GlobalSummaries.Should().Be(600);
        usage.DownloadedChats.Should().Be(7_400);
    }

    private sealed class MeasuredFolder(DataFolderFiles files) : IDataFolder
    {
        public string Path => "C:\\Data";

        public bool CanOpen => false;

        public bool HoldsWindowCache => false;

        public Task OpenAsync() => throw new NotSupportedException();

        public DataFolderFiles MeasureFiles() => files;
    }
}

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Services;

public class DataFolderTests
{
    [Fact]
    public void MeasureFiles_CountsEachDatabaseWithTheFilesItKeepsBesideItself()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        Write(directory, "cache.db", 100);
        Write(directory, "cache-log.db", 20);
        Write(directory, "diagnostics.db", 30);
        Write(directory, "diagnostics.log", 5);
        Write(directory, "auth.db", 7);
        Directory.CreateDirectory(directory.GetFilePath("nested"));
        Write(directory, Path.Combine("nested", "other.bin"), 3);
        var folder = new DataFolder(new StorageSettings { RootDirectory = directory.DirectoryPath }, Options.Create(new LoggerOptions()));

        // Act
        var files = folder.MeasureFiles();

        // Assert
        files.Should().Be(new DataFolderFiles(Total: 165, Cache: 120, Diagnostics: 35));
    }

    [Fact]
    public void MeasureFiles_CountsTheConfiguredLogFileAndItsRolledFilesAsDiagnostics()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        Write(directory, "app.log", 5);
        Write(directory, "app_001.log", 4);
        Write(directory, "other.log", 3);
        var logging = Options.Create(new LoggerOptions { LogFilePath = "app.log" });
        var folder = new DataFolder(new StorageSettings { RootDirectory = directory.DirectoryPath }, logging);

        // Act
        var files = folder.MeasureFiles();

        // Assert
        files.Should().Be(new DataFolderFiles(Total: 12, Cache: 0, Diagnostics: 9));
    }

    [Fact]
    public void MeasureFiles_WindowProfileFolder_CountsItsFilesAsTheWindowCacheOnly()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        Write(directory, "cache.db", 100);
        Write(directory, "diagnostics.log", 5);
        Directory.CreateDirectory(directory.GetFilePath(Path.Combine(WindowedFolder.ProfileFolder, "Cache")));
        Write(directory, Path.Combine(WindowedFolder.ProfileFolder, "Cache", "cache_data"), 40);
        Write(directory, Path.Combine(WindowedFolder.ProfileFolder, "Local State"), 2);
        var folder = new WindowedFolder(new StorageSettings { RootDirectory = directory.DirectoryPath });

        // Act
        var files = folder.MeasureFiles();

        // Assert
        folder.HoldsWindowCache.Should().BeTrue();
        files.Should().Be(new DataFolderFiles(Total: 147, Cache: 100, Diagnostics: 5, WindowCache: 42));
    }

    [Fact]
    public void MeasureFiles_HostWithoutAWindow_KeepsNoWindowCache()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        Directory.CreateDirectory(directory.GetFilePath(WindowedFolder.ProfileFolder));
        Write(directory, Path.Combine(WindowedFolder.ProfileFolder, "Local State"), 2);
        var folder = new DataFolder(new StorageSettings { RootDirectory = directory.DirectoryPath }, Options.Create(new LoggerOptions()));

        // Act
        var files = folder.MeasureFiles();

        // Assert
        folder.HoldsWindowCache.Should().BeFalse();
        files.Should().Be(new DataFolderFiles(Total: 2, Cache: 0, Diagnostics: 0));
    }

    [Fact]
    public void MeasureFiles_FolderNotCreatedYet_MeasuresNothing()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create(createDirectory: false);
        var folder = new DataFolder(new StorageSettings { RootDirectory = directory.DirectoryPath }, Options.Create(new LoggerOptions()));

        // Act
        var files = folder.MeasureFiles();

        // Assert
        files.Should().Be(default(DataFolderFiles));
    }

    private static void Write(TemporaryDirectory directory, string fileName, int size) =>
        File.WriteAllBytes(directory.GetFilePath(fileName), new byte[size]);

    private sealed class WindowedFolder(StorageSettings storage) : DataFolder(storage, Options.Create(new LoggerOptions()))
    {
        public const string ProfileFolder = "WebView2";

        protected override string WindowCacheFolder => ProfileFolder;
    }
}

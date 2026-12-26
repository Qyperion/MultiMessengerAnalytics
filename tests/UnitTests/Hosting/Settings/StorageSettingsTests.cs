using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Settings;

public class StorageSettingsTests
{
    [Fact]
    public void Resolve_RelativePath_LandsInTheDataFolder()
    {
        // Arrange
        var root = Path.Combine(Path.GetTempPath(), "data");
        var storage = new StorageSettings { RootDirectory = root };

        // Act & Assert
        storage.Resolve("diagnostics.log").Should().Be(Path.Combine(root, "diagnostics.log"));
    }

    [Fact]
    public void Resolve_AbsolutePath_IsKept()
    {
        // Arrange
        var storage = new StorageSettings { RootDirectory = Path.Combine(Path.GetTempPath(), "data") };
        var elsewhere = Path.Combine(Path.GetTempPath(), "logs", "app.log");

        // Act & Assert
        storage.Resolve(elsewhere).Should().Be(elsewhere);
    }

    [Fact]
    public void CreateRootDirectory_OutsideWindows_OpensTheFolderToItsUserAlone()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows keeps a folder of the profile to its user by itself.");
            return;
        }

        // Arrange
        using var directory = TemporaryDirectory.Create(createDirectory: false);

        // Act
        new StorageSettings { RootDirectory = directory.DirectoryPath }.CreateRootDirectory();

        // Assert
        File.GetUnixFileMode(directory.DirectoryPath).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    [Fact]
    public void RootDirectory_LocalDataFolderNotThereYet_IsStillInsideIt()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only on Linux does a new user lack the folder.");

        // Arrange
        const string variable = "XDG_DATA_HOME";
        var original = Environment.GetEnvironmentVariable(variable);
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Environment.SetEnvironmentVariable(variable, missing);

        try
        {
            // Act & Assert
            new StorageSettings().RootDirectory.Should().Be(Path.Combine(missing, "MultiMessengerAnalytics"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, original);
        }
    }
}

using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Settings;

public class JwtKeyFileTests
{
    [Fact]
    public void ReadOrCreate_WritesTheKeyOnce_AndReadsTheSameOneAfterARestart()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        var path = directory.GetFilePath("jwt.key");

        // Act
        var first = JwtKeyFile.ReadOrCreate(path);
        var afterRestart = JwtKeyFile.ReadOrCreate(path);

        // Assert
        first.Length.Should().BeGreaterThanOrEqualTo(SharedSettingsValidator.MinJwtKeyLength);
        afterRestart.Should().Be(first);
        File.ReadAllText(path).Should().Be(first);
    }

    [Fact]
    public async Task ReadOrCreate_HostsStartingTogetherOnOneFolder_AllGetTheSameKey()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        var path = directory.GetFilePath("jwt.key");
        const int hosts = 16;
        using var start = new Barrier(hosts);
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var keys = await Task.WhenAll(Enumerable.Range(0, hosts).Select(_ => Task.Factory.StartNew(() =>
        {
            start.SignalAndWait(cancellationToken);
            return JwtKeyFile.ReadOrCreate(path);
        }, cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

        // Assert
        keys.Distinct().Should().ContainSingle().Which.Should().Be(File.ReadAllText(path));
        Directory.GetFiles(directory.DirectoryPath).Should().ContainSingle();
    }

    [Fact]
    public void ReadOrCreate_WhileAnotherHostStillHoldsTheFile_ReadsItsKey()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        var path = directory.GetFilePath("jwt.key");
        var key = JwtKeyFile.ReadOrCreate(path);
        using var held = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);

        // Act
        var read = JwtKeyFile.ReadOrCreate(path);

        // Assert
        read.Should().Be(key);
    }

    [Fact]
    public void ReadOrCreate_EachDataFolder_HasAKeyOfItsOwn()
    {
        // Arrange
        using var one = TemporaryDirectory.Create();
        using var other = TemporaryDirectory.Create();

        // Act
        var first = JwtKeyFile.ReadOrCreate(one.GetFilePath("jwt.key"));
        var second = JwtKeyFile.ReadOrCreate(other.GetFilePath("jwt.key"));

        // Assert
        second.Should().NotBe(first);
    }

    [Fact]
    public void ReadOrCreate_AFolderNotMadeYet_IsMade()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create(createDirectory: false);
        var path = directory.GetFilePath("jwt.key");

        // Act
        var key = JwtKeyFile.ReadOrCreate(path);

        // Assert
        File.ReadAllText(path).Should().Be(key);
    }

    [Fact]
    public void ReadOrCreate_AFileThatHoldsNoKey_GetsANewOne()
    {
        // Arrange
        using var directory = TemporaryDirectory.Create();
        var path = directory.GetFilePath("jwt.key");
        File.WriteAllBytes(path, new byte[88]);

        // Act
        var key = JwtKeyFile.ReadOrCreate(path);

        // Assert
        key.Length.Should().BeGreaterThanOrEqualTo(SharedSettingsValidator.MinJwtKeyLength);
        key.Should().NotContain("\0");
        File.ReadAllText(path).Should().Be(key);
    }
}

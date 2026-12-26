using AwesomeAssertions;

using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Services;

public sealed class DownloadsFolderTests : IDisposable
{
    private readonly TemporaryDirectory _temporary = TemporaryDirectory.Create();
    private readonly string _path;
    private readonly DownloadsFolder _folder;

    public DownloadsFolderTests()
    {
        _path = Path.Combine(_temporary.DirectoryPath, "Downloads");
        _folder = new DownloadsFolder(_path);
    }

    public void Dispose() => _temporary.Dispose();

    [Fact]
    public async Task AFile_IsSavedUnderItsName_AndTheFolderIsMadeForIt()
    {
        // Act
        var name = await SaveAsync("chart.png", "picture");

        // Assert
        name.Should().Be("chart.png");
        (await ReadAsync("chart.png")).Should().Be("picture");
    }

    [Fact]
    public async Task ANameAlreadyTaken_GetsANumber_AndTheFirstFileStays()
    {
        // Act
        await SaveAsync("chart.png", "first");
        var second = await SaveAsync("chart.png", "second");
        var third = await SaveAsync("chart.png", "third");

        // Assert
        second.Should().Be("chart (1).png");
        third.Should().Be("chart (2).png");
        (await ReadAsync("chart.png")).Should().Be("first");
        (await ReadAsync("chart (1).png")).Should().Be("second");
    }

    [Theory]
    [InlineData("../../.zshrc", "_.._.zshrc")]
    [InlineData("/etc/hosts", "_etc_hosts")]
    [InlineData(@"..\up.txt", "_up.txt")]
    [InlineData(".hidden", "hidden")]
    [InlineData("12:30\n.csv", "12_30_.csv")]
    [InlineData("Оксана 🌻.json", "Оксана 🌻.json")]
    [InlineData("..", "download")]
    [InlineData(" ", "download")]
    public async Task AName_NeverLeadsOutOfTheFolder(string asked, string saved)
    {
        // Act
        var name = await SaveAsync(asked, "content");

        // Assert
        name.Should().Be(saved);
        Directory.GetFileSystemEntries(_temporary.DirectoryPath, "*", SearchOption.AllDirectories)
            .Should().BeEquivalentTo([_path, Path.Combine(_path, saved)]);
    }

    [Fact]
    public async Task AFileThatDidNotComeWhole_IsNotLeftBehind()
    {
        // Act
        var save = async () => await _folder.SaveAsync("chart.png", new BreakingStream(), TestContext.Current.CancellationToken);

        // Assert
        await save.Should().ThrowAsync<IOException>();
        Directory.GetFiles(_path).Should().BeEmpty();
    }

    private Task<string> SaveAsync(string name, string content) =>
        _folder.SaveAsync(name, new MemoryStream(Encoding.UTF8.GetBytes(content)), TestContext.Current.CancellationToken);

    private Task<string> ReadAsync(string name) => File.ReadAllTextAsync(Path.Combine(_path, name), TestContext.Current.CancellationToken);

    /// <summary>Gives a few bytes, then the connection is gone.</summary>
    private sealed class BreakingStream() : MemoryStream(new byte[16])
    {
        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await base.CopyToAsync(destination, bufferSize, cancellationToken);
            throw new IOException("The connection is gone.");
        }
    }
}

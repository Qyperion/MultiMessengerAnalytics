using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

using MultiMessengerAnalytics.Application.Services.Wrapped;

using System.Text;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>Writes decks with the app's own sheets and scripts. The sheet of scoped styles, which only a host's build puts
/// together, is a short one of the same form.</summary>
internal static class WrappedDeckFiles
{
    public const string ScopedStyles = """
        /* /Components/Visual/StatTile.razor.rz.scp.css */
        .stat-tile[b-1] { color: red; }
        /* /Components/Visual/WrappedSlides/Avatars.razor.rz.scp.css */
        /* A comment of its own. */
        .wrapped-avatars[b-2] { display: flex; }
        /* /Components/Visual/WrappedSlides/YourWordsSlide.razor.rz.scp.css */
        .wrapped-your-words[b-3] { gap: 8px; }
        /* /Pages/About.razor.rz.scp.css */
        .about[b-4] { margin: 0; }
        """;

    public static WrappedDeckFile Create()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddAntDesign();
        var provider = services.BuildServiceProvider();
        return new WrappedDeckFile(provider, provider.GetRequiredService<ILoggerFactory>(), new WebRoot());
    }

    private sealed class WebRoot : IWebHostEnvironment, IFileProvider
    {
        private readonly PhysicalFileProvider _files = new(RepositoryFiles.PathOf("src", "Application", "wwwroot"));

        public string WebRootPath { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = string.Empty;
        public string ContentRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        public IFileProvider WebRootFileProvider
        {
            get => this;
            set => throw new NotSupportedException();
        }

        public IFileInfo GetFileInfo(string subpath) =>
            subpath.EndsWith(".styles.css", StringComparison.Ordinal) ? new ScopedStylesFile() : _files.GetFileInfo(subpath);

        public IDirectoryContents GetDirectoryContents(string subpath) => _files.GetDirectoryContents(subpath);

        public IChangeToken Watch(string filter) => _files.Watch(filter);
    }

    private sealed class ScopedStylesFile : IFileInfo
    {
        public bool Exists => true;
        public long Length => ScopedStyles.Length;
        public string? PhysicalPath => null;
        public string Name => "styles.css";
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public bool IsDirectory => false;

        public Stream CreateReadStream() => new MemoryStream(Encoding.UTF8.GetBytes(ScopedStyles));
    }
}

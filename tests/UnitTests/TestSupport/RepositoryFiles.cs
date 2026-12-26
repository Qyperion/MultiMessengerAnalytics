using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal static class RepositoryFiles
{
    private static readonly Lazy<string> RootDirectory = new(FindRoot);

    public static string Root => RootDirectory.Value;

    public static string PathOf(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <param name="fileName">In <c>wwwroot/js</c> of the app.</param>
    public static Task<string> ReadScriptAsync(string fileName) =>
        File.ReadAllTextAsync(PathOf("src", "Application", "wwwroot", "js", fileName), TestContext.Current.CancellationToken);

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MultiMessengerAnalytics.slnx")))
                return directory.FullName;
        }

        throw new InvalidOperationException($"MultiMessengerAnalytics.slnx not found above {AppContext.BaseDirectory}.");
    }
}

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

internal static class E2EPaths
{
    private const string SolutionFile = "MultiMessengerAnalytics.slnx";

    // Windows still counts a path's letters.
    private const int MaxFolderLength = 120;

    public static string Repository { get; } = FindRepository();

    /// <summary>Beside the results the test platform writes, so the same ignore rule keeps both out of git.</summary>
    public static string Artifacts { get; } = Path.Combine(AppContext.BaseDirectory, "TestResults", "e2e");

    /// <summary>Where a failed test leaves its trace and its page. The CI uploads the folder, and an upload takes no
    /// quote or colon, which the arguments of a theory bring.</summary>
    public static string ArtifactsOf(string testName) =>
        Path.Combine(Artifacts, string.Concat(testName.Take(MaxFolderLength)
            .Select(character => char.IsLetterOrDigit(character) || character is '.' or '-' ? character : '_')));

    private static string FindRepository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFile)))
                return directory.FullName;
        }

        throw new InvalidOperationException($"No folder above {AppContext.BaseDirectory} holds {SolutionFile}.");
    }
}

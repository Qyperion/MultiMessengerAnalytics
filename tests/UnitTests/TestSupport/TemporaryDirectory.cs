namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal sealed class TemporaryDirectory : IDisposable
{
    private TemporaryDirectory(string directoryPath)
    {
        DirectoryPath = directoryPath;
    }

    public string DirectoryPath { get; }

    public static TemporaryDirectory Create(bool createDirectory = true)
    {
        var directoryPath = Path.Combine(
            Path.GetTempPath(),
            "MultiMessengerAnalytics.UnitTests",
            Guid.NewGuid().ToString("N"));

        if (createDirectory)
            Directory.CreateDirectory(directoryPath);

        return new TemporaryDirectory(directoryPath);
    }

    public string GetFilePath(string fileName)
    {
        return Path.Combine(DirectoryPath, fileName);
    }

    public void Dispose()
    {
        if (!Directory.Exists(DirectoryPath))
            return;

        try
        {
            Directory.Delete(DirectoryPath, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Windows keeps a file locked until an undisposed LiteDatabase or FileStream over it is finalized.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}

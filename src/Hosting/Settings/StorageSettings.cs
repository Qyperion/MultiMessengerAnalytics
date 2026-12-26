namespace MultiMessengerAnalytics.Hosting.Settings;

public class StorageSettings : IStorageSettings
{
    public string RootDirectory
    {
        get => string.IsNullOrWhiteSpace(field)
            // Verified, a folder a Linux user does not have yet comes back empty, and the data would land beside the app.
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                "MultiMessengerAnalytics")
            : field;
        set;
    }

    public string CacheDbFileName { get; set; } = "cache.db";
    public string AuthDbFileName { get; set; } = "auth.db";
    public string DiagnosticsDbFileName { get; set; } = "diagnostics.db";
    public string JwtKeyFileName { get; set; } = "jwt.key";

    public string CacheDbPath => Resolve(CacheDbFileName);
    public string AuthDbPath => Resolve(AuthDbFileName);
    public string DiagnosticsDbPath => Resolve(DiagnosticsDbFileName);
    public string JwtKeyPath => Resolve(JwtKeyFileName);

    public string Resolve(string path) => Path.Combine(RootDirectory, path);

    /// <summary>Opens the folder to its user alone: outside Windows the keys lie in it as they are, and Windows keeps a
    /// folder of the profile to its user by itself. One already there keeps the permissions it has.</summary>
    internal void CreateRootDirectory()
    {
        if (!OperatingSystem.IsWindows())
            Directory.CreateDirectory(RootDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}

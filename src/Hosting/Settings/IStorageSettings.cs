namespace MultiMessengerAnalytics.Hosting.Settings;

public interface IStorageSettings
{
    string RootDirectory { get; }
    string CacheDbFileName { get; }
    string DiagnosticsDbFileName { get; }

    string CacheDbPath { get; }
    string AuthDbPath { get; }
    string DiagnosticsDbPath { get; }
    string JwtKeyPath { get; }

    /// <summary>A relative path lands in <see cref="RootDirectory"/>; an absolute one is kept.</summary>
    string Resolve(string path);
}

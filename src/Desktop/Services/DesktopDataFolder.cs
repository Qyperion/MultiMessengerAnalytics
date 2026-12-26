using Microsoft.Extensions.Options;

using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.Hosting.Settings;
using MultiMessengerAnalytics.Infrastructure.Logging.LogConfiguration;

using System.Diagnostics;

namespace MultiMessengerAnalytics.Desktop.Services;

internal sealed class DesktopDataFolder(IStorageSettings storage, IOptions<LoggerOptions> logging) : DataFolder(storage, logging)
{
    public const string WindowProfileFolder = "WebView2";

    public override bool CanOpen => true;

    protected override string? WindowCacheFolder => OperatingSystem.IsWindows() ? WindowProfileFolder : null;

    public override Task OpenAsync()
    {
        Directory.CreateDirectory(Path);

        // Not through the shell on Windows: given a folder's path it would start an exe of the same name beside it.
        var opening = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("explorer.exe") { ArgumentList = { Path } }
            : new ProcessStartInfo(Path) { UseShellExecute = true };
        using var fileManager = Process.Start(opening);
        return Task.CompletedTask;
    }
}

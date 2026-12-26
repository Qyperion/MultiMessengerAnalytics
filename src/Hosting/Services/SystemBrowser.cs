using Serilog;

using System.ComponentModel;
using System.Diagnostics;

namespace MultiMessengerAnalytics.Hosting.Services;

public static class SystemBrowser
{
    /// <summary>Only a web address goes to the shell: anything else it would run as a program or open as a file.</summary>
    public static bool IsWebAddress(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);

    public static void Open(string url)
    {
        if (!IsWebAddress(url))
            throw new ArgumentException("Not a web address.", nameof(url));

        using var browser = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    /// <summary>For a caller nobody waits for: a system that has nothing to open the address with is told in the log.</summary>
    public static void TryOpen(string url)
    {
        try
        {
            Open(url);
        }
        catch (Win32Exception exception)
        {
            // Without its query: the link that lets a browser in keeps its ticket there.
            Log.Warning(exception, "Failed to open {Url} in the system browser", new Uri(url).GetLeftPart(UriPartial.Path));
        }
    }
}

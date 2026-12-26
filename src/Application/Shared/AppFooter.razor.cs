using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

using System.Reflection;

namespace MultiMessengerAnalytics.Application.Shared;

public class AppFooterComponent : ComponentBase
{
    protected static string Note { get; } =
        ReadReleaseVersion() is { } version ? $"{BrowserTitle.Tagline} · version {version}" : BrowserTitle.Tagline;

    // The informational version carries the commit hash after '+'.
    private static string? ReadReleaseVersion()
    {
        var assembly = Assembly.GetEntryAssembly() ?? typeof(AppFooterComponent).Assembly;
        var release = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];
        return string.IsNullOrWhiteSpace(release) ? null : release;
    }
}

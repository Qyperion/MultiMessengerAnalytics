using MultiMessengerAnalytics.Hosting.Services;

namespace MultiMessengerAnalytics.Desktop.Services;

internal sealed class SystemBrowserLinkOpener : ExternalLinkOpener
{
    public override bool OpensInSystemBrowser => true;

    public override Task OpenAsync(string url)
    {
        SystemBrowser.Open(url);
        return Task.CompletedTask;
    }
}

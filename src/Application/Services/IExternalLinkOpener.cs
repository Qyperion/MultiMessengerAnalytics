namespace MultiMessengerAnalytics.Application.Services;

/// <summary>The desktop app hands a link to the system browser: its own window has no address bar and no way back.</summary>
public interface IExternalLinkOpener
{
    bool OpensInSystemBrowser { get; }

    Task OpenAsync(string url);
}

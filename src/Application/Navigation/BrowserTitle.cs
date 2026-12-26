namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>The browser tab and the desktop window show it; a page names itself the way its own header does.</summary>
public static class BrowserTitle
{
    public const string AppName = "MultiMessenger Analytics";

    public const string Tagline = "Open source · runs on your computer · not affiliated with any messenger";

    /// <summary>A page whose name is not known yet keeps the bare app name.</summary>
    public static string Of(string? pageName) => string.IsNullOrEmpty(pageName) ? AppName : $"{pageName} — {AppName}";

    public static string Loading(string? conversationName) =>
        Of(string.IsNullOrEmpty(conversationName) ? "Loading…" : $"Loading {conversationName}…");
}

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page that starts signed out: its tests sign in themselves.</summary>
public sealed class AppPage(AppHost host, AppBrowser browser) : BrowserPage(host, browser);

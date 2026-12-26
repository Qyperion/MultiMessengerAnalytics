namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page that starts signed out on a Web host of its own (<see cref="HostOfItsOwnPage"/>).</summary>
public sealed class OwnHostPage(AppBrowser browser) : HostOfItsOwnPage(new AppHost(HostProject.Web), browser);

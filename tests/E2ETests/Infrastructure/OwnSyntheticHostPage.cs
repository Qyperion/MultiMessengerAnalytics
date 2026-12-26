namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page that starts signed out on a test host with the made-up live messenger of its own
/// (<see cref="HostOfItsOwnPage"/>).</summary>
public sealed class OwnSyntheticHostPage(AppBrowser browser) : HostOfItsOwnPage(new AppHost(HostProject.Synthetic), browser);

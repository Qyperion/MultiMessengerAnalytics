namespace MultiMessengerAnalytics.Application.Models;

/// <summary>On in a host that shows one made-up account to every visitor and stores nothing they do. Pages ask this,
/// never the configuration.</summary>
public sealed record DemoMode(bool IsOn);

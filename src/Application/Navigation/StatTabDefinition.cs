using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Navigation;

/// <summary>A group tab's <see cref="ComponentType"/> is null; keys and order are part of the URL state.</summary>
public sealed record StatTabDefinition(
    string Key,
    string Title,
    Icon Icon,
    Type? ComponentType,
    IReadOnlyList<StatTabDefinition> Children);

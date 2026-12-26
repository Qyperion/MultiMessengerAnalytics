using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;

/// <param name="OtherName">The provider's own name of an <see cref="ServiceEventKind.Other"/> event; null otherwise.</param>
/// <param name="TopActorUserId">Null when the source told no one's name for any of them.</param>
/// <param name="Values">The most frequent values first: new settings, gift kinds, topic titles.</param>
public sealed record ServiceEventSummary(
    ServiceEventKind Kind,
    string? OtherName,
    int Count,
    DateTime First,
    DateTime Last,
    string? TopActorUserId,
    int TopActorCount,
    IReadOnlyList<string> Values);

/// <summary>A chat's service lines other than member events, renames, calls, invites to group calls and pins, by kind.</summary>
public sealed class ServiceEventStatistics
{
    private const int ValuesShown = 3;

    /// <summary>Most frequent first; only kinds that happened.</summary>
    public IReadOnlyList<ServiceEventSummary> ByKind { get; }

    public ServiceEventStatistics(IReadOnlyCollection<Message> messages)
    {
        var events = new List<(DateTime Date, MessageServiceEvent Event)>();
        foreach (var message in messages)
        {
            if (message.ServiceEvent is { Kind: not (ServiceEventKind.Pinned or ServiceEventKind.GroupCallInvite) } serviceEvent)
                events.Add((message.Date, serviceEvent));
        }

        ByKind = events
            .GroupBy(entry => (entry.Event.Kind, OtherName: entry.Event.Kind == ServiceEventKind.Other ? entry.Event.Value : null))
            .Select(group => Summarize(group.Key.Kind, group.Key.OtherName, group.ToList()))
            .OrderByDescending(summary => summary.Count)
            .ThenBy(summary => summary.First)
            .ToList();
    }

    private static ServiceEventSummary Summarize(
        ServiceEventKind kind, string? otherName, List<(DateTime Date, MessageServiceEvent Event)> events)
    {
        var topActor = events
            .Where(entry => entry.Event.ActorUserId is not null)
            .GroupBy(entry => entry.Event.ActorUserId)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        var values = kind == ServiceEventKind.Other
            ? []
            : events
                .Select(entry => entry.Event.Value)
                .OfType<string>()
                .Where(value => value.Length > 0)
                .GroupBy(value => value, StringComparer.Ordinal)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .Take(ValuesShown)
                .Select(group => group.Key)
                .ToList();

        return new ServiceEventSummary(
            kind,
            otherName,
            events.Count,
            events.Min(entry => entry.Date),
            events.Max(entry => entry.Date),
            topActor?.Key,
            topActor?.Count() ?? 0,
            values);
    }
}

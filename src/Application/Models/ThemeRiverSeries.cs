namespace MultiMessengerAnalytics.Application.Models;

/// <summary><paramref name="EntityId"/> keys into the id space of <c>UserNames</c>/<c>UserColors</c>; a month key is
/// the first day of the month.</summary>
public sealed record ThemeRiverSeries(string EntityId, IReadOnlyDictionary<DateOnly, int> MonthlyCounts);

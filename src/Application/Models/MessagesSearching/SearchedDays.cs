namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

/// <summary>The date range a search ran with, both ends inclusive; a null end is open.</summary>
public readonly record struct SearchedDays(DateOnly? First, DateOnly? Last)
{
    public DateTime?[] ToDateRange() => [First?.ToDateTime(TimeOnly.MinValue), Last?.ToDateTime(TimeOnly.MinValue)];
}

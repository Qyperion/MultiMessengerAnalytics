namespace MultiMessengerAnalytics.Application.Models;

public sealed record OverviewStatsSection(string Title, IReadOnlyList<TableStatItem> Rows);

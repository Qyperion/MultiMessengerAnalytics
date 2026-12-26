namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

public sealed record ActiveAuthorsPoint
{
    public required DateTime PeriodStart { get; init; }

    public int DistinctAuthors { get; init; }

    /// <summary>Only messages with a non-empty sender.</summary>
    public int MessagesCount { get; init; }
}

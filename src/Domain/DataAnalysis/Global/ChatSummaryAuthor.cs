namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>A group's author over all its history.</summary>
public sealed record ChatSummaryAuthor
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int MessagesCount { get; init; }

    /// <summary>False also where the source does not tell a bot from a person.</summary>
    public bool IsBot { get; init; }
}

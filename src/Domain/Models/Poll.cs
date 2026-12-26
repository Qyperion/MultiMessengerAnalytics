namespace MultiMessengerAnalytics.Domain.Models;

/// <summary>Votes are a snapshot as of the fetch.</summary>
public sealed record Poll
{
    public string Question { get; init; } = string.Empty;
    public bool IsClosed { get; init; }
    public bool IsQuiz { get; init; }
    public bool IsMultipleChoice { get; init; }

    /// <summary>Null when the source gave no results.</summary>
    public int? TotalVoters { get; init; }

    public IReadOnlyList<PollOption> Options { get; init; } = [];

    /// <summary>The share of the poll's voters who chose the option, 0..1; null for no option and where the source
    /// gave no results or nobody voted.</summary>
    public double? ShareOf(PollOption? option) =>
        option?.Voters is { } voters && TotalVoters is > 0 and var total ? (double)voters / total : null;
}

public sealed record PollOption
{
    public string Text { get; init; } = string.Empty;

    /// <summary>Null when the source gave no results.</summary>
    public int? Voters { get; init; }

    /// <summary>The account owner voted for it.</summary>
    public bool IsChosen { get; init; }
}

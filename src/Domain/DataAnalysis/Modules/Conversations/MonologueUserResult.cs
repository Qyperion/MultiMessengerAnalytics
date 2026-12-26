namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed record MonologueUserResult
{
    public required string UserId { get; init; }
    public required string Username { get; init; }

    public int MonologuesCount { get; init; }

    /// <summary>In messages.</summary>
    public int LongestMonologueLength { get; init; }

    public double AverageMonologueLength { get; init; }

    /// <summary>Of the user's messages.</summary>
    public double MonologueMessagesPercentage { get; init; }

    /// <summary>Starts at the minimum length, so the counts sum to <see cref="MonologuesCount"/>.</summary>
    public IReadOnlyDictionary<string, int> LengthBuckets { get; init; } = new Dictionary<string, int>();
}

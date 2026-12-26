namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

public sealed record PunctuationFingerprint
{
    /// <summary>Share of all the user's marks, 0..1.</summary>
    public IReadOnlyDictionary<char, double> PunctuationDistribution { get; init; } = new Dictionary<char, double>();

    public int TotalPunctuationCount { get; init; }

    public int MultiDotsCount { get; init; }

    public int MultiExclamationCount { get; init; }

    public int MultiQuestionCount { get; init; }

    public int InterrobangCount { get; init; }

    /// <summary>Null without a text message.</summary>
    public double? MultiPunctuationMessagesPercentage { get; init; }
}

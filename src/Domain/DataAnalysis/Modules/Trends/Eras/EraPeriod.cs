using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Eras;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

/// <summary>One week of the series with the counts every measure of an era is folded from.</summary>
public sealed class EraPeriod
{
    public required DateTime Start { get; init; }

    public int Messages { get; internal set; }
    public int FirstParticipantMessages { get; internal set; }
    public int Restarts { get; internal set; }
    public int FirstParticipantRestarts { get; internal set; }
    public int TextMessages { get; internal set; }
    public long TextChars { get; internal set; }
    public int ActiveMembers { get; internal set; }

    /// <summary>Minutes, in the order the answers came.</summary>
    public IReadOnlyList<double> AnswerMinutes => Answers;

    internal List<double> Answers { get; } = [];

    internal HashSet<string> Authors { get; } = new(StringComparer.Ordinal);

    /// <summary>Null where the week holds too little to measure.</summary>
    public double? ValueOf(EraDimension dimension) => dimension switch
    {
        EraDimension.Volume => Messages,
        EraDimension.Balance => Messages >= MinMessagesForWeekShare ? (double)FirstParticipantMessages / Messages : null,
        EraDimension.ReplyTime => AnswerMinutes.Count >= MinAnswersForWeekMedian ? AnswerMinutes.Median(minutes => minutes) : null,
        EraDimension.Initiative => Restarts >= MinRestartsForWeekShare ? (double)FirstParticipantRestarts / Restarts : null,
        EraDimension.MessageLength => TextMessages >= MinTextMessagesForWeekLength ? (double)TextChars / TextMessages : null,
        EraDimension.ActiveMembers => ActiveMembers,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null),
    };
}

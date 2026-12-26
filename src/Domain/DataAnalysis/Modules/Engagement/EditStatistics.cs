using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

public sealed class EditStatistics
{
    public int EditedMessagesCount { get; private set; }

    public int TotalMessages { get; private set; }

    public double EditPercentage { get; private set; }

    public double? AverageTimeToEditMinutes { get; private set; }

    public double? MedianTimeToEditMinutes { get; private set; }

    public double? FastestEditMinutes { get; private set; }

    public double? SlowestEditMinutes { get; private set; }

    public int QuickEditsCount { get; private set; }

    public int LateEditsCount { get; private set; }

    public IReadOnlyList<MinuteBucket> EditTimeBuckets { get; private set; } = [];

    /// <param name="knowsEditTimes">An edit date is the edit's own; else it only marks the message as edited, and
    /// how long after sending the edits came is left unknown.</param>
    public EditStatistics(MessagesCache cache, bool knowsEditTimes = true)
    {
        CalculateStats(cache.AllMessages, knowsEditTimes);
    }

    private void CalculateStats(IReadOnlyCollection<Message> messages, bool knowsEditTimes)
    {
        TotalMessages = messages.Count;

        var minutesToEdit = messages
            .Select(message => (message.EditDate - message.Date)?.TotalMinutes)
            .OfType<double>()
            .ToList();
        EditedMessagesCount = minutesToEdit.Count;
        EditPercentage = PercentageShares.Of(EditedMessagesCount, TotalMessages);

        if (!knowsEditTimes || minutesToEdit.IsEmpty())
            return;

        var editTimes = new List<double>();

        foreach (var editTime in minutesToEdit)
        {
            if (editTime >= 0)
            {
                editTimes.Add(editTime);

                if (editTime < StatisticsConstants.Edits.QuickEditUnderMinutes)
                    QuickEditsCount++;
                else if (editTime >= StatisticsConstants.Edits.LateEditMinMinutes)
                    LateEditsCount++;
            }
        }

        if (editTimes.IsEmpty())
            return;

        AverageTimeToEditMinutes = editTimes.Average();
        FastestEditMinutes = editTimes.Min();
        SlowestEditMinutes = editTimes.Max();

        MedianTimeToEditMinutes = editTimes.Median(x => x);
        EditTimeBuckets = MinuteHistogram.Count(editTimes, StatisticsConstants.Edits.TimeBuckets);
    }
}

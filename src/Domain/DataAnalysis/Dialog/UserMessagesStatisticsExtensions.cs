namespace MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

public static class UserMessagesStatisticsExtensions
{
    extension(UserMessagesStatistics statistics)
    {
        /// <summary>Only the whole-dialog aggregate has no user: the one place that guarantee is written.</summary>
        public string MemberId => statistics.User!.Id;
    }

    extension(IEnumerable<UserMessagesStatistics> statistics)
    {
        /// <summary>Every scope but the whole-dialog aggregate, in their order.</summary>
        public IEnumerable<UserMessagesStatistics> Participants() => statistics.Where(stats => stats.User is not null);
    }
}

namespace MultiMessengerAnalytics.Domain.MessagesSearching.Models;

public abstract class MessagesSearchOptions
{
    /// <summary>A channel's posts go by <see cref="DataAnalysis.Channel.PostAttribution.Id"/>, as its authors do.</summary>
    public IEnumerable<string>? FromUsersIds { get; set; }

    /// <summary>Inclusive, by the date a message shows.</summary>
    public DateOnly? FirstDay { get; set; }

    /// <summary>Inclusive: every message of that day counts, not only those sent at midnight.</summary>
    public DateOnly? LastDay { get; set; }
}

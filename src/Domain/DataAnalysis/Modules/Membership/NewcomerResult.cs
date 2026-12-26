namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;

/// <summary>One row per join event, so a re-joiner has several, each counted from its own join.</summary>
/// <param name="JoinedBeforeHistory">The join predates the loaded history's first message, so the newcomer's first days
/// are not in it: the time to their first message, the reply to it and the messages of their first days are null.</param>
public sealed record NewcomerResult(
    string UserId,
    DateTime JoinDate,
    bool JoinedBeforeHistory,
    DateTime? FirstMessageDate,
    TimeSpan? TimeToFirstMessage,
    bool? FirstMessageGotReply,
    int? MessagesInFirstDays);

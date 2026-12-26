using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Participants, then the "×", then the aggregate: the ratio sits next to the values it divides.</summary>
public static class ComparisonColumns
{
    public static IReadOnlyList<UserMessagesStatistics> Participants(IEnumerable<UserMessagesStatistics> users) =>
        [.. users.Participants()];

    /// <summary>Null with one participant: the whole chat is that person, so its column would repeat theirs.</summary>
    public static UserMessagesStatistics? Aggregate(IEnumerable<UserMessagesStatistics> users) =>
        HasOneParticipant(users) ? null : users.FirstOrDefault(user => user.User is null);

    /// <summary>Saved Messages, or a chat only one side ever wrote in.</summary>
    public static bool HasOneParticipant(IEnumerable<UserMessagesStatistics> users) =>
        users.Participants().Count() == 1;
}

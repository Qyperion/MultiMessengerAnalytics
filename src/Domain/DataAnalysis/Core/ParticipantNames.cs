using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

internal static class ParticipantNames
{
    public static IReadOnlyDictionary<string, string> ById(IEnumerable<User> users) => users
        .Where(user => !string.IsNullOrEmpty(user.Id))
        .GroupBy(user => user.Id, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.First().FullName, StringComparer.Ordinal);

    /// <summary>"—" only for an author outside the roster: a roster user's name is never empty.</summary>
    public static string NameOrDash(IReadOnlyDictionary<string, string> nameById, string userId) =>
        nameById.TryGetValue(userId, out var name) && !string.IsNullOrWhiteSpace(name) ? name : Placeholder.Missing;
}

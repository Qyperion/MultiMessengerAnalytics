using MultiMessengerAnalytics.Domain.Models;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.SharedPeople;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <param name="GroupIds">The busiest of the person's groups first.</param>
public sealed record SharedGroupPerson(string Id, string Name, IReadOnlyList<string> GroupIds, int MessagesCount);

/// <param name="Jaccard">Shared people over the people of either group, 0..1.</param>
public sealed record SharedGroupPair(string FirstGroupId, string SecondGroupId, int SharedPeople, double Jaccard);

/// <summary>
/// The people besides the owner who wrote in several of the owner's groups, matched by their account id, and the pairs of
/// groups that share the most people: by the share of their people, tiny groups would lead. A bot is no
/// person and counts in neither. Read from the groups' summaries on display, never stored.
/// </summary>
public sealed class SharedGroupPeople
{
    public IReadOnlyList<SharedGroupPerson> People { get; }

    public IReadOnlyList<SharedGroupPair> Pairs { get; }

    /// <param name="ownerUserId">Left out of every group; null when the owner is not known.</param>
    public SharedGroupPeople(IEnumerable<ChatSummary> groups, string? ownerUserId)
    {
        ArgumentNullException.ThrowIfNull(groups);

        var authorsByGroup = groups
            .Where(group => group.Authors.Count > 0)
            .ToDictionary(
                group => group.DialogId,
                group => group.Authors
                    .Where(author => !author.IsBot && !string.Equals(author.Id, ownerUserId, StringComparison.Ordinal))
                    .ToList(),
                StringComparer.Ordinal);

        People = BuildPeople(authorsByGroup);
        Pairs = BuildPairs(authorsByGroup);
    }

    private static List<SharedGroupPerson> BuildPeople(Dictionary<string, List<ChatSummaryAuthor>> authorsByGroup) =>
    [
        .. authorsByGroup
            .SelectMany(group => group.Value.Select(author => (GroupId: group.Key, Author: author)))
            .GroupBy(entry => entry.Author.Id, StringComparer.Ordinal)
            .Where(person => person.Count() >= MinGroups)
            .Select(person =>
            {
                var busiestFirst = person
                    .OrderByDescending(entry => entry.Author.MessagesCount)
                    .ThenBy(entry => entry.GroupId, StringComparer.Ordinal)
                    .ToList();
                return new SharedGroupPerson(
                    person.Key,
                    NameOf(busiestFirst.Select(entry => entry.Author.Name).ToList()),
                    [.. busiestFirst.Select(entry => entry.GroupId)],
                    busiestFirst.Sum(entry => entry.Author.MessagesCount));
            })
            .OrderByDescending(person => person.GroupIds.Count)
            .ThenByDescending(person => person.MessagesCount)
            .ThenBy(person => person.Id, StringComparer.Ordinal),
    ];

    // A group names an author missing from its roster as a deleted account: another group may still know the name.
    private static string NameOf(IReadOnlyList<string> namesBusiestFirst) =>
        namesBusiestFirst.FirstOrDefault(name => !name.StartsWith(User.DeletedAccountName, StringComparison.Ordinal))
        ?? namesBusiestFirst[0];

    private static List<SharedGroupPair> BuildPairs(Dictionary<string, List<ChatSummaryAuthor>> authorsByGroup)
    {
        var groups = authorsByGroup
            .Select(group => (Id: group.Key, People: group.Value.Select(author => author.Id).ToHashSet(StringComparer.Ordinal)))
            .OrderBy(group => group.Id, StringComparer.Ordinal)
            .ToList();

        var pairs = new List<SharedGroupPair>();
        for (int first = 0; first < groups.Count; first++)
        {
            for (int second = first + 1; second < groups.Count; second++)
            {
                int shared = groups[first].People.Count(groups[second].People.Contains);
                if (shared < MinSharedPeople)
                    continue;

                int either = groups[first].People.Count + groups[second].People.Count - shared;
                pairs.Add(new SharedGroupPair(groups[first].Id, groups[second].Id, shared, (double)shared / either));
            }
        }

        return
        [
            .. pairs
                .OrderByDescending(pair => pair.SharedPeople)
                .ThenByDescending(pair => pair.Jaccard)
                .ThenBy(pair => pair.FirstGroupId, StringComparer.Ordinal)
                .ThenBy(pair => pair.SecondGroupId, StringComparer.Ordinal)
                .Take(MaxPairs),
        ];
    }
}

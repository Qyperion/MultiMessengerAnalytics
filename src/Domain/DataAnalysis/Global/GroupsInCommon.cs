namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public sealed record CommonGroup(ChatSummary Group, int TheirMessagesCount);

/// <summary>
/// The owner's groups a person wrote in, matched by their account id among each group's kept authors. Read from the
/// groups' summaries on display, never stored.
/// </summary>
public sealed class GroupsInCommon
{
    private readonly Dictionary<string, List<CommonGroup>> _byPerson = new(StringComparer.Ordinal);

    /// <param name="ownerUserId">Shares no group with anyone here; null when the owner is not known.</param>
    public GroupsInCommon(IEnumerable<ChatSummary> groups, string? ownerUserId)
    {
        ArgumentNullException.ThrowIfNull(groups);

        foreach (var group in groups)
        {
            foreach (var author in group.Authors)
            {
                if (author.MessagesCount == 0 || string.Equals(author.Id, ownerUserId, StringComparison.Ordinal))
                    continue;

                if (!_byPerson.TryGetValue(author.Id, out var list))
                    _byPerson[author.Id] = list = [];
                list.Add(new CommonGroup(group, author.MessagesCount));
            }
        }

        foreach (var list in _byPerson.Values)
        {
            list.Sort((left, right) => right.TheirMessagesCount != left.TheirMessagesCount
                ? right.TheirMessagesCount.CompareTo(left.TheirMessagesCount)
                : StringComparer.Ordinal.Compare(left.Group.DialogId, right.Group.DialogId));
        }
    }

    public bool IsEmpty => _byPerson.Count == 0;

    /// <summary>Where the person wrote most first.</summary>
    public IReadOnlyList<CommonGroup> With(string personId) => _byPerson.GetValueOrDefault(personId) ?? [];
}

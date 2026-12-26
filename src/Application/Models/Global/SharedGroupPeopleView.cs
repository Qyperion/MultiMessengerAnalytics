using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="PrivateChatId">The private chat with the person, where the chat list has one.</param>
public sealed record SharedPersonRow(
    string Id, string Name, int GroupsCount, string GroupNames, int MessagesCount, string? PrivateChatId);

/// <param name="LinksCount">A person's groups, or a group's people of the graph.</param>
/// <param name="DialogId">The chat a click opens: the group, or the private chat with the person where the chat list has
/// one.</param>
public sealed record SharedGraphNode(string Id, string Name, bool IsGroup, int LinksCount, string? DialogId);

public sealed record SharedGraphLink(string PersonNodeId, string GroupNodeId);

/// <param name="OverlapPercentage">The Jaccard index, 0..100.</param>
public sealed record SharedGroupPairRow(
    string FirstChatKey, string FirstName, string SecondChatKey, string SecondName, int SharedPeople, double OverlapPercentage);

public sealed class SharedGroupPeopleView
{
    private const string GroupNameSeparator = " · ";

    /// <summary>The people with the most groups; past them the force layout turns into a ball of lines.</summary>
    public const int MaxGraphPeople = 150;

    private const string PersonNodePrefix = "p:";
    private const string GroupNodePrefix = "g:";

    public IReadOnlyList<SharedPersonRow> People { get; }

    public IReadOnlyList<SharedGroupPairRow> Pairs { get; }

    /// <summary>The groups first, then the people, the most linked first.</summary>
    public IReadOnlyList<SharedGraphNode> GraphNodes { get; }

    public IReadOnlyList<SharedGraphLink> GraphLinks { get; }

    public bool GraphIsCut => People.Count > MaxGraphPeople;

    /// <param name="privateChats">The partner's name by the id of each private chat on the chat list: a private chat's
    /// id is its partner's.</param>
    public SharedGroupPeopleView(
        GlobalAnalysisResult result, GlobalChatNames chatNames, string? ownerUserId, IReadOnlyDictionary<string, string> privateChats)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(chatNames);
        ArgumentNullException.ThrowIfNull(privateChats);

        var rows = result.ChatRows.ToDictionary(row => row.Summary.DialogId, StringComparer.Ordinal);
        var shared = new SharedGroupPeople(result.ChatRows.Select(row => row.Summary), ownerUserId);

        People =
        [
            .. shared.People.Select(person => new SharedPersonRow(
                person.Id,
                MemberDisplayName.Of(privateChats.GetValueOrDefault(person.Id) ?? person.Name, person.Id),
                person.GroupIds.Count,
                string.Join(GroupNameSeparator, person.GroupIds.Select(id => chatNames.Of(rows[id]))),
                person.MessagesCount,
                privateChats.ContainsKey(person.Id) ? person.Id : null)),
        ];

        var graphPeople = shared.People.Take(MaxGraphPeople).ToList();
        GraphLinks =
        [
            .. graphPeople.SelectMany(person => person.GroupIds.Select(groupId =>
                new SharedGraphLink(PersonNodePrefix + person.Id, GroupNodePrefix + groupId))),
        ];
        GraphNodes =
        [
            .. graphPeople
                .SelectMany(person => person.GroupIds)
                .GroupBy(groupId => groupId, StringComparer.Ordinal)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new SharedGraphNode(GroupNodePrefix + group.Key, chatNames.Of(rows[group.Key]), true, group.Count(), group.Key)),
            .. People.Take(MaxGraphPeople).Select(person => new SharedGraphNode(
                PersonNodePrefix + person.Id, person.Name, false, person.GroupsCount, person.PrivateChatId)),
        ];

        Pairs =
        [
            .. shared.Pairs.Select(pair => new SharedGroupPairRow(
                GlobalPresentationContext.ChatKey(rows[pair.FirstGroupId]),
                chatNames.Of(rows[pair.FirstGroupId]),
                GlobalPresentationContext.ChatKey(rows[pair.SecondGroupId]),
                chatNames.Of(rows[pair.SecondGroupId]),
                pair.SharedPeople,
                100.0 * pair.Jaccard)),
        ];
    }
}

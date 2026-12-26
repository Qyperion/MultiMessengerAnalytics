using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Where the query sits in a name or a username, for the highlight.</summary>
public readonly record struct TextMatch(int Start, int Length)
{
    public static TextMatch? In(string? value, string text)
    {
        var start = string.IsNullOrEmpty(value) ? -1 : value.IndexOf(text, StringComparison.OrdinalIgnoreCase);
        return start < 0 ? null : new TextMatch(start, text.Length);
    }
}

/// <param name="List">The list the chat sits in: a group and a channel may share an id.</param>
public sealed record ChatFinderHit(DialogListLink List, string Id, string Name)
{
    public TextMatch? NameMatch { get; init; }

    /// <summary>Set only when the query was found in the handle and not in the name.</summary>
    public string? UserName { get; init; }

    public TextMatch? UserNameMatch { get; init; }

    public string? PhotoSrc { get; init; }

    public bool IsSavedMessages { get; init; }

    /// <summary>Null where the messenger tells no member list or no count for this group.</summary>
    public int? MembersCount { get; init; }

    public int? MessagesCount { get; init; }

    public DateTime? LastMessageDate { get; init; }

    public string Route => List == ConversationLists.Channels ? AppRoutes.ChannelLoading(Id) : AppRoutes.DialogLoading(Id);
}

public sealed record ChatFinderGroup(DialogListLink List, int Count, IReadOnlyList<ChatFinderHit> Hits)
{
    public bool HasMore => Count > Hits.Count;
}

/// <summary>A row the arrows stop at: a chat, or the group's "Show all" when <paramref name="Hit"/> is null.</summary>
public sealed record ChatFinderStop(ChatFinderGroup Group, ChatFinderHit? Hit);

/// <summary>The chats whose name, or handle where the messenger tells people's contacts, holds the query: a group per
/// list in the menu's order, names that start with it first, then the busiest.</summary>
public static class ChatFinderResults
{
    public const int HitsPerGroup = 4;

    /// <summary>Reads the conversation arrays anew on every call: a list refresh replaces them wholesale.</summary>
    public static IReadOnlyList<ChatFinderGroup> Find(ScopedAppState appState, string? query)
    {
        var text = query?.Trim();
        if (string.IsNullOrEmpty(text))
            return [];

        var services = appState.Services;
        var tellsContacts = services.Tells(ProviderData.PeopleContacts);
        var tellsMembers = services.Tells(ProviderData.Roster);

        IEnumerable<(DialogListLink List, IEnumerable<ChatFinderHit> Candidates)> lists =
        [
            (ConversationLists.PrivateChats, Dialogs(appState, ConversationLists.PrivateChats)),
            (ConversationLists.Bots, Dialogs(appState, ConversationLists.Bots)),
            (ConversationLists.Groups, appState.Chats.Select(chat => Group(chat, tellsMembers))),
            (ConversationLists.Channels, appState.Channels.Select(Channel)),
        ];

        return [.. lists
            .Where(list => services.Offers(list.List.Kind))
            .Select(list => GroupOf(list.List, list.Candidates, text, tellsContacts))
            .OfType<ChatFinderGroup>()];
    }

    /// <summary>In the panel's order: a group's chats, then its "Show all" when it holds more than it shows.</summary>
    public static IReadOnlyList<ChatFinderStop> StopsOf(IReadOnlyList<ChatFinderGroup> groups) => [.. groups.SelectMany(StopsOf)];

    private static IEnumerable<ChatFinderStop> StopsOf(ChatFinderGroup group)
    {
        foreach (var hit in group.Hits)
            yield return new ChatFinderStop(group, hit);

        if (group.HasMore)
            yield return new ChatFinderStop(group, null);
    }

    private static ChatFinderGroup? GroupOf(DialogListLink list, IEnumerable<ChatFinderHit> candidates, string text, bool tellsContacts)
    {
        var hits = candidates
            .Select(candidate => Matched(candidate, text, tellsContacts))
            .OfType<ChatFinderHit>()
            .OrderByDescending(hit => hit.NameMatch is { Start: 0 })
            .ThenByDescending(hit => hit.MessagesCount ?? -1)
            .ToList();

        return hits.Count == 0 ? null : new ChatFinderGroup(list, hits.Count, [.. hits.Take(HitsPerGroup)]);
    }

    private static ChatFinderHit? Matched(ChatFinderHit candidate, string text, bool tellsContacts)
    {
        if (TextMatch.In(candidate.Name, text) is { } nameMatch)
            return candidate with { NameMatch = nameMatch, UserName = null };

        return tellsContacts && UsernameLabel.Match(candidate.UserName, text) is { } userNameMatch
            ? candidate with { UserNameMatch = userNameMatch }
            : null;
    }

    private static IEnumerable<ChatFinderHit> Dialogs(ScopedAppState appState, DialogListLink list) => appState.Dialogs
        .Where(list.Holds)
        .Select(dialog => new DialogTableRowViewModel(dialog, appState.OwnerUserId, appState.Services.OwnChatName))
        .Select(row => new ChatFinderHit(list, row.ConversationId, row.Name)
        {
            UserName = row.UserName,
            PhotoSrc = row.PhotoSrc,
            IsSavedMessages = row.IsSavedMessages,
            MessagesCount = row.MessagesCount,
            LastMessageDate = row.LastMessageDate,
        });

    private static ChatFinderHit Group(DtoChat chat, bool tellsMembers)
    {
        var row = new GroupTableRowViewModel(chat);
        return new ChatFinderHit(ConversationLists.Groups, row.ConversationId, row.Name)
        {
            PhotoSrc = row.PhotoSrc,
            MembersCount = tellsMembers ? row.ReportedMembersCount : null,
            MessagesCount = row.MessagesCount,
            LastMessageDate = row.LastMessageDate,
        };
    }

    private static ChatFinderHit Channel(DtoChannel channel)
    {
        var row = new ChannelTableRowViewModel(channel);
        return new ChatFinderHit(ConversationLists.Channels, row.ConversationId, row.Name)
        {
            UserName = row.Username,
            PhotoSrc = row.PhotoSrc,
            MessagesCount = row.MessagesCount,
            LastMessageDate = row.LastMessageDate,
        };
    }
}

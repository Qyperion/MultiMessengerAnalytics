using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Forwards;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

public readonly record struct ContentChat(DialogKind Kind, string DialogId);

public sealed record PassedOnSource(string Name, bool IsHidden, int Forwards, int Chats, ContentChat TopChat, int TopChatForwards);

public sealed record ContentRoute(ContentChat From, ContentChat To, int Items);

public sealed record ContentRouteEnd(ContentChat Chat, int Items);

/// <summary>
/// Where the content the owner passes on comes from, merged on display from the summaries of private chats and groups
/// together, since an item often travels from one kind to the other. A route is an item that reached the owner in one
/// chat from someone else and that the owner sent to another chat within <see cref="Window"/>: one per item and pair.
/// A forward of a person's own message is a route too, from the owner's private chat with them, whenever it was sent: such
/// a message has no key to meet in the chat it came from.
/// </summary>
public sealed class ContentRoutes
{
    public static TimeSpan Window { get; } = TimeSpan.FromDays(7);

    public const int TopRoutesCount = 15;
    public const int TopEndsCount = 10;

    /// <summary>Everyone else's: the owner's own messages sent on again are <see cref="OwnForwards"/>.</summary>
    public IReadOnlyList<PassedOnSource> PassedOn { get; }

    public PassedOnSource? OwnForwards { get; }

    public int SharedItemsCount { get; }

    public int RoutesCount { get; }

    /// <summary>The forwards of people's own messages among <see cref="RoutesCount"/>.</summary>
    public int AuthorRoutesCount { get; }

    public int PairsCount { get; }

    /// <summary>The busiest pairs first.</summary>
    public IReadOnlyList<ContentRoute> Routes { get; }

    /// <summary>The chats routes start in, the busiest <see cref="TopEndsCount"/> of <see cref="SuppliersCount"/>.</summary>
    public IReadOnlyList<ContentRouteEnd> Suppliers { get; }

    public int SuppliersCount { get; }

    /// <summary>The chats routes end in, the busiest <see cref="TopEndsCount"/> of <see cref="RecipientsCount"/>.</summary>
    public IReadOnlyList<ContentRouteEnd> Recipients { get; }

    public int RecipientsCount { get; }

    /// <param name="ownerUserId">Null when the owner is not known: their own messages then count as anyone's.</param>
    public ContentRoutes(IEnumerable<ChatSummary> chats, string? ownerUserId)
    {
        ArgumentNullException.ThrowIfNull(chats);

        var summaries = chats.ToList();
        var sources = BuildPassedOn(summaries);
        string? ownKey = ownerUserId is null ? null : ForwardSourceKey.Account(ownerUserId);
        PassedOn = [.. sources.Where(source => source.Key != ownKey).Select(source => source.Source)];
        OwnForwards = sources.FirstOrDefault(source => source.Key == ownKey)?.Source;
        SharedItemsCount = summaries.Sum(chat => chat.SharedItems.Count);

        var pairs = CountPairs(summaries);
        AuthorRoutesCount = AddAuthorRoutes(pairs, summaries, ownerUserId);
        RoutesCount = pairs.Values.Sum();
        PairsCount = pairs.Count;
        Routes =
        [
            .. pairs
                .OrderByDescending(pair => pair.Value)
                .ThenBy(pair => pair.Key.From.DialogId, StringComparer.Ordinal)
                .ThenBy(pair => pair.Key.To.DialogId, StringComparer.Ordinal)
                .Take(TopRoutesCount)
                .Select(pair => new ContentRoute(pair.Key.From, pair.Key.To, pair.Value)),
        ];
        Suppliers = TopEnds(pairs.Select(pair => (pair.Key.From, pair.Value)));
        SuppliersCount = pairs.Keys.Select(pair => pair.From).Distinct().Count();
        Recipients = TopEnds(pairs.Select(pair => (pair.Key.To, pair.Value)));
        RecipientsCount = pairs.Keys.Select(pair => pair.To).Distinct().Count();
    }

    private sealed record KeyedSource(string Key, PassedOnSource Source);

    private static string KeyOf(ChatSummaryForwardSource source) =>
        source.IsHidden ? ForwardSourceKey.Hidden : ForwardSourceKey.Of(source.SourceUserId, source.Name);

    private static List<KeyedSource> BuildPassedOn(IReadOnlyList<ChatSummary> summaries)
    {
        var bySource = new Dictionary<string, (Dictionary<ContentChat, int> ByChat, Dictionary<string, int> Names, bool IsHidden)>(StringComparer.Ordinal);
        foreach (var chat in summaries)
        {
            var where = new ContentChat(chat.DialogKind, chat.DialogId);
            foreach (var source in chat.OwnerForwardSources)
            {
                string key = KeyOf(source);
                if (!bySource.TryGetValue(key, out var entry))
                    bySource[key] = entry = ([], new Dictionary<string, int>(StringComparer.Ordinal), source.IsHidden);
                entry.ByChat[where] = entry.ByChat.GetValueOrDefault(where) + source.Count;
                entry.Names[source.Name] = entry.Names.GetValueOrDefault(source.Name) + source.Count;
            }
        }

        return
        [
            .. bySource
                .Select(entry =>
                {
                    var top = entry.Value.ByChat
                        .OrderByDescending(chat => chat.Value)
                        .ThenBy(chat => chat.Key.DialogId, StringComparer.Ordinal)
                        .First();
                    string name = entry.Value.Names
                        .OrderByDescending(named => named.Value)
                        .ThenBy(named => named.Key, StringComparer.Ordinal)
                        .First().Key;
                    return new KeyedSource(entry.Key, new PassedOnSource(
                        name, entry.Value.IsHidden, entry.Value.ByChat.Values.Sum(), entry.Value.ByChat.Count, top.Key, top.Value));
                })
                .OrderByDescending(source => source.Source.Forwards)
                .ThenBy(source => source.Source.Name, StringComparer.Ordinal),
        ];
    }

    // A private chat's id is its partner's account.
    private static int AddAuthorRoutes(
        Dictionary<(ContentChat From, ContentChat To), int> pairs, IReadOnlyList<ChatSummary> summaries, string? ownerUserId)
    {
        var privateChatIds = summaries
            .Where(chat => chat.DialogKind == DialogKind.Private)
            .Select(chat => chat.DialogId)
            .ToHashSet(StringComparer.Ordinal);

        int added = 0;
        foreach (var chat in summaries)
        {
            var to = new ContentChat(chat.DialogKind, chat.DialogId);
            foreach (var source in chat.OwnerForwardSources)
            {
                if (source.SourceUserId is not { } authorId || authorId == ownerUserId || !privateChatIds.Contains(authorId))
                    continue;

                var from = new ContentChat(DialogKind.Private, authorId);
                if (from == to)
                    continue;

                pairs[(from, to)] = pairs.GetValueOrDefault((from, to)) + source.Count;
                added += source.Count;
            }
        }

        return added;
    }

    private sealed record Occurrence(ContentChat Chat, DateTime Date, bool IsOwner);

    private static Dictionary<(ContentChat From, ContentChat To), int> CountPairs(IReadOnlyList<ChatSummary> summaries)
    {
        var byKey = new Dictionary<long, List<Occurrence>>();
        foreach (var chat in summaries)
        {
            var where = new ContentChat(chat.DialogKind, chat.DialogId);
            foreach (var item in chat.SharedItems)
            {
                if (!byKey.TryGetValue(item.Key, out var occurrences))
                    byKey[item.Key] = occurrences = [];
                occurrences.Add(new Occurrence(where, item.Date, item.IsOwner));
            }
        }

        var pairs = new Dictionary<(ContentChat From, ContentChat To), int>();
        foreach (var occurrences in byKey.Values)
        {
            var sent = occurrences.Where(occurrence => occurrence.IsOwner).OrderBy(occurrence => occurrence.Date).ToList();
            if (sent.Count == 0 || sent.Count == occurrences.Count)
                continue;

            var sentDates = sent.Select(occurrence => occurrence.Date).ToList();
            var routed = new HashSet<(ContentChat From, ContentChat To)>();
            foreach (var received in occurrences.Where(occurrence => !occurrence.IsOwner))
            {
                for (int index = FirstAfter(sentDates, received.Date); index < sent.Count; index++)
                {
                    var send = sent[index];
                    if (send.Date > received.Date + Window)
                        break;
                    if (send.Chat != received.Chat)
                        routed.Add((received.Chat, send.Chat));
                }
            }

            foreach (var pair in routed)
                pairs[pair] = pairs.GetValueOrDefault(pair) + 1;
        }

        return pairs;
    }

    private static int FirstAfter(List<DateTime> ascending, DateTime moment)
    {
        int low = 0;
        int high = ascending.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (ascending[middle] <= moment)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    private static List<ContentRouteEnd> TopEnds(IEnumerable<(ContentChat Chat, int Items)> ends) =>
    [
        .. ends
            .GroupBy(end => end.Chat)
            .Select(group => new ContentRouteEnd(group.Key, group.Sum(end => end.Items)))
            .OrderByDescending(end => end.Items)
            .ThenBy(end => end.Chat.DialogId, StringComparer.Ordinal)
            .Take(TopEndsCount),
    ];
}

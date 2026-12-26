using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Forwards;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>
/// What a chat's people shared, as keys that match across chats: a link by its site, path and query, a forwarded
/// message by its source and the moment it was first sent, which every later forward of it keeps.
/// </summary>
public static class SharedContent
{
    public const int MaxOwnerForwardSources = 20;

    private const string LinkPrefix = "l:";
    private const string ForwardPrefix = "f:";

    public static IReadOnlyList<ChatSummaryForwardSource> OwnerForwardSourcesOf(
        IReadOnlyCollection<Message> ownerMessages, IReadOnlyCollection<User> users) =>
    [
        .. new ForwardStatistics(ownerMessages, users, knowsOriginalDates: false).TopSources
            .Take(MaxOwnerForwardSources)
            .Select(source => new ChatSummaryForwardSource
            {
                Name = source.Name,
                IsHidden = source.IsHidden,
                Count = source.Count,
                SourceUserId = source.SourceUserId is { Length: > 0 } userId ? userId : null,
            }),
    ];

    /// <param name="tellsForwards">Whether the source marks forwards; a forward without its source and first date
    /// cannot be told from another and is left out.</param>
    public static IReadOnlyList<ChatSummarySharedItem> ItemsOf(IReadOnlyList<MessageFacts> facts, string ownerUserId, bool tellsForwards)
    {
        var items = new List<ChatSummarySharedItem>();
        foreach (var fact in facts)
        {
            var message = fact.Message;
            bool isOwner = string.Equals(message.FromId, ownerUserId, StringComparison.Ordinal);
            if (message.IsForwarded)
            {
                if (tellsForwards && ForwardKeyOf(message.ForwardInfo) is { } forwardKey)
                    items.Add(new ChatSummarySharedItem { Key = forwardKey, Date = message.Date, IsOwner = isOwner });
                continue;
            }

            if (fact.LinkParseResult is not { } links)
                continue;

            foreach (var linkKey in LinkParser.ResolveLinks(message, links, fact.EntitiesAreComplete)
                         .Select(link => KeyOf(LinkPrefix + NormalizedLink(link.Url)))
                         .Distinct())
            {
                items.Add(new ChatSummarySharedItem { Key = linkKey, Date = message.Date, IsOwner = isOwner });
            }
        }

        return items;
    }

    private static long? ForwardKeyOf(ForwardInfo? info)
    {
        if (info is null || info.OriginalDate == default)
            return null;

        string? source = string.IsNullOrEmpty(info.SourceUserId) && string.IsNullOrEmpty(info.SourceName)
            ? null
            : ForwardSourceKey.Of(info.SourceUserId, info.SourceName);
        return source is null
            ? null
            : KeyOf(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{ForwardPrefix}{source}|{info.OriginalDate.Ticks}"));
    }

    /// <summary>The site as <see cref="LinkParser.SiteOf"/> names it, then the path and the query; no scheme, port,
    /// fragment or trailing slash.</summary>
    public static string NormalizedLink(string url)
    {
        var rest = url.Trim();
        int scheme = rest.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
            rest = rest[(scheme + 3)..];

        int fragment = rest.IndexOf('#');
        if (fragment >= 0)
            rest = rest[..fragment];

        int tailStart = rest.IndexOfAny(['/', '?']);
        var host = tailStart >= 0 ? rest[..tailStart] : rest;
        var tail = tailStart >= 0 ? rest[tailStart..] : string.Empty;

        int userInfo = host.LastIndexOf('@');
        if (userInfo >= 0)
            host = host[(userInfo + 1)..];
        int port = host.IndexOf(':');
        if (port >= 0)
            host = host[..port];

        return LinkParser.SiteOf(host) + tail.TrimEnd('/');
    }

    // FNV-1a, since string.GetHashCode changes from one process to the next and the keys are stored.
    private static long KeyOf(string text)
    {
        const ulong offsetBasis = 14695981039346656037;
        const ulong prime = 1099511628211;

        unchecked
        {
            ulong hash = offsetBasis;
            foreach (char symbol in text)
            {
                hash ^= symbol;
                hash *= prime;
            }
            return (long)hash;
        }
    }
}

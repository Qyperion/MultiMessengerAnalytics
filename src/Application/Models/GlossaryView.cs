using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Models;

public enum GlossaryScope
{
    All,
    PrivateChats,
    Groups,
    Channels,
    Global,
}

public sealed record GlossaryRow(MetricHelpEntry Entry, string Explanation, string? Threshold, string? SettingsHref);

public sealed record GlossarySectionRows(string Title, IReadOnlyList<GlossaryRow> Rows);

public static class GlossaryView
{
    public static IReadOnlyList<GlossaryScope> Scopes { get; } = Enum.GetValues<GlossaryScope>();

    /// <summary>What a messenger has something to look up in.</summary>
    public static IEnumerable<GlossaryScope> ScopesOf(Func<ConversationKinds, bool> offers) => Scopes.Where(scope => scope switch
    {
        GlossaryScope.Groups => offers(ConversationKinds.Groups),
        GlossaryScope.Channels => offers(ConversationKinds.Channels),
        _ => true,
    });

    public static string ScopeLabel(GlossaryScope scope) => scope switch
    {
        GlossaryScope.PrivateChats => ConversationLists.PrivateChats.Title,
        GlossaryScope.Groups => ConversationLists.Groups.Title,
        GlossaryScope.Channels => ConversationLists.Channels.Title,
        GlossaryScope.Global => "Global",
        _ => "All",
    };

    /// <summary>Keep stable: statistics pages link to these values.</summary>
    public static string QueryValue(GlossaryScope scope) => scope switch
    {
        GlossaryScope.PrivateChats => "private",
        GlossaryScope.Groups => "groups",
        GlossaryScope.Channels => "channels",
        GlossaryScope.Global => "global",
        _ => "all",
    };

    public static GlossaryScope ParseScope(string? value) =>
        Scopes.FirstOrDefault(scope => string.Equals(QueryValue(scope), value, StringComparison.OrdinalIgnoreCase));

    public static string SectionTitle(GlossarySection section) => section switch
    {
        GlossarySection.Chats => "Private chats and groups",
        GlossarySection.Groups => "Groups only",
        GlossarySection.Channels => "Channels",
        _ => "Global statistics",
    };

    public static bool Shows(GlossaryScope scope, GlossarySection section) => scope switch
    {
        GlossaryScope.PrivateChats => section == GlossarySection.Chats,
        GlossaryScope.Groups => section is GlossarySection.Chats or GlossarySection.Groups,
        GlossaryScope.Channels => section == GlossarySection.Channels,
        GlossaryScope.Global => section == GlossarySection.Global,
        _ => true,
    };

    private static bool IsOffered(GlossarySection section, Func<ConversationKinds, bool> offers) => section switch
    {
        GlossarySection.Groups => offers(ConversationKinds.Groups),
        GlossarySection.Channels => offers(ConversationKinds.Channels),
        _ => true,
    };

    private static bool TellsAnyOf(ProviderData needs, Func<ProviderData, bool> tells) =>
        needs == ProviderData.None
        || Enum.GetValues<ProviderData>().Any(kind => kind != ProviderData.None && needs.HasFlag(kind) && tells(kind));

    /// <param name="offers">Whether the session's messenger has a kind of conversation; every kind when not given.</param>
    /// <param name="tells">Whether the session's provider gives a kind of data; every kind when not given.</param>
    public static IReadOnlyList<GlossarySectionRows> Build(
        GlossaryScope scope, string? search, MetricHelpContext context, Func<ConversationKinds, bool>? offers = null,
        Func<ProviderData, bool>? tells = null)
    {
        var query = search?.Trim() ?? string.Empty;
        offers ??= _ => true;
        tells ??= _ => true;

        return MetricHelp.Entries
            .Where(entry => IsOffered(entry.Section, offers) && TellsAnyOf(entry.Needs, tells) && Shows(scope, entry.Section) && Matches(entry, query))
            .GroupBy(entry => entry.Section)
            .OrderBy(group => group.Key)
            .Select(group => new GlossarySectionRows(
                SectionTitle(group.Key),
                [.. group.Select(entry => new GlossaryRow(
                    entry, entry.Explanation(context), entry.Threshold?.Value(context), entry.Threshold?.SettingsHref))]))
            .ToList();
    }

    private static bool Matches(MetricHelpEntry entry, string query) =>
        query.Length == 0
        || entry.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || entry.Meaning.Contains(query, StringComparison.CurrentCultureIgnoreCase);
}

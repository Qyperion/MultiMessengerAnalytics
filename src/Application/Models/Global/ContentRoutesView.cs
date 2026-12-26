using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record RouteChatCell(string ChatKey, string Name, bool IsGroup);

/// <param name="Rank">Keys the row: two sources of one name may read the same in every other field. 0 outside the
/// table.</param>
/// <param name="IsHidden">The forwards' authors hid themselves: one row for all of them.</param>
public sealed record PassedOnRow(int Rank, string Source, bool IsHidden, int Forwards, int Chats, RouteChatCell TopChat, int TopChatForwards);

public sealed record ContentRouteRow(RouteChatCell From, RouteChatCell To, int Items);

public sealed record ContentRouteEndRow(RouteChatCell Chat, int Items);

/// <summary>Over the summaries of both scopes, so the same card reads the same from either.</summary>
public sealed class ContentRoutesView
{
    private readonly SummaryChatCells _cells;

    public ContentRoutesView(IReadOnlyList<ChatSummary> summaries, string? ownerUserId)
    {
        _cells = new SummaryChatCells(summaries);

        var routes = new ContentRoutes(summaries, ownerUserId);
        SharedItemsCount = routes.SharedItemsCount;
        RoutesCount = routes.RoutesCount;
        AuthorRoutesCount = routes.AuthorRoutesCount;
        PairsCount = routes.PairsCount;
        PassedOn = [.. routes.PassedOn.Select((source, index) => Row(source, index + 1))];
        OwnForwards = routes.OwnForwards is { } own ? Row(own, rank: 0) : null;
        Routes = [.. routes.Routes.Select(route => new ContentRouteRow(Cell(route.From), Cell(route.To), route.Items))];
        Suppliers = [.. routes.Suppliers.Select(end => new ContentRouteEndRow(Cell(end.Chat), end.Items))];
        Recipients = [.. routes.Recipients.Select(end => new ContentRouteEndRow(Cell(end.Chat), end.Items))];
        ShownNote = ShownNoteOf(
            leavesPairsOut: PairsCount > Routes.Count,
            leavesEndsOut: routes.SuppliersCount > Suppliers.Count || routes.RecipientsCount > Recipients.Count);
    }

    public int SharedItemsCount { get; }
    public int RoutesCount { get; }
    public int AuthorRoutesCount { get; }
    public int PairsCount { get; }

    public IReadOnlyList<PassedOnRow> PassedOn { get; }

    /// <summary>My own earlier messages I sent on again, kept out of <see cref="PassedOn"/>.</summary>
    public PassedOnRow? OwnForwards { get; }
    public IReadOnlyList<ContentRouteRow> Routes { get; }
    public IReadOnlyList<ContentRouteEndRow> Suppliers { get; }
    public IReadOnlyList<ContentRouteEndRow> Recipients { get; }

    /// <summary>Null when every pair and every chat at either end is listed.</summary>
    public string? ShownNote { get; }

    private static string? ShownNoteOf(bool leavesPairsOut, bool leavesEndsOut)
    {
        string pairs = $"the {NumberFormat.Integer(ContentRoutes.TopRoutesCount)} busiest pairs";
        string ends = $"the {NumberFormat.Integer(ContentRoutes.TopEndsCount)} busiest chats in each list below";
        return (leavesPairsOut, leavesEndsOut) switch
        {
            (true, true) => $"Shown: {pairs} and {ends}.",
            (true, false) => $"Shown: {pairs}.",
            (false, true) => $"Shown: {ends}.",
            _ => null,
        };
    }

    private PassedOnRow Row(PassedOnSource source, int rank) =>
        new(rank, source.Name, source.IsHidden, source.Forwards, source.Chats, Cell(source.TopChat), source.TopChatForwards);

    private RouteChatCell Cell(ContentChat chat) => _cells.Of(chat);
}

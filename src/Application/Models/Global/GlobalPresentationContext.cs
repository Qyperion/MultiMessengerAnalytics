using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Format gets a single chat for a named row and the whole folded tail for the "Others" row.</summary>
public sealed record ChatBreakdownColumn(
    string Title,
    Func<IReadOnlyList<ChatComparisonRow>, string> Format,
    string? Hint = null,
    Func<ChatComparisonRow, double?>? SortValue = null);

/// <summary>Ranks whole chats as <see cref="GroupPresentationContext"/> ranks members.</summary>
public sealed class GlobalPresentationContext(GlobalAnalysisResult result)
{
    public const int DefaultTopChats = 10;

    private readonly MemoCache _memo = new();

    public GlobalAnalysisResult Result { get; } = result;

    public IReadOnlyList<ChatComparisonRow> RankedChats => Result.ChatRows;

    public GlobalChatNames ChatNames => GetOrCompute(nameof(ChatNames), () => new GlobalChatNames(Result));

    /// <summary>Private and basic-group ids are separate Telegram namespaces, so the key carries the kind.</summary>
    public static string ChatKey(DialogKind kind, string dialogId) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)kind}:{dialogId}");

    public static string ChatKey(ChatSummary summary) => ChatKey(summary.DialogKind, summary.DialogId);

    public static string ChatKey(ChatComparisonRow row) => ChatKey(row.Summary);

    public static string DialogIdOf(string chatKey) => chatKey[(chatKey.IndexOf(':') + 1)..];

    /// <summary>The chat's own statistics page.</summary>
    public static string DrillThrough(string chatKey) => Navigation.AppRoutes.DialogStatistics(DialogIdOf(chatKey));

    /// <summary>The chat's own name; two chats may share it. On the page of a result a chat goes by
    /// <see cref="ChatNames"/>.</summary>
    public static string ResolveChatName(ChatSummary summary) => ResolveChatName(summary.Name, summary.DialogId);

    public static string ResolveChatName(GlobalChatRef chat) => ResolveChatName(chat.Name, chat.DialogId);

    /// <summary>A name-less partner's name is their raw id, which is the private chat's own id.</summary>
    public static string ResolveChatName(string? name, string dialogId) => MemberDisplayName.OfProviderName(name, dialogId);

    private TValue GetOrCompute<TValue>(string key, Func<TValue> valueFactory)
        where TValue : notnull =>
        _memo.GetOrCompute(key, valueFactory);

    /// <summary>Chats start at the third hue: blue and green are the Me / Partners scopes on this page.</summary>
    public IReadOnlyDictionary<string, string> ChatColorMap => GetOrCompute(nameof(ChatColorMap), BuildChatColorMap);

    internal const int ScopeColorCount = 2;

    private IReadOnlyDictionary<string, string> BuildChatColorMap()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < RankedChats.Count; i++)
            map[ChatKey(RankedChats[i])] = i < UserColorsPalette.TopColorCount
                ? UserColorsPalette.ColorAt(i + ScopeColorCount)
                : UserColorsPalette.Others;
        return map;
    }

    public string ColorFor(ChatComparisonRow row) =>
        ChatColorMap.GetValueOrDefault(ChatKey(row), UserColorsPalette.Others);

    /// <summary>Ties keep the busiest-first order; chats with a non-positive metric are dropped.</summary>
    public GroupBreakdown BuildChatBreakdown(
        string cacheKey,
        Func<ChatComparisonRow, double> rankMetric,
        IReadOnlyList<ChatBreakdownColumn> columns,
        int topK = DefaultTopChats,
        bool skipsFlooredChats = false) =>
        GetOrCompute(string.Create(CultureInfo.InvariantCulture, $"{cacheKey}:{topK}"), () =>
        {
            var ranked = RankedChats
                .Where(row => !(skipsFlooredChats && row.IsBelowRankingFloor))
                .Select(row => (Row: row, Metric: rankMetric(row)))
                .Where(entry => entry.Metric > 0)
                .OrderByDescending(entry => entry.Metric)
                .ToList();

            var breakdown = GroupPresentationContext.FoldTopK(
                ranked,
                columns.Select(column => column.Title).ToList(),
                topK,
                rowFactory: (entry, rank) => new GroupBreakdownRow(
                    Rank: rank,
                    Name: ChatNames.Of(entry.Row),
                    BarValue: entry.Metric,
                    Cells: columns.Select(column => column.Format([entry.Row])).ToList(),
                    IsOthers: false,
                    UserId: ChatKey(entry.Row))
                {
                    SortValues = columns.Select(column => column.SortValue?.Invoke(entry.Row)).ToList(),
                },
                othersCells: tail => columns.Select(column => column.Format(tail.Select(entry => entry.Row).ToList())).ToList());
            return breakdown with { ColumnHints = [.. columns.Select(column => column.Hint)] };
        });
}

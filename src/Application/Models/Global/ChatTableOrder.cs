namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="Column">The sorted column's field, as its <c>DataIndex</c> names it.</param>
public sealed record ChatTableSort(string Column, bool Descending);

/// <summary>The "All chats" table orders and pages its rows itself: a cell that reads "—" goes last whichever way
/// its column is sorted, as on a chat's own breakdowns, where the table's own sort would put it first going up.
/// Equal values keep the unsorted order.</summary>
public static class ChatTableOrder
{
    public const int PageSize = 15;

    // A null key is a cell that reads "—", a zero count included where the column shows it so.
    private static readonly IReadOnlyDictionary<string, Func<ChatRowVm, IComparable?>> SortKeys =
        new Dictionary<string, Func<ChatRowVm, IComparable?>>(StringComparer.Ordinal)
        {
            [nameof(ChatRowVm.Name)] = row => row.Name,
            [nameof(ChatRowVm.MessagesCount)] = row => row.MessagesCount,
            [nameof(ChatRowVm.CharsSharePercentage)] = row => row.CharsSharePercentage,
            [nameof(ChatRowVm.MyMessagesSharePercentage)] = row => row.MyMessagesSharePercentage,
            [nameof(ChatRowVm.ParticipantsCount)] = row => row.ParticipantsCount,
            [nameof(ChatRowVm.OwnerMessagesRank)] = row => row.OwnerMessagesRank,
            [nameof(ChatRowVm.GroupGini)] = row => row.GroupGini,
            [nameof(ChatRowVm.MyAverageMessageLength)] = row => row.MyAverageMessageLength,
            [nameof(ChatRowVm.MyVocabularyRichness)] = row => row.MyVocabularyRichness,
            [nameof(ChatRowVm.MessagesPerActiveDay)] = row => row.MessagesPerActiveDay,
            [nameof(ChatRowVm.BurstinessWithinDay)] = row => row.BurstinessWithinDay,
            [nameof(ChatRowVm.MediaCount)] = row => row.MediaCount,
            [nameof(ChatRowVm.CallsCount)] = row => row.CallsCount > 0 ? row.CallsCount : null,
            [nameof(ChatRowVm.CallSeconds)] = row => row.CallsCount > 0 ? row.CallSeconds : null,
            [nameof(ChatRowVm.VoiceTalkSeconds)] = row => row.VoiceNotesCount > 0 ? row.VoiceTalkSeconds : null,
            [nameof(ChatRowVm.ReactionsCount)] = row => row.ReactionsCount,
            [nameof(ChatRowVm.BalanceScore)] = row => row.BalanceScore,
            [nameof(ChatRowVm.InitiativeSharePercentage)] = row => row.InitiativeSharePercentage,
            [nameof(ChatRowVm.MyTurnGapMedian)] = row => row.MyTurnGapMedian,
            [nameof(ChatRowVm.QuestionRatePercentage)] = row => row.QuestionRatePercentage,
            [nameof(ChatRowVm.LongestStreakDays)] = row => row.LongestStreakDays,
            [nameof(ChatRowVm.FirstMessageDate)] = row => row.MessagesCount > 0 ? row.FirstMessageDate : null,
            [nameof(ChatRowVm.LastMessageDate)] = row => row.MessagesCount > 0 ? row.LastMessageDate : null,
            [nameof(ChatRowVm.Recency)] = row => row.Recency,
            [nameof(ChatRowVm.SharedGroupsCount)] = row => row.SharedGroupsCount,
        };

    /// <summary>Unsorted, or sorted by a column it does not know, the rows keep their order.</summary>
    public static IReadOnlyList<ChatRowVm> Sorted(IReadOnlyList<ChatRowVm> rows, ChatTableSort? sort)
    {
        if (sort is null || !SortKeys.TryGetValue(sort.Column, out var key))
            return rows;

        var valued = rows.Where(row => key(row) is not null);
        return
        [
            .. sort.Descending ? valued.OrderByDescending(key) : valued.OrderBy(key),
            .. rows.Where(row => key(row) is null),
        ];
    }

    /// <param name="pageIndex">1-based.</param>
    public static IReadOnlyList<ChatRowVm> Page(IReadOnlyList<ChatRowVm> rows, ChatTableSort? sort, int pageIndex) =>
        [.. Sorted(rows, sort).Skip((Math.Max(pageIndex, 1) - 1) * PageSize).Take(PageSize)];
}

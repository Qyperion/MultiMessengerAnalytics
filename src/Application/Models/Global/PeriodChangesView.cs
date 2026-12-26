using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="ChangePercentage">Null as <see cref="ChatChange.ChangePercentage"/> says.</param>
/// <param name="Trend">Messages per day, the window before first: <see cref="PeriodChanges.TrendOf"/>.</param>
public sealed record ChangedChatRow(
    string ChatKey, string Name, int Before, int Now, double? ChangePercentage, IReadOnlyList<string> Notes, IReadOnlyList<double> Trend)
{
    public int Delta => Now - Before;
}

public sealed class PeriodChangesView
{
    public const int NewChatsShown = 10;

    public const string NewNote = "new";
    public const string WentSilentNote = "went silent";
    public static string JoinedTopNote { get; } = $"joined the top {StatisticsConstants.PeriodChanges.TopChatsCount}";
    public static string LeftTopNote { get; } = $"left the top {StatisticsConstants.PeriodChanges.TopChatsCount}";

    /// <summary>Why a chat of an older scope is compared in no percent.</summary>
    public static string BeganNote(DateTime firstDay) => $"began {DateFormat.Day(firstDay)}";

    public PeriodChanges Changes { get; }

    /// <summary>The new chats, the risers and fallers and the chats that joined or left the top, each once, from the
    /// biggest growth to the biggest fall.</summary>
    public IReadOnlyList<ChangedChatRow> Rows { get; }

    private PeriodChangesView(PeriodChanges changes, GlobalAnalysisResult result)
    {
        Changes = changes;
        var names = new GlobalChatNames(result);
        var rows = result.ChatRows.ToDictionary(row => row.Summary.DialogId, StringComparer.Ordinal);

        var listed = new Dictionary<string, (ChatChange Change, List<string> Notes)>(StringComparer.Ordinal);
        void List(IEnumerable<ChatChange> changed, string? note)
        {
            foreach (var change in changed)
            {
                if (!listed.TryGetValue(change.DialogId, out var entry))
                    listed[change.DialogId] = entry = (change, []);
                if (note is not null)
                    entry.Notes.Add(note);
            }
        }

        List(changes.NewChats.Take(NewChatsShown), NewNote);
        List(changes.JoinedTop, JoinedTopNote);
        List(changes.LeftTop, LeftTopNote);
        List(changes.Risers, note: null);
        List(changes.Fallers, note: null);

        Rows =
        [
            .. listed.Values
                .OrderByDescending(entry => entry.Change.Delta)
                .ThenBy(entry => entry.Change.DialogId, StringComparer.Ordinal)
                .Select(entry =>
                {
                    var row = rows[entry.Change.DialogId];
                    List<string> notes = PeriodChanges.WentSilent(entry.Change) ? [.. entry.Notes, WentSilentNote] : entry.Notes;
                    // A scope that itself began there says so once, in PartialWindowNote.
                    if (entry.Change.BeganInPrevious is { } began && changes.PreviousCoveredFrom is null)
                        notes = [BeganNote(began), .. notes];
                    return new ChangedChatRow(
                        GlobalPresentationContext.ChatKey(row),
                        names.Of(row),
                        entry.Change.Before,
                        entry.Change.Now,
                        entry.Change.ChangePercentage,
                        notes,
                        changes.TrendOf(row.Summary));
                }),
        ];
    }

    /// <summary>Why nothing is compared in percent; null where it is.</summary>
    public string? PartialWindowNote => Changes.PreviousCoveredFrom is { } from
        ? $"The first chat began on {DateFormat.Day(from)}, so the window before holds only " +
          $"{NumberFormat.Integer((Changes.PreviousEnd - from).Days + 1)} of its {NumberFormat.Quantity(Changes.Days, "day")} " +
          "and nothing is compared in percent."
        : null;

    /// <param name="nonHumanChatKeys">Counted in the totals, named in no list.</param>
    public static PeriodChangesView? Of(GlobalAnalysisResult result, IReadOnlySet<string> nonHumanChatKeys, int days)
    {
        if (ChatSignals.AnchorDay(result) is not { } lastActiveDay)
            return null;

        var unranked = result.ChatRows
            .Where(row => nonHumanChatKeys.Contains(GlobalPresentationContext.ChatKey(row)))
            .Select(row => row.Summary.DialogId)
            .ToHashSet(StringComparer.Ordinal);
        var changes = new PeriodChanges(result.ChatRows.Select(row => row.Summary), unranked, lastActiveDay, days);
        return new PeriodChangesView(changes, result);
    }
}

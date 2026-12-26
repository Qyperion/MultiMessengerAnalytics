using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

/// <summary>
/// A chat's entries with the time of each. A line whose date exists under the file's order of day and month starts an
/// entry; one whose date does not is a line someone pasted from another export, so it stays text of the entry before it.
/// A file most of whose dates do not exist is turned down: the reader would be wrong about the rest of them too.
/// </summary>
internal sealed class DatedEntries
{
    private DatedEntries(IReadOnlyList<RawEntry> entries, IReadOnlyList<DateTime> times, int linesBeforeFirst, bool isOrderGuessed)
    {
        Entries = entries;
        Times = times;
        LinesBeforeFirst = linesBeforeFirst;
        IsOrderGuessed = isOrderGuessed;
    }

    public IReadOnlyList<RawEntry> Entries { get; }

    /// <summary>Of each of <see cref="Entries"/>, on the clock of the device.</summary>
    public IReadOnlyList<DateTime> Times { get; }

    /// <summary>Lines whose date does not exist, with no entry before them to go on.</summary>
    public int LinesBeforeFirst { get; }

    /// <inheritdoc cref="ResolvedOrder.IsGuessed"/>
    public bool IsOrderGuessed { get; }

    /// <exception cref="WhatsAppFormatException">Most of the dates do not exist or are of another calendar.</exception>
    public static DatedEntries Of(ChatText text)
    {
        var starts = text.Entries;
        var order = DateOrders.Resolve([.. starts.Select(start => start.Date)], text.FirstStart.Shape, text.Source == WhatsAppSource.Web);
        if (AreMost(starts, start => DateOrders.IsOfOtherCalendar(start.Date, order.Order)))
            throw new WhatsAppFormatException(WhatsAppFormatProblem.OtherCalendar);

        if (AreMost(starts, start => DateOrders.LocalTimeOf(start.Date, order.Order) is null))
            throw new WhatsAppFormatException(WhatsAppFormatProblem.UnreadableDates);

        var entries = new List<RawEntry>(starts.Count);
        var times = new List<DateTime>(starts.Count);
        var linesBeforeFirst = 0;
        var pasted = new StringBuilder();
        foreach (var start in starts)
        {
            if (DateOrders.LocalTimeOf(start.Date, order.Order) is { } time)
            {
                AddPasted();
                entries.Add(start);
                times.Add(time);
            }
            else if (entries.Count == 0)
            {
                linesBeforeFirst++;
            }
            else
            {
                pasted.Append('\n').Append(start.Lead).Append(start.Body);
                entries[^1] = entries[^1] with { HasCutLine = entries[^1].HasCutLine || start.HasCutLine };
            }
        }

        AddPasted();
        return new DatedEntries(entries, times, linesBeforeFirst, order.IsGuessed);

        void AddPasted()
        {
            if (pasted.Length == 0)
                return;

            entries[^1] = entries[^1] with { Body = entries[^1].Body + pasted };
            pasted.Clear();
        }
    }

    private static bool AreMost(IReadOnlyList<RawEntry> entries, Func<RawEntry, bool> matches) => entries.Count(matches) * 2 > entries.Count;
}

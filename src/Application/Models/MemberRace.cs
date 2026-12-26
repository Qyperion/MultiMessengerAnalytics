namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Totals">One per step: the member's messages from the start of the history through that step.</param>
public sealed record MemberRaceRunner(string Name, string Color, IReadOnlyList<long> Totals);

/// <summary>The shown members' running totals, step by step. The steps are the periods from the first message to the
/// last period the group was still busy in; the quiet tail after it is one last step with the final totals, so a group
/// that faded years ago does not play years of standing bars.</summary>
/// <param name="EndsWithQuietTail">The last step stands for every period after the one before it.</param>
public sealed record MemberRace(IReadOnlyList<string> Steps, IReadOnlyList<MemberRaceRunner> Runners, bool EndsWithQuietTail)
{
    public static MemberRace Empty { get; } = new([], [], EndsWithQuietTail: false);

    /// <summary>A single step is a standing chart, not a race.</summary>
    public bool CanPlay => Steps.Count > 1 && Runners.Count > 0;

    /// <param name="groupMessages">The whole group's messages per period, the tail outside
    /// <paramref name="members"/> included.</param>
    /// <param name="busyGroupMessages">A period with fewer group messages is quiet; with no busy period at all the
    /// steps run to the last message.</param>
    public static MemberRace Of(
        IReadOnlyList<string> periods,
        IReadOnlyList<decimal> groupMessages,
        IReadOnlyList<PeriodMessages> members,
        int busyGroupMessages)
    {
        var written = Enumerable.Range(0, periods.Count)
            .Where(period => members.Any(member => member.Messages[period] > 0))
            .ToList();
        if (written.Count == 0)
            return Empty;

        int first = written[0];
        int last = written[^1];
        int lastBusy = Enumerable.Range(first, last - first + 1).LastOrDefault(period => groupMessages[period] >= busyGroupMessages, -1);

        // A tail of one period is that period itself, nothing folded.
        bool foldsTail = lastBusy >= 0 && last - lastBusy > 1;
        List<int> steps = foldsTail
            ? [.. Enumerable.Range(first, lastBusy - first + 1), last]
            : [.. Enumerable.Range(first, last - first + 1)];

        return new MemberRace(
            [.. steps.Select(period => periods[period])],
            [.. members.Select(member => new MemberRaceRunner(member.Name, member.Color, TotalsAt(member.Messages, steps)))],
            foldsTail);
    }

    private static List<long> TotalsAt(IReadOnlyList<decimal> messages, List<int> steps)
    {
        var totals = new List<long>(steps.Count);
        long running = 0;
        int period = 0;
        foreach (int step in steps)
        {
            for (; period <= step; period++)
                running += (long)messages[period];
            totals.Add(running);
        }
        return totals;
    }
}

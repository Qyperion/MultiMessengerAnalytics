using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>Chats whose summaries each raise one kind of Global signal against <see cref="Anchor"/>.</summary>
internal static class ChatSignalScenarios
{
    public static readonly DateTime Anchor = new(2026, 10, 15);

    // One message every third day for three years: too sparse for any kind, it only sets the last active day.
    public static ChatSummary Steady(DialogKind kind = DialogKind.Private) =>
        Summaries.FromDays("steady", Enumerable.Range(0, 366).Select(i => (Anchor.AddDays(-3 * i), 1)), kind);

    // Every fifth day, then silent: only the long-term rhythm fires, stronger the longer the silence.
    public static ChatSummary GoneQuiet(string id, int quietDays, DialogKind kind = DialogKind.Private)
    {
        var lastDay = Anchor.AddDays(-quietDays);
        return Summaries.FromDays(id, Enumerable.Range(0, 40).Select(i => (lastDay.AddDays(-5 * i), 1)), kind);
    }

    // Twenty messages a day for the last 60 days: a newcomer at the top, a streak, and 1,000 messages passed.
    public static ChatSummary NewAndBusy(string id, DialogKind kind = DialogKind.Private) =>
        Summaries.FromDays(id, Enumerable.Range(0, 60).Select(i => (Anchor.AddDays(-i), 20)), kind);

    // Two messages a day for the year before the last 90 days, then one every tenth day: cooling against a usual month of
    // about 60, with no pause long enough to read as a return.
    public static ChatSummary CoolingDown(string id)
    {
        var windowStart = Anchor.AddDays(-89);
        return Summaries.FromDays(id,
            [.. Enumerable.Range(1, 365).Select(i => (windowStart.AddDays(-i), 2)), .. Enumerable.Range(1, 8).Select(i => (Anchor.AddDays(-10 * i), 1))]);
    }
}

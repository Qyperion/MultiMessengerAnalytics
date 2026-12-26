using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;

using static MultiMessengerAnalytics.Application.Models.SentenceFragment;
using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Signals;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Days and dates are the day boundary's, as the signals counted them; months stay on the clock.</summary>
public static class SignalWriter
{
    // From two months on, a span reads better in months than in days.
    private const int InMonthsFromDays = 60;

    // The windows are set in 30-day months; the calendar's average month would never turn "90 days" into "3 months".
    private const int DaysPerWholeMonth = 30;

    public static SignalSentence Write(ChatSignal signal, GlobalChatNames chatNames)
    {
        ArgumentNullException.ThrowIfNull(signal);
        ArgumentNullException.ThrowIfNull(chatNames);

        SentenceFragment chat = new(SentenceFragmentKind.Subject, chatNames.Of(signal.Chat));
        bool isGroup = signal.Chat.DialogKind == DialogKind.Group;

        SentenceFragment[] fragments = signal switch
        {
            QuietSignal quiet => Quiet(quiet, chat, isGroup),
            CoolingSignal cooling => Cooling(cooling, chat),
            BusierSignal busier => Busier(busier, chat, isGroup),
            ReturnedSignal returned => Returned(returned, chat),
            NewcomerSignal newcomer => Newcomer(newcomer, chat, isGroup),
            StreakSignal streak => Streak(streak, chat, isGroup),
            MilestoneSignal milestone => Milestone(milestone, chat),
            _ => throw new ArgumentOutOfRangeException(nameof(signal), signal.GetType().Name, "No wording for this signal."),
        };

        return new SignalSentence(signal, fragments);
    }

    public static string TitleOf(ChatSignalKind kind) => kind switch
    {
        ChatSignalKind.Quiet => "Gone quiet",
        ChatSignalKind.Cooling => "Cooling down",
        ChatSignalKind.Busier => "Record month",
        ChatSignalKind.Returned => "Back after a pause",
        ChatSignalKind.Newcomer => $"New in the top {NewcomerTopCount}",
        ChatSignalKind.Streak => "Streaks",
        ChatSignalKind.Milestone => "Milestones",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No title for this kind."),
    };

    public static string RuleOf(ChatSignalKind kind) => kind switch
    {
        ChatSignalKind.Quiet => "Silent far longer than the chat's usual gap, after a steady year, or a younger chat's steady months.",
        ChatSignalKind.Cooling => $"The last {Span(CoolingWindowDays)} run well below the chat's usual monthly pace.",
        ChatSignalKind.Busier =>
            $"The last full month is the busiest in at least {NumberFormat.Quantity(BusierMinMonths, "month")}, " +
            $"with at least {NumberFormat.Quantity(BusierMinMessages, "message")}.",
        ChatSignalKind.Returned =>
            $"At least {NumberFormat.Quantity(ReturnedMinMessages, "message")} within the last {Span(ReturnedWithinDays)} after a pause of at least " +
            $"{Span(ReturnedMinPauseDays)} and {NumberFormat.Factor(ReturnedMedianGapMultiplier)} the chat's median gap before it.",
        ChatSignalKind.Newcomer =>
            $"The first message came within the last {Span(NewcomerMaxAgeDays)}, and the chat is already among the " +
            $"{NewcomerTopCount} busiest of the last {Span(NewcomerWindowDays)}.",
        ChatSignalKind.Streak =>
            $"Messages every day up to the last active day or the day before it, for at least {Span(StreakMinDays)} in a row " +
            $"or a record run of at least {Span(StreakMinRecordDays)}.",
        ChatSignalKind.Milestone =>
            $"The chat passed a multiple of {NumberFormat.Quantity(MilestoneStepMessages, "message")} in the last {Span(MilestoneWindowDays)}.",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No rule for this kind."),
    };

    /// <summary>The thresholds a rule too long with them leaves out, as long as a hint can be; the glossary tells what a
    /// steady year is.</summary>
    public static string? RuleDetailsOf(ChatSignalKind kind) => kind switch
    {
        ChatSignalKind.Quiet =>
            $"Silent for {QuietMinDays} to {QuietMaxDays} days: at least {NumberFormat.Factor(QuietTypicalGapMultiplier)} the chat's usual gap " +
            $"between active days, or long enough to have held {NumberFormat.Integer(QuietMinExpectedMessages)} messages " +
            $"at the pace of the {Span(QuietPaceWindowDays)} before.",
        ChatSignalKind.Cooling =>
            $"The last {Span(CoolingWindowDays)} hold at most {NumberFormat.Integer(CoolingMaxShareOfUsual * 100)}% of the chat's usual pace: " +
            $"its median month over the year before, or over a younger chat's own history of at least {Span(CoolingMinBaselineDays)}, " +
            $"which held at least {NumberFormat.Quantity(CoolingMinUsualMessagesPerMonth, "message")}.",
        _ => null,
    };

    /// <summary>What follows "after a steady year,", to the end of the sentence and one more on a younger chat.</summary>
    public static string SteadyYear =>
        $"with messages in at least {SteadyMinActiveMonthsOfTwelve} of its 12 months and none holding over {PartInWords(SteadyMaxMonthShareDivisor)} of it. " +
        $"A younger chat is judged on its own months, at least {NumberFormat.Integer(SteadyMinMonths)} of them, and before half a year " +
        $"one of them may hold up to {PartInWords(SteadyMaxMonthShareDivisorUnderHalfYear)}.";

    private static string PartInWords(int divisor) => divisor switch
    {
        2 => "half",
        3 => "a third",
        4 => "a quarter",
        _ => NumberFormat.PercentValue(100.0 / divisor),
    };

    public static string LastActiveDay(DateTime day) => $"Last active day: {DateFormat.Day(day)}";

    /// <param name="isChatListBehind">Quiet and cooling are hidden (<see cref="ChatListNote"/>), so the rhythm of the chats is not
    /// judged.</param>
    public static string NoSignals(DateTime? asOf, bool isChatListBehind) => (asOf, isChatListBehind) switch
    {
        ({ } day, true) => $"No other signals as of {DateFormat.Day(day)}.",
        ({ } day, false) => $"No signals as of {DateFormat.Day(day)} — every chat keeps its usual rhythm.",
        _ => "No signals — every chat keeps its usual rhythm.",
    };

    public static string ChatListNote(DateTime? chatListDay) =>
        chatListDay is { } day
            ? $"Quiet and cooling signals are hidden: the chat list dates from {DateFormat.Day(day)} and may miss new messages."
            : "Quiet and cooling signals are hidden: the chat list has no date and may miss new messages.";

    private static SentenceFragment[] Quiet(QuietSignal quiet, SentenceFragment chat, bool isGroup)
    {
        SentenceFragment[] silence = [chat, " has been quiet for ", Strong(NumberFormat.Quantity(quiet.QuietDays, "day"))];
        string usedTo = isGroup ? "; the group used to write " : "; we used to talk ";

        return quiet.Rule == QuietRule.LongTermRhythm
            ? [.. silence, usedTo, .. Every(quiet.TypicalGapDays), " on average."]
            :
            [
                .. silence, $"; at the pace of the {Span(QuietPaceWindowDays)} before, that is about ",
                Strong(NumberFormat.Quantity((long)Math.Round(quiet.ExpectedMessages, MidpointRounding.ToEven), "message")), ".",
            ];
    }

    // Below 1.05 the gap would print as "1 days".
    private static SentenceFragment[] Every(double gapDays) =>
        gapDays < 1.05
            ? ["every ", Strong("day")]
            : ["every ", Strong($"{NumberFormat.UpToOneDecimal(gapDays)} days")];

    // The span and the median behind "usual" are in the kind's rule; named here too, the sentence wraps in the card.
    private static SentenceFragment[] Cooling(CoolingSignal cooling, SentenceFragment chat) =>
    [
        chat, " is cooling down: ", Strong(NumberFormat.Quantity(cooling.RecentMessagesCount, "message")),
        $" in the last {Span(CoolingWindowDays)}, about ", Strong(PerMonth(cooling.RecentMessagesPerMonth)),
        " a month against a usual ", Strong(PerMonth(cooling.UsualMessagesPerMonth)), ".",
    ];

    // A pace under ten a month keeps a decimal, so a trickle never reads "about 0 a month".
    private static string PerMonth(double messagesPerMonth) =>
        messagesPerMonth < 10
            ? NumberFormat.UpToOneDecimal(messagesPerMonth)
            : NumberFormat.Integer(messagesPerMonth);

    private static SentenceFragment[] Busier(BusierSignal busier, SentenceFragment chat, bool isGroup)
    {
        SentenceFragment month = Strong(PeriodLabel.FullMonthName(busier.Month));
        SentenceFragment messages = Strong(NumberFormat.Quantity(busier.MessagesCount, "message"));
        string busiest = isGroup ? " was the busiest month" : " was my busiest month";

        return busier.Since is { } since
            ? [month, busiest, With(isGroup), chat, " since ", Strong(PeriodLabel.Month(since)), ": ", messages, "."]
            : [month, busiest, " ever", With(isGroup), chat, ": ", messages, "."];
    }

    private static string With(bool isGroup) => isGroup ? " in " : " with ";

    private static SentenceFragment[] Returned(ReturnedSignal returned, SentenceFragment chat)
    {
        string pause = returned.PauseDays >= InMonthsFromDays
            ? NumberFormat.Quantity((long)Math.Round(returned.PauseDays / DaysPerMonth, MidpointRounding.ToEven), "month")
            : NumberFormat.Quantity(returned.PauseDays, "day");

        return
        [
            chat, " is back after ", Strong(pause), " of silence: ",
            Strong(NumberFormat.Quantity(returned.MessagesSinceCount, "message")), " since ", Strong(DateFormat.Day(returned.BackOn)), ".",
        ];
    }

    private static SentenceFragment[] Newcomer(NewcomerSignal newcomer, SentenceFragment chat, bool isGroup)
    {
        string busiest = $"busiest {(isGroup ? "group" : "chat")}";
        if (newcomer.Rank > 1)
            busiest = $"{NumberFormat.Ordinal(newcomer.Rank)} {busiest}";

        return
        [
            chat, $" started in {PeriodLabel.FullMonthName(newcomer.FirstDay)} and is already my ", Strong(busiest),
            $" of the last {Span(NewcomerWindowDays)}.",
        ];
    }

    private static SentenceFragment[] Streak(StreakSignal streak, SentenceFragment chat, bool isGroup)
    {
        SentenceFragment[] run = [Strong(NumberFormat.Quantity(streak.Days, "day")), " in a row", With(isGroup), chat, " — "];

        return streak.LongestSince is { } since
            ? [.. run, "the longest streak since ", Strong(PeriodLabel.Month(since)), "."]
            : [.. run, "the longest ever."];
    }

    private static SentenceFragment[] Milestone(MilestoneSignal milestone, SentenceFragment chat) =>
    [
        chat, " passed ", Strong(NumberFormat.Quantity(milestone.Milestone, "message")), " on ", Strong(DateFormat.Day(milestone.CrossedOn)), ".",
    ];

    private static string Span(int days) =>
        days >= InMonthsFromDays && days % DaysPerWholeMonth == 0
            ? NumberFormat.Quantity(days / DaysPerWholeMonth, "month")
            : NumberFormat.Quantity(days, "day");
}

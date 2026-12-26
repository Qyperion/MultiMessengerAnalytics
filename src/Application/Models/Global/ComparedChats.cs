using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="IsLargest">Marked only between three or more chats.</param>
public sealed record ComparedChatsCell(string Text, string? Hint = null, RecencyClass? Recency = null, bool IsLargest = false)
{
    public static ComparedChatsCell Blank { get; } = new(string.Empty);
}

/// <param name="Ratio">Null unless exactly two chats; "—" for a row whose values do not divide.</param>
public sealed record ComparedChatsRow(
    string Key, string Title, IReadOnlyList<ComparedChatsCell> Cells, string? Ratio, string? Hint = null,
    MetricKey? HelpKey = null)
{
    public string? HintIn(MetricHelpContext help) => HelpKey is { } key ? MetricHelp.Hint(key, help) : Hint;

    public string? HintSettingsHref => HelpKey is { } key ? MetricHelp.SettingsHref(key) : null;
}

public sealed record ComparedChat(string Key, string DialogId, string Name, string Color);

public sealed record ComparedChatsMonth(string Label, IReadOnlyList<int> Messages);

/// <summary>Read straight off the persisted summaries on display; nothing is loaded or stored.</summary>
public sealed class ComparedChats
{
    public const int MinCount = 2;
    public const int MaxCount = 5;

    private const string NotComparable = Placeholder.Missing;

    public const int RecentWindowDays = 365;

    public IReadOnlyList<ComparedChat> Chats { get; }
    public IReadOnlyList<ComparedChatsRow> Rows { get; }
    public IReadOnlyList<ComparedChatsMonth> Months { get; }

    public PartialPeriodMarks PartialMonths { get; }

    /// <summary>The "×" column divides the first chat by the second, so it exists only between exactly two.</summary>
    public bool HasRatio => Chats.Count == 2;

    public string RatioHint => ParticipantRatio.Hint(Chats[0].Name, Chats[1].Name);

    private ComparedChats(
        IReadOnlyList<ComparedChat> chats,
        IReadOnlyList<ComparedChatsRow> rows,
        IReadOnlyList<ComparedChatsMonth> months,
        PartialPeriodMarks partialMonths)
    {
        Chats = chats;
        Rows = rows;
        Months = months;
        PartialMonths = partialMonths;
    }

    /// <param name="today">The calendar's: a month over by it is not in progress, whenever the chats of the scope fell silent.</param>
    public static ComparedChats? For(GlobalPresentationContext presentation, IReadOnlyList<string> keys, DayBoundary dayBoundary, DateOnly today)
    {
        if (keys.Count is < MinCount or > MaxCount || keys.Distinct(StringComparer.Ordinal).Count() != keys.Count)
            return null;

        var rows = new List<ChatComparisonRow>(keys.Count);
        foreach (var key in keys)
        {
            if (presentation.RankedChats.FirstOrDefault(row => GlobalPresentationContext.ChatKey(row) == key) is not { } row)
                return null;
            rows.Add(row);
        }

        var colors = Colors(presentation, rows);
        var months = MonthsOf(presentation.Result, rows);
        return new ComparedChats(
            [.. rows.Select((row, index) => Chat(row, presentation.ChatNames.Of(row), colors[index]))],
            new RowsBuilder(presentation.Result, rows, dayBoundary).Build(),
            BuildMonths(months, rows),
            presentation.Result.Coverage is { } covered
                ? PartialPeriodMarks.Of(months.PeriodStarts, ActivityChartGrouping.Month, covered, today)
                : PartialPeriodMarks.None);
    }

    private static ComparedChat Chat(ChatComparisonRow row, string name, string color) => new(
        GlobalPresentationContext.ChatKey(row),
        row.Summary.DialogId,
        name,
        color);

    /// <summary>A chat folded onto the neutral "Others" would read as no chat in particular, so it takes a free chat
    /// color.</summary>
    private static List<string> Colors(GlobalPresentationContext presentation, IReadOnlyList<ChatComparisonRow> rows)
    {
        var colors = rows.Select(presentation.ColorFor).ToList();
        var freeColors = new Queue<string>(UserColorsPalette.Series
            .Skip(GlobalPresentationContext.ScopeColorCount)
            .Where(color => !colors.Contains(color)));

        for (int index = 0; index < colors.Count; index++)
            if (colors[index] == UserColorsPalette.Others)
                colors[index] = freeColors.Dequeue();
        return colors;
    }

    private static MonthlyActivityAxis MonthsOf(GlobalAnalysisResult result, IReadOnlyList<ChatComparisonRow> rows)
    {
        var active = rows.SelectMany(row => row.Summary.All.MonthlyActivity).Select(month => month.MonthStart).ToList();
        return result.CorpusEnd is { } corpusEnd && active.Count > 0
            ? MonthlyActivityAxis.Between(active.Min(), corpusEnd, ActivityChartGrouping.Month)
            : MonthlyActivityAxis.Empty;
    }

    private static List<ComparedChatsMonth> BuildMonths(MonthlyActivityAxis months, IReadOnlyList<ChatComparisonRow> rows)
    {
        var counts = rows.Select(row => months.Totals(row.Summary.All.MonthlyActivity, month => month.MessagesCount)).ToList();
        return [.. months.PeriodStarts.Select((start, index) => new ComparedChatsMonth(PeriodLabel.Month(start), [.. counts.Select(chat => chat[index])]))];
    }

    private const double WholeTimesFrom = 100;
    private const double SmallestShownTimes = 0.01;

    /// <summary>Deliberately unlike <see cref="ParticipantRatio"/>: a zero or missing side reads "—", never "∞×"
    /// or "0.00×".</summary>
    private static string Ratio(double? a, double? b)
    {
        if (a is not { } numerator || b is not { } denominator || numerator == 0 || denominator == 0)
            return NotComparable;

        var ratio = numerator / denominator;
        return ratio switch
        {
            >= WholeTimesFrom => $"{NumberFormat.Integer(ratio)}×",
            < SmallestShownTimes => $"<{NumberFormat.Decimal2(SmallestShownTimes)}×",
            _ => NumberFormat.Times(numerator, denominator),
        };
    }

    private static string FormatLength(ChatSummarySide side) =>
        side.MeanMessageLength is { } length ? NumberFormat.Average(length) : NotComparable;

    private static void MarkLargest(List<ComparedChatsCell> cells, IReadOnlyList<double?> magnitudes)
    {
        var values = magnitudes.OfType<double>().ToList();
        if (values.Count < 2)
            return;

        var largest = values.Max();
        if (largest <= 0 || values.All(value => value == largest))
            return;

        for (int index = 0; index < cells.Count; index++)
            if (magnitudes[index] == largest)
                cells[index] = cells[index] with { IsLargest = true };
    }

    private sealed class RowsBuilder(GlobalAnalysisResult result, IReadOnlyList<ChatComparisonRow> chats, DayBoundary dayBoundary)
    {
        private string FormatGap(TimeSpan? gap) => gap.FormatTurnGap(result.Tells(SourceData.Seconds));

        private readonly List<ComparedChatsRow> _rows = [];
        private bool IsGroup => chats[0].Summary.DialogKind == DialogKind.Group;
        private bool HasRatio => chats.Count == 2;

        public List<ComparedChatsRow> Build()
        {
            AddVolume();
            AddSeparator();
            AddLeadership();
            AddSeparator();
            AddWriting();
            AddSeparator();
            AddMediaAndCalls();
            AddSeparator();
            AddTime();
            return _rows;
        }

        private void AddVolume()
        {
            Numbered("messages", "Messages", row => row.Summary.All.MessagesCount, NumberFormat.Integer);
            Numbered("share", "Share of all messages",
                row => row.GlobalMessagesSharePercentage, NumberFormat.PercentValue,
                IsGroup ? "Out of the messages of every summarized group." : "Out of the messages of every summarized private chat.");

            var windowEnd = RecentWindowEnd();
            Numbered("recent",
                windowEnd is { } lastDay ? $"Last 12 months (to {DateFormat.Day(lastDay)})" : "Last 12 months",
                row => windowEnd is { } end ? RecentMessages(row, end) : null,
                NumberFormat.Integer,
                $"Messages in the {RecentWindowDays} days up to the last message of this scope.");

            Numbered("activeDays", "Active days", row => row.Summary.ActiveDaysCount, NumberFormat.Integer);
            Numbered("perActiveDay", "Messages per active day", row => row.MessagesPerActiveDay, NumberFormat.Average,
                helpKey: MetricKey.MessagesPerActiveDay);
            if (IsGroup)
                Numbered("participants", "Participants", row => row.Summary.ParticipantsCount, NumberFormat.Integer,
                    ChatTableColumns.ParticipantsHint);
        }

        private void AddLeadership()
        {
            Numbered("myShare", "My share of messages", row => row.Summary.OwnerShareOfMessages, NumberFormat.PercentValue);
            Numbered("myText", "My share of text", row => row.Summary.OwnerShareOfChars, NumberFormat.PercentValue);
            Numbered("initiative", "My initiative", row => row.Summary.OwnerInitiativeSharePercentage, NumberFormat.PercentValue,
                helpKey: MetricKey.MyInitiative);

            if (!IsGroup)
                return;

            Described("myRank", "My rank", row => new ComparedChatsCell(
                row.Summary.OwnerMessagesRank is { } rank && row.Summary.ParticipantsCount is { } participants
                    ? $"#{NumberFormat.Integer(rank)} of {NumberFormat.Integer(participants)}"
                    : NotComparable));
            Numbered("gini", "Concentration (Gini)", row => row.Summary.GroupGini, NumberFormat.Decimal2,
                helpKey: MetricKey.ContributionConcentration);
        }

        private void AddWriting()
        {
            Described("avgLength", "Average length, me / them", row => new ComparedChatsCell(
                $"{FormatLength(row.Summary.Owner)} / {FormatLength(row.Summary.Others)}"),
                "Characters per text message.");

            if (!IsGroup)
                Numbered("style", "Style similarity", row => row.Summary.OwnerPeerStyleSimilarity * 100.0, NumberFormat.PercentValue,
                    helpKey: MetricKey.StyleSimilarity);

            Described("response", "Median response, me / them",
                row => new ComparedChatsCell($"{FormatGap(row.Summary.OwnerTurnGapMedian)} / {FormatGap(row.Summary.OthersTurnGapMedian)}"),
                IsGroup ? "“Them” is the median of the members' own medians." : null);
        }

        private void AddMediaAndCalls()
        {
            Numbered("media", "Media", row => row.Summary.All.TotalMediaCount, NumberFormat.Integer);
            Numbered("notes", VoiceLabels.For(result.MediaTypes).Messages,
                row => row.Summary.All.VoiceMessagesCount + row.Summary.All.VideoMessagesCount, NumberFormat.Integer);

            if (!ChatSummary.CountsCalls(chats[0].Summary.DialogKind) || !result.Tells(SourceData.Calls))
                return;

            bool tellsCallDurations = result.Tells(SourceData.CallDurations);
            Compared("calls", "Calls", row => row.Summary.All.CallsCount, row =>
            {
                var all = row.Summary.All;
                return new ComparedChatsCell(all.CallsCount > 0 && tellsCallDurations
                    ? $"{NumberFormat.Integer(all.CallsCount)} · {(all.CallsDurationUnknown ? NotComparable : DurationFormat.FromSeconds(all.CallsDurationSeconds))}"
                    : NumberFormat.Integer(all.CallsCount));
            });
        }

        private void AddTime()
        {
            Described("since", "Talking since", row => new ComparedChatsCell(
                HasMessages(row) ? PeriodLabel.Month(row.Summary.FirstMessageDate) : NotComparable));
            Described("last", "Last message", row => HasMessages(row)
                ? new ComparedChatsCell(DateFormat.Day(dayBoundary.DayOf(row.Summary.LastMessageDate)), Recency: row.Recency)
                : new ComparedChatsCell(NotComparable));
            Compared("streak", "Longest streak", row => row.Summary.LongestStreakDays, row =>
                row.Summary.LongestStreakDays > 0
                    ? new ComparedChatsCell(
                        NumberFormat.Quantity(row.Summary.LongestStreakDays, "day"),
                        row.Summary is { LongestStreakStart: { } start, LongestStreakEnd: { } end }
                            ? PeriodLabel.MonthRange(start, end)
                            : null)
                    : new ComparedChatsCell(NotComparable),
                helpKey: MetricKey.LongestStreak);
            Described("busiestMonth", "Busiest month", row => new ComparedChatsCell(BusiestMonth(row)));
            Described("biggestDay", "Biggest day", row => new ComparedChatsCell(
                row.Summary is { BiggestDayDate: { } day, BiggestDayMessagesCount: { } count }
                    ? $"{DateFormat.Day(day)} · {NumberFormat.Integer(count)}"
                    : NotComparable));
        }

        private static bool HasMessages(ChatComparisonRow row) => row.Summary.All.MessagesCount > 0;

        private static string BusiestMonth(ChatComparisonRow row)
        {
            ChatSummaryMonthlyActivity? busiest = null;
            foreach (var month in row.Summary.All.MonthlyActivity)
                if (busiest is null || month.MessagesCount > busiest.MessagesCount)
                    busiest = month;

            return busiest is null
                ? NotComparable
                : $"{PeriodLabel.Month(busiest.MonthStart)} · {NumberFormat.Integer(busiest.MessagesCount)}";
        }

        // The merged per-day counts are keyed by statistics day already: no day boundary applies here.
        private DateTime? RecentWindowEnd() =>
            result.All.MessagesPerDay is [.., var lastDay] ? lastDay.Date : null;

        private static int RecentMessages(ChatComparisonRow row, DateTime windowEnd)
        {
            var windowStart = windowEnd.AddDays(-(RecentWindowDays - 1));
            return row.Summary.All.MessagesBetween(windowStart, windowEnd);
        }

        private void Numbered(
            string key, string title, Func<ChatComparisonRow, double?> value, Func<double, string> format, string? hint = null,
            MetricKey? helpKey = null) =>
            Compared(key, title, value, row => new ComparedChatsCell(value(row) is { } number ? format(number) : NotComparable),
                hint, helpKey);

        private void Compared(
            string key, string title, Func<ChatComparisonRow, double?> magnitude, Func<ChatComparisonRow, ComparedChatsCell> cell,
            string? hint = null, MetricKey? helpKey = null)
        {
            var magnitudes = chats.Select(magnitude).ToList();
            var cells = chats.Select(cell).ToList();
            if (!HasRatio)
                MarkLargest(cells, magnitudes);

            _rows.Add(new ComparedChatsRow(key, title, cells, HasRatio ? Ratio(magnitudes[0], magnitudes[1]) : null, hint, helpKey));
        }

        private void Described(string key, string title, Func<ChatComparisonRow, ComparedChatsCell> cell, string? hint = null) =>
            _rows.Add(new ComparedChatsRow(key, title, [.. chats.Select(cell)], HasRatio ? NotComparable : null, hint));

        private void AddSeparator() =>
            _rows.Add(new ComparedChatsRow(
                $"separator{_rows.Count}", string.Empty, [.. chats.Select(_ => ComparedChatsCell.Blank)], Ratio: null));
    }
}

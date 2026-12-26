using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Eras;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Participants go by name, never a pronoun that would guess a gender. A share is always the first
/// participant's, the one its column names.</summary>
/// <param name="toTheSecond">False where message times are known only to the minute: an answer time then reads in whole
/// minutes.</param>
/// <param name="wholeHistory">False for a period of the history, whose first era starts where the period does.</param>
public sealed class EraWriter(string firstParticipant, bool toTheSecond, bool wholeHistory = true)
{
    private const int ShiftsInSentence = 2;

    // Below this many messages a week an era reads as silence rather than as a slower pace.
    private const double SilenceLevel = 0.5;

    // With the middle week of an era under one message, most of its weeks have none.
    private const double QuietWeeksEdge = 1;

    public static string TitleOf(EraDimension dimension) => dimension switch
    {
        EraDimension.Volume => "Messages",
        EraDimension.Balance => "Balance",
        EraDimension.ReplyTime => "Answer time",
        EraDimension.Initiative => "Initiative",
        EraDimension.MessageLength => "Message length",
        EraDimension.ActiveMembers => "Active members",
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null),
    };

    public string ColumnTitleOf(EraDimension dimension) => dimension switch
    {
        EraDimension.Volume => "Messages a week",
        EraDimension.Balance => $"{firstParticipant}'s share of messages",
        EraDimension.ReplyTime => "Median answer",
        EraDimension.Initiative => $"{firstParticipant}'s share of initiatives",
        EraDimension.MessageLength => "Chars per text message",
        EraDimension.ActiveMembers => "Members writing a week",
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null),
    };

    public string AxisNameOf(EraDimension dimension) => dimension switch
    {
        EraDimension.ReplyTime => "Median answer, minutes",
        EraDimension.Balance or EraDimension.Initiative => $"{ColumnTitleOf(dimension)}, %",
        _ => ColumnTitleOf(dimension),
    };

    public static bool IsShare(EraDimension dimension) => dimension is EraDimension.Balance or EraDimension.Initiative;

    public static bool IsCount(EraDimension dimension) => dimension is EraDimension.Volume or EraDimension.ActiveMembers;

    /// <param name="sessionPause">The pause that ends a session, inside which a change of author is an answer.</param>
    /// <param name="initiativeGap">The silence after which a message restarts the conversation.</param>
    public string? ColumnHintOf(EraDimension dimension, string sessionPause, string initiativeGap) => dimension switch
    {
        EraDimension.ReplyTime =>
            $"The middle of the era's answer times: within a session, under {sessionPause} apart, a change of author answers the message before it.",
        EraDimension.Initiative =>
            $"Of the era's initiatives — first messages after at least {initiativeGap} of silence, as on Initiative — the share {firstParticipant} wrote.",
        _ => null,
    };

    public static string WhatChangedRule(IReadOnlyList<EraDimension> dimensions) =>
        $"A measure is named when its level moved far enough from the era before, up or down — {TextList.JoinWithAnd([.. dimensions.Select(LeastMoveOf)])} — "
        + $"the clearest first, at most {NumberFormat.Integer(ShiftsInSentence)}; a fall into silence or a return from it is named alone.";

    public static string WhatChangedHint =>
        "An era names the measures whose level moved far enough from the era before, the clearest first and at most " +
        $"{NumberFormat.Integer(ShiftsInSentence)}; a fall into silence or a return from it is named alone.";

    // A ratio, not a percent: the same move is +30% on the way up and −23% on the way down.
    private static string LeastMoveOf(EraDimension dimension) => dimension switch
    {
        EraDimension.Volume => $"messages by {NumberFormat.Times(MinVolumeRatio)}",
        EraDimension.Balance => $"the share of messages by {NumberFormat.Integer(MinShareShift * 100)} points",
        EraDimension.ReplyTime => $"the answer time by {NumberFormat.Times(MinReplyTimeRatio)}",
        EraDimension.Initiative => $"the share of initiatives by {NumberFormat.Integer(MinShareShift * 100)} points",
        EraDimension.MessageLength =>
            $"the length by {NumberFormat.Times(MinLengthRatio)} (at least {NumberFormat.Quantity(MinLengthShiftChars, "char")})",
        EraDimension.ActiveMembers =>
            $"members writing a week by {NumberFormat.Times(MinActiveMembersRatio)} (at least {NumberFormat.UpToOneDecimal(MinActiveMembersShift)})",
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null),
    };

    public string Format(EraDimension dimension, double? value) => value is { } known
        ? dimension switch
        {
            EraDimension.Volume or EraDimension.ActiveMembers => Count(known),
            EraDimension.Balance or EraDimension.Initiative => NumberFormat.WholePercent(known),
            EraDimension.ReplyTime => ((TimeSpan?)TimeSpan.FromMinutes(known)).FormatTurnGap(toTheSecond),
            EraDimension.MessageLength => NumberFormat.Integer(known),
            _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, null),
        }
        : Placeholder.Missing;

    public static string WeekTitle(DateTime start) => $"Week of {DateFormat.Day(start)}";

    public static string LengthOf(Era era) => NumberFormat.Quantity(era.PeriodCount, "week");

    public static string PeriodOf(Era era) => $"{DateFormat.Day(era.From)} – {DateFormat.Day(era.To.AddDays(-1))}";

    public string WhatChanged(Era era)
    {
        if (era.Index == 0)
            return wholeHistory ? "Where the history starts." : "Where the period starts.";

        // Next to a silence every other measure only says the same thing again.
        if (era.Shifts.FirstOrDefault(shift => shift.Dimension == EraDimension.Volume) is { } volume
            && (volume.After < SilenceLevel || volume.Before < SilenceLevel))
            return era.Messages == 0
                ? $"The chat fell silent, from {Format(EraDimension.Volume, volume.Before)} messages a week."
                : Sentence(volume);

        if (era.Shifts.Count == 0)
            return "No single measure moved far: the change is spread thinly across them.";

        return string.Join(' ', era.Shifts.Take(ShiftsInSentence).Select(Sentence));
    }

    /// <param name="stillRuns">False for a period that ended before today: its last era ended with it.</param>
    public static string CurrentEra(Era era, bool stillRuns = true)
    {
        string since = DateFormat.Day(era.From);
        string subject = stillRuns ? "The latest era" : "The period's last era";
        if (era.Messages == 0)
            return $"{subject} began on {since}: no messages for {LengthOf(era)}.";

        if (era.LevelOf(EraDimension.Volume) is not { } level || level < SilenceLevel)
            return $"{subject} began on {since}: next to no messages for {LengthOf(era)}.";

        string pace = $"{subject} began on {since} and {(stillRuns ? "has run" : "ran")} {LengthOf(era)}: about {Count(level)} messages a week";
        if (era.MedianMessages < QuietWeeksEdge)
            return $"{pace}, with most of its weeks silent.";

        // A few busy weeks can lift the mean above the middle half of the weeks, which would then read as a mistake.
        return level > era.TypicalMessagesHigh
            ? $"{pace} on average, though half of its weeks held {Count(era.MedianMessages)} or fewer."
            : $"{pace}, from {Count(era.TypicalMessagesLow)} to {Count(era.TypicalMessagesHigh)} in the middle half of its weeks.";
    }

    private string Sentence(EraShift shift)
    {
        bool rose = shift.After > shift.Before;
        string from = Format(shift.Dimension, shift.Before);
        string to = Format(shift.Dimension, shift.After);
        return shift.Dimension switch
        {
            EraDimension.Volume when !rose && shift.After < SilenceLevel => $"The chat fell nearly silent, from {from} messages a week.",
            EraDimension.Volume when shift.Before < SilenceLevel => $"The chat came back: about {to} messages a week.",
            EraDimension.Volume =>
                $"Messages {(rose ? "rose" : "fell")} from {from} to {to} a week ({NumberFormat.Factor(Ratio(shift))}).",
            EraDimension.Balance => $"{firstParticipant}'s share of messages {(rose ? "grew" : "fell")} from {from} to {to}.",
            EraDimension.ReplyTime => $"Answers got {(rose ? "slower" : "faster")}: the median went from {from} to {to}.",
            EraDimension.Initiative =>
                $"{firstParticipant} took the initiative {(rose ? "more" : "less")} often: {from} of initiatives became {to}.",
            EraDimension.MessageLength => $"Messages got {(rose ? "longer" : "shorter")}: from {from} to {to} chars on average.",
            EraDimension.ActiveMembers => $"{(rose ? "More" : "Fewer")} members wrote each week: from {from} to {to}.",
            _ => throw new ArgumentOutOfRangeException(nameof(shift), shift.Dimension, null),
        };
    }

    private static double Ratio(EraShift shift) => Math.Max(shift.Before, shift.After) / Math.Min(shift.Before, shift.After);

    private static string Count(double value) => value >= 10 ? NumberFormat.Integer(value) : NumberFormat.UpToOneDecimal(value);
}

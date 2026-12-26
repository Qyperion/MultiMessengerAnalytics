using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class WhatChangedCardComponent : ComponentBase
{
    // The Signals tab always passes its own result.
    [Parameter, EditorRequired] public GlobalAnalysisResult Result { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlySet<string> NonHumanChatKeys { get; set; } = new HashSet<string>();

    [Parameter] public bool IsGroup { get; set; }

    protected int Days { get; set; } = StatisticsConstants.PeriodChanges.WindowDays[0];

    private (GlobalAnalysisResult Result, IReadOnlySet<string> NonHuman, int Days)? _viewOf;
    private PeriodChangesView? _view;

    protected PeriodChangesView? View
    {
        get
        {
            if (_viewOf is not { } built || !ReferenceEquals(built.Result, Result) || !built.NonHuman.SetEquals(NonHumanChatKeys)
                || built.Days != Days)
            {
                _view = PeriodChangesView.Of(Result, NonHumanChatKeys, Days);
                _viewOf = (Result, NonHumanChatKeys, Days);
            }
            return _view;
        }
    }

    protected static string DaysLabel(int days) => NumberFormat.Quantity(days, "day");

    protected string WindowNote(PeriodChangesView view)
    {
        var changes = view.Changes;
        string partial = view.PartialWindowNote is { } note ? $" {note}" : string.Empty;
        return $"The last {DaysLabel(changes.Days)}, {DateFormat.Day(changes.WindowStart)} to {DateFormat.Day(changes.WindowEnd)} " +
        $"(the last active day of this scope), against the {DaysLabel(changes.Days)} before, " +
        $"{DateFormat.Day(changes.PreviousStart)} to {DateFormat.Day(changes.PreviousEnd)}.{partial} Two windows side by side: a burst " +
        "counts as a change, unlike in the signals." +
        (IsGroup ? string.Empty : $" {NonHumanChats.InWords} count in the messages and active chats, but not among the new chats or in the table.");
    }

    protected static string TableNote { get; } =
        $"Up to {NumberFormat.Integer(PeriodChangesView.NewChatsShown)} new chats, the {NumberFormat.Integer(StatisticsConstants.PeriodChanges.TopMoversCount)} " +
        $"that grew and the {NumberFormat.Integer(StatisticsConstants.PeriodChanges.TopMoversCount)} that fell most and those that joined or left the top " +
        $"{NumberFormat.Integer(StatisticsConstants.PeriodChanges.TopChatsCount)}, each once. Growth and fall count only chats with at least " +
        $"{NumberFormat.Quantity(StatisticsConstants.PeriodChanges.MoverFloor, "message")} in one of the windows, and a new chat is marked new instead of " +
        "growing. The line is the chat's messages per day over both windows, the dashed mark where the window starts.";

    protected static string MessagesValue(PeriodChanges changes) => changes.MessagesChangePercentage is { } change
        ? $"{NumberFormat.Integer(changes.MessagesNow)} · {NumberFormat.SignedPercentValue(change)}"
        : NumberFormat.Integer(changes.MessagesNow);

    protected static string Before(int count) => $"{NumberFormat.Integer(count)} before";
}

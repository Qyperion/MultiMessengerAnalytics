using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Extensions;

public static class ScopedAppStateExtensions
{
    extension(ScopedAppState? appState)
    {
        /// <summary>False where the source has nothing newer to give (an imported export): its last year holds all it
        /// ever will, so no sentence speaks of it as still running.</summary>
        public bool HistoryGoesOn => appState?.Services.Has(ProviderCapabilities.LiveUpdates) != false;

        /// <summary>The day running by the clock, whatever the source: yesterday until the day boundary's hour; outside a
        /// circuit, the default boundary in UTC.</summary>
        public DateOnly CalendarToday => appState.StatisticsDayOf(DateTime.UtcNow);

        /// <summary><see cref="CalendarToday"/>, but a session whose history does not go on stands on the day its data
        /// ends: what came after is unknown, not silence.</summary>
        public DateOnly StatisticsToday => !appState.HistoryGoesOn && appState?.Services.DataEndsAtUtc is { } dataEnd
            ? appState.StatisticsDayOf(dataEnd)
            : appState.CalendarToday;

        /// <summary>The day a chat's statistics stand on: <see cref="StatisticsToday"/>, but where the session's chats
        /// end apart (<see cref="CircuitServices.ChatsEndApart"/>) the day of the chat's own last message — its file ends
        /// there, and another chat's later file tells nothing of what came after.</summary>
        /// <param name="history">The chat's whole analysis, not a period's slice.</param>
        public DateOnly StatisticsTodayOf(DialogAnalysisResult history) =>
            !appState.HistoryGoesOn && appState?.Services.ChatsEndApart == true && history.Messages.Count > 0
                ? DateOnly.FromDateTime(history.WholeDialogStatistics.DateStatistics.LastMessageDay)
                : appState.StatisticsToday;

        private DateOnly StatisticsDayOf(DateTime utc) => DateOnly.FromDateTime(
            (appState?.StatisticsSettings ?? StatisticsSettings.Default).DayBoundary.DayOf(appState.ToDisplayTime(utc)));
    }
}

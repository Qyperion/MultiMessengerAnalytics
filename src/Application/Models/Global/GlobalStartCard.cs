using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Models.Global;

public enum GlobalStartStage
{
    NotSummarized,
    Running,
    Summarized,
}

/// <param name="SettingsLink">Where the fact's link leads; null for a fact without one.</param>
public sealed record GlobalStartFact(Icon Icon, string Title, string Text, string? SettingsLink = null);

/// <summary>What Home and an empty Global page say of Global statistics, so both quote one first run.</summary>
public static class GlobalStartCard
{
    public const string Eyebrow = "Start here";

    public const string Title = "See all your chats together";

    public const string WhatGlobalStatisticsGive =
        "Global statistics puts all your chats side by side: who you talk with most, how each chat changed, records and " +
        "leagues, and signals when a chat goes quiet.";

    public const string UpToDate = "Up to date";

    public static GlobalStartStage StageOf(bool isRunning, bool hasSummaries) => isRunning
        ? GlobalStartStage.Running
        : hasSummaries ? GlobalStartStage.Summarized : GlobalStartStage.NotSummarized;

    /// <summary>"Not now" hides only Home's first-run card: the menu and the Global page still lead to the run.</summary>
    public static bool ShowsOnHome(GlobalStartStage stage, bool dismissedOnHome) =>
        stage != GlobalStartStage.NotSummarized || !dismissedOnHome;

    /// <summary>"110 private chats · 43 groups · as of …": a scope without summaries is left out.</summary>
    public static string CoverageLine(int privateChats, int groups, string asOf)
    {
        var parts = new List<string>();
        if (privateChats > 0)
            parts.Add(NumberFormat.Quantity(privateChats, "private chat"));
        if (groups > 0)
            parts.Add(NumberFormat.Quantity(groups, "group"));
        parts.Add($"as of {asOf}");
        return string.Join(" · ", parts);
    }

    /// <param name="estimate">Null while the chats' messages are still being counted.</param>
    public static IReadOnlyList<GlobalStartFact> FirstRunFacts(
        GlobalRunWording wording, bool cachesMessages, GlobalDownloadEstimate? estimate, string messengerName)
    {
        if (!wording.Downloads)
            return [NothingToDownload, NoNeedToWait];

        return [TimeFact(estimate, messengerName), NoNeedToWait, cachesMessages ? OpensFromThisComputer : DownloadsAgain];
    }

    public const string ReadFromTheExport = "Every chat is read from the imported export on this computer.";

    public const string OpensWithoutDownloadingAgain =
        "Every chat you picked opens without downloading again — only new messages are fetched.";

    private static readonly GlobalStartFact NothingToDownload = new(Fas.HardDrive, "Nothing to download", ReadFromTheExport);

    private static readonly GlobalStartFact NoNeedToWait = new(Fas.MugHot,
        "No need to wait here",
        "Browse other pages meanwhile. You can stop the run and resume it later — finished chats are kept.");

    private static readonly GlobalStartFact OpensFromThisComputer = new(Fas.HardDrive,
        "Then chats open from this computer",
        OpensWithoutDownloadingAgain);

    public static GlobalStartFact DownloadsAgain { get; } = new(Fas.HardDrive,
        "Keep downloaded data is off",
        "Chats download again on every opening.",
        AppRoutes.Settings);

    private static GlobalStartFact TimeFact(GlobalDownloadEstimate? estimate, string messengerName)
    {
        if (estimate is not { } counted)
        {
            return new(Fas.Clock, "Counting messages…",
                $"The time appears once they are counted: {messengerName} limits how fast messages can be downloaded, so the " +
                "first run takes a while.");
        }

        return new(Fas.Clock,
            counted.TellsTime
                ? $"{GlobalDownloadEstimate.HowLong(counted.EstimatedDuration, opensSentence: true)} for this account"
                : "The first run takes a while",
            $"The first run downloads every chat you pick, and {messengerName} limits how fast messages can be downloaded." +
            (counted.UncountedChats > 0 ? $" {counted.UncountedChatsText}, so it may take longer." : string.Empty));
    }

    /// <summary>The picker's figures for the scopes not yet summarized, whose every chat counts as new.</summary>
    /// <returns>Null while the picker's inputs are unread or a chat's messages are still being counted.</returns>
    public static GlobalDownloadEstimate? FirstRunEstimate(
        GlobalPickerInputs? inputs, ScopedAppState appState, IEnumerable<DialogKind> scopesWithoutSummaries)
    {
        ArgumentNullException.ThrowIfNull(appState);
        ArgumentNullException.ThrowIfNull(scopesWithoutSummaries);

        if (inputs is null)
            return null;

        var selected = scopesWithoutSummaries
            .SelectMany(scope => inputs.RowsFor(appState, scope.ToConversationKind(), (_, _) => GlobalSummaryState.None))
            .Where(inputs.Selection.IsSelected)
            .ToList();
        return GlobalPickerInputs.EstimateOnceCounted(selected, GlobalRunWording.Of(appState.Services), appState.IsCountingMessages);
    }
}

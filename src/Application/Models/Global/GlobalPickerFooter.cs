using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Models.Global;

public sealed record GlobalPickerTime(Icon Icon, string Value, string Label);

/// <param name="CoveredShare">From 0 to 1; 0 also when there is no message at all.</param>
public sealed record GlobalPickerCoverBar(string Covered, string ToGet, double CoveredShare, bool HasMessages);

/// <summary>The facts under the Global picker's lists: how long the run takes, how many chats it holds and how many of
/// their messages are already on this computer.</summary>
public static class GlobalPickerFooter
{
    /// <returns>Null for a session that downloads nothing, whose run takes no time worth telling.</returns>
    public static GlobalPickerTime? TimeOf(
        GlobalDownloadEstimate? estimate, GlobalRunPlan plan, int selectedCount, GlobalRunWording wording, string messengerName)
    {
        if (!wording.Downloads)
            return null;

        if (estimate is not { } counted)
            return new(Fas.Clock, "…", "estimated time · counting messages…");

        if (!counted.TellsTime)
            return new(Fas.Clock, Placeholder.Missing, $"estimated time · {counted.UncountedChatsText}");

        if (counted.EstimatedDuration > TimeSpan.Zero)
        {
            return new(Fas.Clock, GlobalDownloadEstimate.HowLong(counted.EstimatedDuration, opensSentence: true),
                counted.UncountedChats > 0
                    ? $"estimated time · {counted.UncountedChatsText}, so it may take longer"
                    : $"estimated time · {messengerName} limits how fast messages can be downloaded");
        }

        if (selectedCount == 0)
            return new(Fas.Clock, Placeholder.Missing, "estimated time · no chat selected");

        return plan.HasWork
            ? new(Fas.Check, "Nothing to download", "the messages of the chats selected are on this computer")
            : new(Fas.Check, GlobalStartCard.UpToDate, "nothing to download for the chats selected");
    }

    public static string SelectedChatsLabel(GlobalRunPlan plan) =>
        GlobalRunLabels.PlanBreakdown(plan) is { } breakdown ? $"chats selected · {breakdown}" : "chats selected";

    /// <returns>Null while a selected chat's messages are still being counted.</returns>
    public static GlobalPickerCoverBar? CoverOf(GlobalDownloadEstimate? estimate, GlobalRunWording wording)
    {
        if (estimate is not { } counted)
            return null;

        var total = counted.AlreadyCoveredMessages + counted.MessagesToDownload;
        return new GlobalPickerCoverBar(
            $"{NumberFormat.Integer(counted.AlreadyCoveredMessages)} already covered",
            $"{NumberFormat.Integer(counted.MessagesToDownload)} to {wording.Get}",
            total == 0 ? 0 : (double)counted.AlreadyCoveredMessages / total,
            total > 0);
    }

    /// <summary>Only a run that downloads has a wait worth stopping.</summary>
    public static bool OffersStopAndResume(GlobalDownloadEstimate? estimate, GlobalRunWording wording) =>
        wording.Downloads && estimate is { } counted && counted.EstimatedDuration > TimeSpan.Zero;
}

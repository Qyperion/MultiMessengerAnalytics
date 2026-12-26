using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ScoutingProgressPanelComponent : ComponentBase
{
    [Parameter, EditorRequired] public ScoutingProgress Progress { get; set; } = default!;

    /// <summary>False for a provider without photos: the panel then tracks the counts alone.</summary>
    [Parameter] public bool ShowsPhotos { get; set; } = true;

    protected string Title => ShowsPhotos ? "Counts and photos" : CountsLabel;

    [Parameter, EditorRequired] public string CountsLabel { get; set; } = default!;

    [Parameter, EditorRequired] public string PhotosLabel { get; set; } = default!;

    /// <summary>Once every count and photo is in, the list itself shows them: the panel stays only while counting or
    /// when something could not be loaded.</summary>
    internal static bool IsShown(ScoutingProgress progress) =>
        progress is not { IsComplete: true, IsActive: false, PhotosFailed: 0 };

    protected string LoadedOfTotal(int loaded) => $"{NumberFormat.Integer(loaded)} / {NumberFormat.Integer(Progress.Total)}";

    protected static ProgressStatus CountsProgressStatus(ScoutingProgress progress) => MetricStatus(progress.CountsPercent, progress.IsActive);

    protected static ProgressStatus PhotosProgressStatus(ScoutingProgress progress) =>
        progress.PhotosFailed > 0 && !progress.IsActive
            ? ProgressStatus.Exception
            : MetricStatus(progress.PhotosPercent, progress.IsActive);

    protected static string RemainingNote(int remaining, bool isActive)
    {
        if (remaining == 0)
            return "All loaded";

        return isActive ? $"{NumberFormat.Integer(remaining)} pending" : $"{NumberFormat.Integer(remaining)} unavailable";
    }

    protected static string PhotosNote(ScoutingProgress progress)
    {
        if (progress.PhotosFailed == 0)
            return RemainingNote(progress.PhotosRemaining, progress.IsActive);

        if (progress.PhotosRemaining > 0)
            return $"{NumberFormat.Integer(progress.PhotosRemaining)} pending · {NumberFormat.Integer(progress.PhotosFailed)} unavailable";

        return $"{NumberFormat.Integer(progress.PhotosLoaded)} loaded · {NumberFormat.Integer(progress.PhotosFailed)} unavailable";
    }

    private static ProgressStatus MetricStatus(double percent, bool isActive) =>
        percent >= 100 ? ProgressStatus.Success
        : isActive ? ProgressStatus.Active
        : ProgressStatus.Normal;
}

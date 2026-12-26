using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

/// <summary>A request for a new (history, bounds) pair cancels the slice in flight for the old one. The bounds, not the
/// period: "the last 3 months" move with the day.</summary>
public sealed class PeriodSliceState
{
    private DialogAnalysisResult? _source;
    private PeriodBounds? _bounds;
    private DialogAnalysisResult? _slice;
    private bool _isReady;
    private readonly SupersedingRun _run = new();

    private bool IsAskedFor(DialogAnalysisResult history, PeriodBounds bounds) =>
        ReferenceEquals(_source, history) && _bounds == bounds;

    private bool IsReadyFor(DialogAnalysisResult history, PeriodBounds bounds) => _isReady && IsAskedFor(history, bounds);

    /// <summary>Null while the slice is computed, and for a period without messages.</summary>
    public DialogAnalysisResult? Shown(DialogAnalysisResult history, PeriodBounds bounds) =>
        IsReadyFor(history, bounds) ? _slice : null;

    public bool IsEmpty(DialogAnalysisResult history, PeriodBounds bounds) =>
        IsReadyFor(history, bounds) && _slice is null;

    /// <summary>Returns the work for the page to run on its dispatcher, so the slice lands between renders; null when
    /// that pair is already asked for.</summary>
    public Func<Task>? Request(
        DialogAnalysisResult history,
        PeriodBounds bounds,
        Func<CancellationToken, Task<DialogAnalysisResult?>> compute,
        Func<Task> onReady)
    {
        if (IsAskedFor(history, bounds))
            return null;

        var run = _run.Start();
        _source = history;
        _bounds = bounds;
        _slice = null;
        _isReady = false;

        return async () =>
        {
            var (completed, slice) = await run.CompleteAsync(compute).ConfigureAwait(true);
            if (!completed)
                return;

            _slice = slice;
            _isReady = true;
            await onReady().ConfigureAwait(false);
        };
    }

    public void Cancel()
    {
        _run.Cancel();
        _source = null;
        _bounds = null;
        _slice = null;
        _isReady = false;
    }
}

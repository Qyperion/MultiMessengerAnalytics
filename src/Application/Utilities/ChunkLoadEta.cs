using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>Gated like the global run's ETA, on the same share of the work, so the stage line never shows a wild
/// number.</summary>
/// <param name="isRationed">Whether the messenger lets only <see cref="ProviderLimits.MessagePagesPerWindow"/> chunks
/// through at a time. The pauses between are most of a long load and none of its first seconds, so the pace alone would
/// promise it several times shorter.</param>
public sealed class ChunkLoadEta(bool isRationed, TimeProvider? timeProvider = null)
{
    private static readonly TimeSpan MinimumElapsed = TimeSpan.FromSeconds(10);
    private const double MinimumLoadedShare = GlobalLoadingProgress.MinimumProcessedShareForEta;

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private (DateTimeOffset At, int Chunks)? _baseline;

    // When the current ration began, or begins once a pause ends, and the chunks loaded before it.
    private (DateTimeOffset OpensAt, int Chunks) _window;
    private TimeSpan _paused;

    /// <summary>A pause the messenger asked for: the next ration begins at its end. The same pause may be told many times
    /// over.</summary>
    public void PauseUntil(DateTimeOffset until, int loadedChunks)
    {
        if (until == _window.OpensAt)
            return;

        _paused += PositiveOrZero(until - _time.GetUtcNow());
        _window = (until, loadedChunks);
    }

    public TimeSpan? TimeLeft(int loadedChunks, int expectedChunks)
    {
        if (expectedChunks <= 0 || loadedChunks >= expectedChunks)
            return null;

        var now = _time.GetUtcNow();
        if (_baseline is not { } baseline)
        {
            _baseline = (now, loadedChunks);
            if (_window == default)
                _window = (now, loadedChunks);
            // Of a pause told before this first look, only what is left of it falls within the time counted from here.
            _paused = PositiveOrZero(_window.OpensAt - now);
            return null;
        }

        var elapsed = now - baseline.At;
        var gained = loadedChunks - baseline.Chunks;
        if (elapsed < MinimumElapsed || gained <= 0 || gained < expectedChunks * MinimumLoadedShare)
            return null;

        var pausedSoFar = _paused - PositiveOrZero(_window.OpensAt - now);
        var timePerChunk = (elapsed - pausedSoFar) / gained;
        var atThisPace = timePerChunk * (expectedChunks - loadedChunks);
        if (!isRationed)
            return atThisPace;

        var (windowsAfterThis, chunksInTheLast) = Math.DivRem(expectedChunks - _window.Chunks - 1, ProviderLimits.MessagePagesPerWindow);
        var lastWindowOpensIn = _window.OpensAt + windowsAfterThis * ProviderLimits.MessagePagesWindow - now;
        if (lastWindowOpensIn <= TimeSpan.Zero)
            return atThisPace;

        var throughTheRations = lastWindowOpensIn + timePerChunk * (chunksInTheLast + 1);
        return throughTheRations > atThisPace ? throughTheRations : atThisPace;
    }

    private static TimeSpan PositiveOrZero(TimeSpan span) => span > TimeSpan.Zero ? span : TimeSpan.Zero;
}

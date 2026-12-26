using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Pace and ETA use the download weight, so chats that skip or re-read the cache neither inflate the pace nor
/// count as work left. Weights are estimates: clamp them.</summary>
/// <remarks>Single writer (the sequential workflow), read by the circuit: the lock guards the completion list, scalars
/// are read live.</remarks>
public sealed class GlobalLoadingProgress
{
    private static readonly TimeSpan NotifyInterval = TimeSpan.FromMilliseconds(200);

    // Telegram lets about 31 requests through before its first flood wait, so a cost taken earlier would promise a run
    // several times shorter; a minute spans that burst and the pause after it.
    private static readonly TimeSpan MinimumElapsedForEta = TimeSpan.FromMinutes(1);
    internal const double MinimumProcessedShareForEta = 0.02;

    private readonly Lock _lock = new();
    private readonly List<Completion> _completions = [];
    private readonly GlobalRunChat[] _chats;
    private long[] _downloadWeights;
    private long[] _downloadRequests;
    private long _totalDownloadRequests;
    private long _completedDownloadRequests;
    private long _currentChatDownloadRequests;
    private readonly TimeProvider _time;
    private readonly DateTimeOffset _startedAt;
    private DateTimeOffset? _finishedAt;
    private int? _currentIndex;
    private DateTimeOffset _currentChatStartedAt;
    private TimeSpan _completedDownloadTime;
    private readonly NotificationThrottle _notifyThrottle;
    private readonly CancellationTokenSource _cancellation = new();

    public GlobalLoadingProgress(IReadOnlyList<GlobalRunChat> chats, TimeProvider? timeProvider = null)
    {
        _chats = [.. chats];
        _downloadWeights = new long[chats.Count];
        _downloadRequests = new long[chats.Count];
        _time = timeProvider ?? TimeProvider.System;
        _startedAt = _time.GetUtcNow();
        _notifyThrottle = new NotificationThrottle(NotifyInterval, _time);
        TotalChats = chats.Count;
        TotalWeight = Math.Max(1, chats.Sum(chat => chat.Weight));
        Selections = [.. chats.Select(chat => chat.Selection)];
    }

    public int TotalChats { get; }
    public long TotalWeight { get; }

    /// <summary>Kept for "resume": the workflow's Data dies with the run.</summary>
    public IReadOnlyList<GlobalChatSelection> Selections { get; }

    /// <summary>The Global scope the run was started from; null when it was started outside one.</summary>
    public DialogKind? OpenedFromScope { get; init; }

    public bool IsRunning { get; private set; } = true;

    /// <summary><paramref name="seenRunning"/> once <paramref name="current"/> is that run, finished. A start that failed
    /// puts back the finished run before it, which is not the failed one's finish.</summary>
    public static GlobalLoadingProgress? FinishedOf(GlobalLoadingProgress? seenRunning, GlobalLoadingProgress? current) =>
        current is { IsRunning: false } && ReferenceEquals(seenRunning, current) ? current : null;

    public bool WasCancelled { get; private set; }
    public bool CancellationRequested => _cancellation.IsCancellationRequested;

    public CancellationToken StopToken => _cancellation.Token;

    /// <summary>Asked to stop, and still on the step it was at.</summary>
    public bool IsStopping => IsRunning && CancellationRequested;

    public int DoneChats { get; private set; }
    public int SummarizedCount { get; private set; }
    public int SkippedCount { get; private set; }
    public int EmptyCount { get; private set; }
    public int RemovedCount { get; private set; }
    public int FailedCount { get; private set; }
    public long CompletedWeight { get; private set; }
    public long CompletedDownloadWeight { get; private set; }

    public GlobalRunChat? CurrentChat { get; private set; }
    public GlobalChatStage CurrentStage { get; private set; }
    public long CurrentChatWeight { get; private set; }
    public long CurrentChatDownloadWeight { get; private set; }
    public int CurrentLoadedChunks { get; private set; }

    /// <summary>The pause the messenger asked the run to sit out; null while the run does not wait.</summary>
    public ProviderWait? CurrentWait { get; private set; }
    public int CurrentExpectedChunks { get; private set; }

    public double OverallPercent
    {
        get
        {
            var completed = CompletedWeight + CurrentChatWeight * CurrentChatFraction;
            return Math.Clamp(Math.Floor(100.0 * completed / TotalWeight), 0, 100);
        }
    }

    public double CurrentChatPercent => Math.Clamp(Math.Floor(100.0 * CurrentChatFraction), 0, 100);

    /// <summary>Unscouted chats weigh 1 each, which makes a "messages" figure repeat the chat counter.</summary>
    public bool HasMessageWeights => TotalWeight > TotalChats;

    public long ApproxProcessedMessages =>
        (long)Math.Clamp(CompletedWeight + CurrentChatWeight * CurrentChatFraction, 0, TotalWeight);

    public long CurrentChatLoadedMessages => (long)(CurrentChatWeight * CurrentChatFraction);

    public TimeSpan Elapsed => (_finishedAt ?? _time.GetUtcNow()) - _startedAt;

    public TimeSpan? EstimatedTimeLeft
    {
        get
        {
            if (!IsRunning || _totalDownloadRequests == 0)
                return null;

            var timePerRequest = MeasuredDownloads() is { } measured
                ? measured.Elapsed / measured.Requests
                : GlobalDownloadEstimate.TimePerRequest;
            return Math.Max(0, _totalDownloadRequests - DownloadedRequests) * timePerRequest;
        }
    }

    public double? ApproxDownloadedMessagesPerMinute => MeasuredDownloads() is { } measured
        ? measured.Messages / measured.Elapsed.TotalMinutes
        : null;

    private (double Messages, double Requests, TimeSpan Elapsed)? MeasuredDownloads()
    {
        if (!IsRunning || _totalDownloadRequests == 0)
            return null;

        var requests = DownloadedRequests;
        var elapsed = DownloadElapsed;
        if (elapsed < MinimumElapsedForEta || requests <= 0 || requests < _totalDownloadRequests * MinimumProcessedShareForEta)
            return null;

        return (CompletedDownloadWeight + CurrentChatDownloadedWeight, requests, elapsed);
    }

    private double DownloadedRequests => _completedDownloadRequests + CurrentChatDownloadedRequests;

    private TimeSpan DownloadElapsed => _currentIndex is not null && CurrentChatDownloadWeight > 0
        ? _completedDownloadTime + (_time.GetUtcNow() - _currentChatStartedAt)
        : _completedDownloadTime;

    // Only a chat with nothing cached downloads its chunks; with a cached base the loop re-reads the cache and the new
    // tail arrives in one step, credited on completion.
    private double CurrentChatDownloadedWeight => IsFullDownload ? CurrentChatDownloadWeight * CurrentChatFraction : 0;

    private double CurrentChatDownloadedRequests => IsFullDownload ? _currentChatDownloadRequests * CurrentChatFraction : 0;

    // Both count the same messages: only an import tells its service rows apart, and it downloads nothing.
    private bool IsFullDownload => CurrentChatDownloadWeight > 0 && CurrentChatDownloadWeight == CurrentChatWeight;

    public bool HasFailures => FailedCount > 0;

    private double CurrentChatFraction => CurrentExpectedChunks > 0
        ? Math.Min(1.0, (double)CurrentLoadedChunks / CurrentExpectedChunks)
        : 0;

    // Requested at once, yet what waits for it goes on elsewhere, not on the circuit that asked.
    public void RequestCancellation() => _ = _cancellation.CancelAsync();

    /// <param name="downloadWeights">Indexed like the constructor's chat weights.</param>
    public void AssignDownloadWeights(IReadOnlyList<long> downloadWeights)
    {
        if (downloadWeights.Count != TotalChats)
            throw new ArgumentException($"Expected {TotalChats} download weights, got {downloadWeights.Count}.", nameof(downloadWeights));

        lock (_lock)
        {
            _downloadWeights = [.. downloadWeights];
            _downloadRequests = [.. downloadWeights.Select(GlobalDownloadVolume.Requests)];
            _totalDownloadRequests = _downloadRequests.Sum();
        }
    }

    /// <summary>For a chat the conversation lists do not name.</summary>
    public void NameChat(int index, string name)
    {
        lock (_lock)
            _chats[index] = _chats[index] with { Name = name };
    }

    public void BeginChat(int index)
    {
        lock (_lock)
        {
            _currentIndex = index;
            _currentChatStartedAt = _time.GetUtcNow();
            CurrentChat = _chats[index];
            CurrentStage = GlobalChatStage.Preparing;
            CurrentChatWeight = _chats[index].Weight;
            CurrentChatDownloadWeight = _downloadWeights[index];
            _currentChatDownloadRequests = _downloadRequests[index];
            CurrentLoadedChunks = 0;
            CurrentExpectedChunks = 0;
        }
    }

    public void UpdateChunkProgress(int loadedChunks, int expectedChunks)
    {
        lock (_lock)
        {
            CurrentLoadedChunks = loadedChunks;
            CurrentExpectedChunks = expectedChunks;
            CurrentStage = IsFullDownload ? GlobalChatStage.Downloading : GlobalChatStage.LoadingCache;
        }
    }

    public void EnterStage(GlobalChatStage stage)
    {
        lock (_lock)
            CurrentStage = stage;
    }

    public void BeginProviderWait(ProviderWait wait)
    {
        lock (_lock)
            CurrentWait = wait;
    }

    public void EndProviderWait()
    {
        lock (_lock)
            CurrentWait = null;
    }

    /// <summary>Takes an index: a chat can fail before it begins, and its weight must still complete.</summary>
    public void CompleteChat(int index, GlobalChatOutcome outcome)
    {
        lock (_lock)
        {
            TimeSpan? duration = _currentIndex == index ? _time.GetUtcNow() - _currentChatStartedAt : null;
            _completions.Add(new Completion(index, outcome, duration));
            DoneChats++;
            CompletedWeight += _chats[index].Weight;
            CompletedDownloadWeight += _downloadWeights[index];
            _completedDownloadRequests += _downloadRequests[index];
            if (duration is { } spent && CurrentChatDownloadWeight > 0)
                _completedDownloadTime += spent;

            switch (outcome.Result)
            {
                case GlobalChatResult.Summarized: SummarizedCount++; break;
                case GlobalChatResult.Skipped: SkippedCount++; break;
                case GlobalChatResult.Empty: EmptyCount++; break;
                case GlobalChatResult.Removed: RemovedCount++; break;
                case GlobalChatResult.Failed: FailedCount++; break;
            }

            ClearCurrentChat();
        }
    }

    public void Finish(bool cancelled)
    {
        lock (_lock)
        {
            IsRunning = false;
            WasCancelled = cancelled;
            _finishedAt = _time.GetUtcNow();
            ClearCurrentChat();
        }
    }

    private void ClearCurrentChat()
    {
        _currentIndex = null;
        CurrentChat = null;
        CurrentStage = GlobalChatStage.Preparing;
        CurrentChatWeight = 0;
        CurrentChatDownloadWeight = 0;
        _currentChatDownloadRequests = 0;
        CurrentLoadedChunks = 0;
        CurrentExpectedChunks = 0;
        CurrentWait = null;
    }

    /// <summary>In completion order.</summary>
    public IReadOnlyList<GlobalChatOutcome> SnapshotOutcomes()
    {
        lock (_lock)
            return [.. _completions.Select(completion => completion.Outcome)];
    }

    /// <summary>In run order.</summary>
    public IReadOnlyList<GlobalRunChatStatus> SnapshotChats()
    {
        lock (_lock)
        {
            var statuses = _chats
                .Select((chat, index) => new GlobalRunChatStatus
                {
                    Chat = chat,
                    State = index == _currentIndex ? GlobalRunChatState.Current : GlobalRunChatState.Queued,
                })
                .ToArray();
            foreach (var completion in _completions)
                statuses[completion.Index] = StatusOf(completion);

            return statuses;
        }
    }

    public IReadOnlyList<GlobalRunChatStatus> SnapshotRecentlyFinished(int count)
    {
        lock (_lock)
            return [.. _completions.TakeLast(count).Reverse().Select(StatusOf)];
    }

    private GlobalRunChatStatus StatusOf(Completion completion) => new()
    {
        Chat = _chats[completion.Index],
        State = completion.Outcome.Result switch
        {
            GlobalChatResult.Summarized => GlobalRunChatState.Summarized,
            GlobalChatResult.Skipped => GlobalRunChatState.Skipped,
            GlobalChatResult.Empty => GlobalRunChatState.Empty,
            GlobalChatResult.Removed => GlobalRunChatState.Removed,
            _ => GlobalRunChatState.Failed,
        },
        Reason = completion.Outcome.Reason,
        Duration = completion.Duration,
    };

    /// <summary>Chat start and run end must publish unthrottled, so the throttle never hides a final state.</summary>
    public void NotifyThrottled(CircuitNotifier notifier)
    {
        if (_notifyThrottle.TryEnter())
            notifier.StateHasChangedSafe(StateTopic.GlobalLoading);
    }

    private sealed record Completion(int Index, GlobalChatOutcome Outcome, TimeSpan? Duration);
}

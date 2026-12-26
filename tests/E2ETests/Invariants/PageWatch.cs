using Microsoft.Playwright;

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>What the browser reports about a page as it goes: errors in its console, its own exceptions, failed
/// requests. Read in parts, each part laid to the state the walk was in.</summary>
public sealed class PageWatch
{
    // What a request still in flight gets when the page it belongs to is left, which the walk's own moves do; with no
    // move after it, the page itself gave up on the request.
    private const string AbortedByNavigation = "net::ERR_ABORTED";

    private readonly ConcurrentQueue<(string Invariant, string Detail)> _seen = new();
    private readonly ConcurrentQueue<(long Address, string Detail)> _aborted = new();
    private readonly ConditionalWeakTable<IRequest, StrongBox<long>> _addressOf = [];

    // Counts the main frame's moves to another address: a request made before a move and cut off belongs to what the
    // page left, even when the page asked for it after the next document was already on its way. The browser reports
    // the cut before the move, so a cut request is judged only when it is read.
    private long _address;

    public PageWatch(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
                _seen.Enqueue((Invariant.Console, message.Text));
        };
        page.PageError += (_, error) => _seen.Enqueue((Invariant.Console, $"page error: {error}"));
        page.FrameNavigated += (_, frame) =>
        {
            if (frame == page.MainFrame)
                Interlocked.Increment(ref _address);
        };
        page.Request += (_, request) => _addressOf.AddOrUpdate(request, new StrongBox<long>(Interlocked.Read(ref _address)));
        page.Response += (_, response) =>
        {
            if (response.Status >= 400)
                _seen.Enqueue((Invariant.Network, $"{response.Status} {response.Request.Method} {response.Url}"));
        };
        page.RequestFailed += (_, request) => OnRequestFailed(request);
    }

    /// <summary>Everything seen since the last call, laid to <paramref name="where"/>.</summary>
    public IReadOnlyList<Violation> Take(string where)
    {
        var taken = new List<Violation>();
        while (_seen.TryDequeue(out var seen))
            taken.Add(new Violation(seen.Invariant, where, seen.Detail));

        var address = Interlocked.Read(ref _address);
        while (_aborted.TryDequeue(out var aborted))
        {
            if (aborted.Address == address)
                taken.Add(new Violation(Invariant.Network, where, aborted.Detail));
        }

        return taken;
    }

    private void OnRequestFailed(IRequest request)
    {
        var failure = request.Failure ?? "failed";
        var detail = $"{failure} {request.Method} {request.Url}";
        if (failure == AbortedByNavigation && _addressOf.TryGetValue(request, out var address))
            _aborted.Enqueue((address.Value, detail));
        else
            _seen.Enqueue((Invariant.Network, detail));
    }
}

using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Infrastructure;

using System.Diagnostics;
using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>Holds one walk's pages to <see cref="Invariants.Invariant"/>: at each state the walk reaches it waits for the page to
/// settle, reads it, and keeps what is wrong, so one run names every fault instead of the first. Violations its
/// <see cref="WalkExceptions"/> excuse are let pass.</summary>
public sealed class PageCheck
{
    /// <summary>How long the page must not change, nothing on it loading, to count as settled.</summary>
    public const int QuietMilliseconds = 150;

    private const float SettleTimeoutMilliseconds = 15_000;

    // A chart may draw a moment after the page has settled.
    private const float GraceMilliseconds = 3_000;
    private const float SettlePollingMilliseconds = 50;

    private static readonly JsonSerializerOptions FactsJson = new() { PropertyNameCaseInsensitive = true };

    /// <summary>The messengers a page may name, each by the word that names it in any of its names.</summary>
    private static readonly string[] Messengers = ["Telegram", "Instagram", "WhatsApp", "Facebook", "Signal"];

    private readonly IPage _page;
    private readonly PageWatch _watch;
    private readonly HostLog _hostLog;
    private readonly string _scope;
    private readonly string[] _foreignMessengers;
    private readonly IReadOnlyList<string> _closedRoutes;
    private readonly List<Violation> _found = [];
    private readonly HashSet<WalkException> _used = [];

    /// <param name="messenger">The messenger of the session, as its provider names it: the page names no other.</param>
    /// <param name="closedRoutes">The pages this host opens to no one: no page links to them.</param>
    public PageCheck(IAppPage app, string scope, string? messenger = null, IReadOnlyList<string>? closedRoutes = null)
    {
        ArgumentNullException.ThrowIfNull(app);

        _page = app.Page;
        _watch = app.Watch;
        _hostLog = new HostLog(app.Host);
        _scope = scope;
        _foreignMessengers = messenger is null ? [] : [.. Messengers.Where(name => !messenger.Contains(name, StringComparison.Ordinal))];

        _closedRoutes = closedRoutes ?? [];

        // What came before the walk is not its business.
        _watch.Take(scope);
    }

    public IReadOnlyList<Violation> Found => _found;

    public Task<bool> SettleAsync() => SettleAsync(_page);

    /// <summary>Waits until nothing on the page loads and it has not changed for <see cref="QuietMilliseconds"/>; false
    /// when that never comes.</summary>
    public static async Task<bool> SettleAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        try
        {
            await page.WaitForFunctionAsync(
                "quiet => !!window.__e2e && window.__e2e.settled(quiet)",
                QuietMilliseconds,
                new PageWaitForFunctionOptions { Timeout = SettleTimeoutMilliseconds, PollingInterval = SettlePollingMilliseconds });
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    /// <summary>Settles the page, then holds it to every invariant.</summary>
    public async Task CheckAsync(string where)
    {
        var started = Stopwatch.GetTimestamp();
        var settled = await SettleAsync();
        var facts = await FactsAsync();
        var isFilled = facts.EmptyCards.Count > 0 && await ComesTrueAsync("() => window.__e2e.emptyCards().length === 0");
        // A chart drawn while its tab was hidden takes its size a moment after the tab opens.
        var isSized = facts.FlatCharts.Count > 0 && await ComesTrueAsync("() => window.__e2e.facts().flatCharts.length === 0");
        if (isFilled || isSized)
            facts = await FactsAsync();

        if (!settled)
        {
            Record(new Violation(Invariant.Content, where, facts.Busy.Count > 0
                ? $"still loading after {SettleTimeoutMilliseconds / 1000:0} s: {string.Join(", ", facts.Busy)}"
                : $"kept changing for {SettleTimeoutMilliseconds / 1000:0} s"));
        }

        foreach (var chart in facts.FailedCharts)
            Record(new Violation(Invariant.Charts, where, $"a chart could not be drawn in “{chart}”"));
        foreach (var chart in facts.FlatCharts)
            Record(new Violation(Invariant.Charts, where, $"{chart} has no size"));
        foreach (var line in facts.BadText)
            Record(new Violation(Invariant.Text, where, line));
        if (facts.IsEmpty)
            Record(new Violation(Invariant.Content, where, $"nothing on {facts.Address}"));
        if (facts.PageWidth > facts.ViewportWidth + 1)
            Record(new Violation(Invariant.Layout, where, $"the page is {facts.PageWidth} px wide in a {facts.ViewportWidth} px window"));
        if (facts.IsReconnecting)
            Record(new Violation(Invariant.Circuit, where, "the page shows that it lost the server"));
        if (facts.MissingDataNotes > 1)
            Record(new Violation(Invariant.Content, where, $"{facts.MissingDataNotes} notes on missing data, where one says it for the tab"));
        foreach (var card in facts.EmptyCards)
            Record(new Violation(Invariant.Content, where, $"the card “{card}” holds nothing"));
        if (_foreignMessengers.Length > 0)
        {
            foreach (var line in await _page.EvaluateAsync<string[]>("words => window.__e2e.naming(words)", _foreignMessengers))
                Record(new Violation(Invariant.Text, where, $"names another messenger: {line}"));
        }

        if (_closedRoutes.Count > 0)
        {
            foreach (var link in await _page.EvaluateAsync<string[]>("routes => window.__e2e.linksTo(routes)", _closedRoutes))
                Record(new Violation(Invariant.Address, where, $"links to a closed page: {link}"));
        }

        TakeReports(where);
        WalkTimings.Record(_scope, where, Stopwatch.GetElapsedTime(started));
    }

    private async Task<PageFacts> FactsAsync() =>
        (await _page.EvaluateAsync<JsonElement>("() => window.__e2e.facts()")).Deserialize<PageFacts>(FactsJson)
        ?? throw new InvalidOperationException("The page gave no facts.");

    private async Task<bool> ComesTrueAsync(string condition)
    {
        try
        {
            await _page.WaitForFunctionAsync(
                condition,
                null,
                new PageWaitForFunctionOptions { Timeout = GraceMilliseconds, PollingInterval = SettlePollingMilliseconds });
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    /// <summary>The browser's and the host's reports since the last check, laid to <paramref name="where"/>.</summary>
    public void TakeReports(string where)
    {
        foreach (var violation in _watch.Take(where).Concat(_hostLog.Take(where)))
            Record(violation);
    }

    public void Record(Violation violation)
    {
        ArgumentNullException.ThrowIfNull(violation);

        var excuse = WalkExceptions.Of(_scope).FirstOrDefault(exception => exception.Excuses(violation));
        if (excuse is not null)
        {
            _used.Add(excuse);
            return;
        }

        _found.Add(violation);
    }

    /// <summary>Runs the walk; a walk that stops is a violation too, and the ones before it are kept.</summary>
    public async Task RunAsync(Func<Task> walk, Func<string> whereNow)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(whereNow);

        try
        {
            await walk();
        }
        catch (PageStoppedAnsweringException exception)
        {
            TakeReports(whereNow());
            _found.Add(new Violation(Invariant.Circuit, whereNow(), exception.Message));
        }
        catch (Exception exception) when (exception is PlaywrightException or TimeoutException or InvalidOperationException)
        {
            TakeReports(whereNow());
            _found.Add(new Violation("walk", whereNow(), $"the walk stopped: {exception.Message}"));
        }
    }

    /// <summary>Fails with every violation the walk met and every exception of the scope that no longer fires.</summary>
    public void AssertClean()
    {
        var unused = WalkExceptions.Of(_scope).Where(exception => !_used.Contains(exception)).ToList();
        if (_found.Count == 0 && unused.Count == 0)
            return;

        var lines = _found.Select(violation => violation.ToString())
            .Concat(unused.Select(exception => $"[unused exception] {exception}"));
        Assert.Fail($"The walk “{_scope}” found {_found.Count} violation(s) and {unused.Count} unused exception(s):{Environment.NewLine}"
                    + string.Join(Environment.NewLine, lines));
    }

    private sealed record PageFacts(
        string Address,
        IReadOnlyList<string> FailedCharts,
        IReadOnlyList<string> FlatCharts,
        IReadOnlyList<string> BadText,
        bool IsEmpty,
        IReadOnlyList<string> Busy,
        int PageWidth,
        int ViewportWidth,
        bool IsReconnecting,
        int MissingDataNotes,
        IReadOnlyList<string> EmptyCards);
}

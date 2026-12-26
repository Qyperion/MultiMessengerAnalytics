using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

/// <summary>Records every navigation and moves <see cref="NavigationManager.Uri"/> there, without raising LocationChanged.</summary>
internal sealed class TestNavigationManager : NavigationManager
{
    public TestNavigationManager(string uri = "http://localhost/") => Initialize("http://localhost/", uri);

    public List<(string Uri, bool ForceLoad)> Visits { get; } = [];
    public string? LastUri => Visits.Count == 0 ? null : Visits[^1].Uri;
    public bool LastReplace { get; private set; }
    public int ForcedReloads => Visits.Count(visit => visit.ForceLoad);

    /// <summary>As when the tab itself opens the address: no component asked for it.</summary>
    public void Open(string address)
    {
        Visits.Clear();
        Uri = ToAbsoluteUri(address).ToString();
    }

    protected override void NavigateToCore(string uri, NavigationOptions options)
    {
        Visits.Add((uri, options.ForceLoad));
        LastReplace = options.ReplaceHistoryEntry;
        Uri = ToAbsoluteUri(uri).ToString();
    }
}

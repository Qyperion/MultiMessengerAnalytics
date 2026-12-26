namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <param name="Invariant">One of <see cref="Invariants.Invariant"/>.</param>
/// <param name="Where">The page and the state of it the walk was in: a chat, its tab, a switch's option.</param>
public sealed record Violation(string Invariant, string Where, string Detail)
{
    public override string ToString() => $"[{Invariant}] {Where}: {Detail}";
}

/// <summary>What the walk holds every page to. A walk exception names one of them.</summary>
public static class Invariant
{
    /// <summary>The browser logged an error, the page threw, or the Content-Security-Policy refused something.</summary>
    public const string Console = "console";

    /// <summary>A response of 4xx or 5xx, or a request that broke off.</summary>
    public const string Network = "network";

    /// <summary>The host logged an error or an exception.</summary>
    public const string Server = "server";

    /// <summary>The page stopped answering, or Blazor shows that it lost the server.</summary>
    public const string Circuit = "circuit";

    /// <summary>A chart that failed to draw or has no size.</summary>
    public const string Charts = "charts";

    /// <summary>A value that was never computed or formatted, a placeholder or a type's name in the text.</summary>
    public const string Text = "text";

    /// <summary>A tab with nothing on it, a card holding nothing, more than one note on missing data in a tab, or a
    /// loading indicator still turning once the page has settled.</summary>
    public const string Content = "content";

    /// <summary>The page scrolls sideways at 1920×1080.</summary>
    public const string Layout = "layout";

    /// <summary>An address that does not open what it names.</summary>
    public const string Address = "address";

    /// <summary>A tab stands in the strip though the source tells nothing it shows.</summary>
    public const string Tabs = "tabs";
}

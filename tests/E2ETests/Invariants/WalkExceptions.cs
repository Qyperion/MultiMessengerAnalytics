namespace MultiMessengerAnalytics.E2ETests.Invariants;

/// <summary>Every violation the walks let pass. Each names its walk, the invariant, where and what, and one sentence of
/// why; an entry that stops firing fails its walk.</summary>
public static class WalkExceptions
{
    public static IReadOnlyList<WalkException> All { get; } =
    [
        new(
            "not found",
            Invariant.Network,
            "^/no-such-page$",
            "^404 GET .*/no-such-page$",
            "The page for an unknown address answers with the status 404 on purpose."),
        new(
            "not found",
            Invariant.Console,
            "^/no-such-page$",
            "the server responded with a status of 404",
            "Chrome logs the 404 of the page for an unknown address as an error of its own."),
        new(
            "settings",
            Invariant.Console,
            "^Settings",
            "^Loading the image 'https://gw\\.alipayobjects\\.com/.*violates the following Content Security Policy directive",
            "The layout's template settings drawer on Settings loads its theme previews from a remote host the security policy blocks; the owner left it so until a package update."),
        new(
            "settings",
            Invariant.Network,
            "^Settings",
            "^csp GET https://gw\\.alipayobjects\\.com/",
            "The same previews of the settings drawer, refused by the security policy."),
    ];

    public static IEnumerable<WalkException> Of(string scope) => All.Where(exception => exception.Scope == scope);
}

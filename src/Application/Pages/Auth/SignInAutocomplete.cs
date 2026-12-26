namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>Passed through <c>AdditionalAttributes</c>: a plain <c>autocomplete</c> would bind to the input's boolean
/// <c>AutoComplete</c> parameter, since Blazor matches parameter names regardless of case.</summary>
public static class SignInAutocomplete
{
    public static IReadOnlyDictionary<string, object> Phone { get; } = new Dictionary<string, object>
    {
        ["autocomplete"] = "tel",
    };

    public static IReadOnlyDictionary<string, object> OneTimeCode { get; } = new Dictionary<string, object>
    {
        ["autocomplete"] = "one-time-code",
        ["inputmode"] = "numeric",
    };

    /// <summary>A code that is a word or a phrase, typed as it is written.</summary>
    public static IReadOnlyDictionary<string, object> OneTimeText { get; } = new Dictionary<string, object>
    {
        ["autocomplete"] = "one-time-code",
        ["autocapitalize"] = "off",
        ["spellcheck"] = "false",
    };

    public static IReadOnlyDictionary<string, object> CurrentPassword { get; } = new Dictionary<string, object>
    {
        ["autocomplete"] = "current-password",
    };

    public static IReadOnlyDictionary<string, object> ApiId { get; } = new Dictionary<string, object>
    {
        ["autocomplete"] = "off",
        ["inputmode"] = "numeric",
        ["spellcheck"] = "false",
    };

    public static IReadOnlyDictionary<string, object> ApiHash { get; } = new Dictionary<string, object>
    {
        ["autocomplete"] = "off",
        ["autocapitalize"] = "off",
        ["spellcheck"] = "false",
    };
}

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>The providers write a missing username as an empty string, which stays empty.</summary>
public static class UsernameLabel
{
    private const char Mark = '@';

    public static string Of(string? username) => string.IsNullOrEmpty(username) ? string.Empty : Mark + username;

    /// <summary>Where the username holds the query, written with the mark as it is shown or without. The one rule of the
    /// chat finder and of the lists, as the finder hands its query to a list.</summary>
    public static TextMatch? Match(string? username, string query) =>
        query.TrimStart(Mark) is { Length: > 0 } searched ? TextMatch.In(username, searched) : null;
}

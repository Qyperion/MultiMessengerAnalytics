namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

public static class PersonName
{
    /// <summary>The domain <c>User</c> joins its name the same way, then falls back to the id.</summary>
    public static string Join(string? firstName, string? lastName) =>
        string.Join(' ', new[] { firstName, lastName }.Where(part => !string.IsNullOrEmpty(part)));
}

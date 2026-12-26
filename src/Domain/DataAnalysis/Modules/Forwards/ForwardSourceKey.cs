namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Forwards;

/// <summary>A forward's source as one key: a person by their account where the source keeps one, so a renamed person or
/// a namesake stays apart, otherwise by name. The key goes into the shared-content keys a Global summary stores, so its
/// form never changes.</summary>
internal static class ForwardSourceKey
{
    public const string Hidden = "h:";

    public static string Account(string userId) => "u:" + userId;

    public static string Of(string? userId, string name) => string.IsNullOrEmpty(userId) ? "n:" + name : Account(userId);
}

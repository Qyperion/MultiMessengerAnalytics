using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

internal static class SessionManagerFixture
{
    public const string FileProvider = "Telegram export";

    public static SessionInfo Session(string id, string account, DateTime lastUsedAt, string provider = "Telegram", bool isPending = false, string phone = "380000000000") => new()
    {
        SessionId = id,
        ProviderName = provider,
        AccountName = account,
        Phone = phone,
        LastUsedAt = lastUsedAt,
        IsPending = isPending,
    };

    public static SessionInfo EarlierSession(string id, string? accountId, DateTime? lastUsedAt = null)
    {
        var session = Session(id, "Остап", lastUsedAt ?? new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc));
        session.DecryptionKey = $"{id}-key";
        session.AccountId = accountId;
        session.Preferences = new Dictionary<string, string> { [CustomClaimTypes.UserSettings] = "4" };
        return session;
    }

    public static SessionInfo SigningIn(string id)
    {
        var session = Session(id, string.Empty, DateTime.UtcNow, isPending: true);
        session.DecryptionKey = $"{id}-key";
        return session;
    }

    public static DtoUser Account(string id, string firstName, string lastName = "") => new()
    {
        Id = id,
        FirstName = firstName,
        LastName = lastName,
        Phone = "380000000000",
    };
}

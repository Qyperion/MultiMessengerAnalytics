using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class ZoneChangingDataProvider : FakeDataProvider, IProviderZoneChange
{
    public ZoneChangingDataProvider() =>
        UserInfoHandler = _ => Task.FromResult(new DtoUser { Id = "owner", FirstName = "Olive" });

    public List<TimeZoneInfo> ZoneChanges { get; } = [];

    public ConversationChanges Changes { get; set; } = new();

    public Task<ConversationChanges> ChangeZoneAsync(TimeZoneInfo to, CancellationToken cancellationToken = default)
    {
        ZoneChanges.Add(to);
        return Task.FromResult(Changes);
    }

    public static ConversationChanges OneChatRetimed { get; } = new()
    {
        Updated = [new ChangedConversation(ConversationKind.Private, "alex", "Alex")],
        DataEndsAtUtc = new DateTime(2026, 11, 19, 15, 22, 0, DateTimeKind.Utc),
    };
}

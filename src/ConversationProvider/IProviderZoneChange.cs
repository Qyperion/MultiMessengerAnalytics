using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>For a provider whose source carries no zone, so the times it keeps were read in the zone the session showed
/// then: when the session takes another zone, they are read anew in it.</summary>
public interface IProviderZoneChange
{
    /// <summary>Leaves the data as it was when it fails.</summary>
    /// <returns>Nothing changed for data whose times carry their own zone or were read in one of the same rules.</returns>
    Task<ConversationChanges> ChangeZoneAsync(TimeZoneInfo to, CancellationToken cancellationToken = default);
}

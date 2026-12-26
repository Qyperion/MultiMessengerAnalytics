using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>For the factory of a provider that keeps data, as an import does: the rule by which a repeat sign-in brings
/// it into the account's earlier session. Without one the two sessions stay apart.</summary>
public interface IProviderDataJoin
{
    /// <summary>Whether the data a sign-in brought is of the account of an earlier session's data, though the two name
    /// their owners by different ids: a provider that knows one account by more than one id tells them together.</summary>
    Task<bool> IsSameAccountAsync(IConversationProviderCache signedIn, IConversationProviderCache earlier, CancellationToken cancellationToken = default);

    /// <summary>Whether two sessions whose owners have one id are of one account. An id the messenger gave proves it; a
    /// provider that makes the id from the owner's name tells it by the rest of the data.</summary>
    Task<AccountMatch> MatchOfSameIdAsync(IConversationProviderCache signedIn, IConversationProviderCache earlier, CancellationToken cancellationToken = default);

    /// <summary>Leaves <paramref name="into"/> as it was when it fails.</summary>
    /// <param name="timeZone">The zone the earlier session shows time in, which a provider whose times carry no zone
    /// reads the joining data's times in.</param>
    Task<JoinedProviderData> JoinAsync(
        IConversationProviderCache from, IConversationProviderCache into, TimeZoneInfo timeZone, CancellationToken cancellationToken = default);
}

/// <param name="Owner">Whose the data is after the join; null when no author is the account's own.</param>
public sealed record JoinedProviderData(ConversationChanges Changes, DtoUser? Owner);

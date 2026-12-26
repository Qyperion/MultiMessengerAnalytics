using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

/// <summary>A new file over data already kept is read aside and changes nothing until this step comes back with
/// <see cref="Apply"/> set; back without it, the file is dropped.</summary>
public sealed record FileImportReviewAuthProvider(ConversationChanges Changes, FileImportSummary Summary) : IAuthProvider
{
    public bool Apply { get; init; }
}

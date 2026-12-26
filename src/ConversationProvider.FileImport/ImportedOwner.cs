using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>The account's own user of a session's imported data.</summary>
/// <param name="IsPicked">The user picked it among the authors of a file's groups, so the name is that author's in the
/// file, not necessarily the account's.</param>
public sealed record ImportedOwner(DtoUser User, bool IsPicked);

namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

/// <summary>The file does not tell whose export it is: the user picks themself among the authors of its groups, and
/// passes the step back with <see cref="OwnerUserId"/> set, or left null for none of them.</summary>
public sealed record FileImportOwnerAuthProvider(IReadOnlyList<FileImportAuthor> Authors) : IAuthProvider
{
    public string? OwnerUserId { get; init; }
}

/// <param name="ChatsCount">How many of the file's groups the author wrote in.</param>
public sealed record FileImportAuthor(string UserId, string Name, int MessagesCount, int ChatsCount);

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What the sign-in tells of a file besides its content.</summary>
/// <param name="Name">As the browser named it: for some formats the only place the chat's name is written.</param>
/// <param name="TimeZone">The zone the session shows time in, which a format whose times carry no zone reads them in.
/// Null when the sign-in does not say: a reader never puts the server's own zone in its place.</param>
/// <param name="KnownOwner">The account's own user as the session's data and the files chosen before this one tell
/// it; one with no id when they tell that no author is the account's own; null while nothing has told it.</param>
/// <param name="IsKnownOwnerPicked">The user picked <paramref name="KnownOwner"/> among the authors of a file's groups,
/// so the name is the author's in that file, not necessarily the account's.</param>
public sealed record ExportFile(string? Name, TimeZoneInfo? TimeZone, DtoUser? KnownOwner = null, bool IsKnownOwnerPicked = false)
{
    /// <summary>The chats the session holds and the files chosen before this one hold: a file that holds only a stretch
    /// of its chat may not tell the chat's kind, which the chat kept does.</summary>
    public IReadOnlyList<ExportKnownChat> KnownChats { get; init; } = [];
}

/// <param name="NameId">The id the chat's name gives, where the chat goes under another
/// (<see cref="ExportConversation.NameId"/>); null where it goes under that one.</param>
public sealed record ExportKnownChat(ConversationKind Kind, string Id, string? NameId = null)
{
    /// <summary>The id a file that names the chat as the chat's own files do would give it.</summary>
    public string IdOfName => NameId ?? Id;

    /// <summary>The chat's rows as the import holds them, oldest first, read from the store as they are asked for.</summary>
    public Func<CancellationToken, IAsyncEnumerable<DtoMessage>> ReadMessagesAsync { get; init; } = _ => AsyncEnumerable.Empty<DtoMessage>();
}

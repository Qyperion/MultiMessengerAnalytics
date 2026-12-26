using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>A conversation list as the arrays the app state holds, from what a provider fetched or the cache kept: a list a
/// cached record lacks reads as null (its type skips the constructor on deserialize), so it comes out empty.</summary>
internal sealed record FetchedConversations(DtoDialog[] Dialogs, DtoChat[] Chats, DtoChannel[] Channels)
{
    public static FetchedConversations Of(DtoUserConversations? conversations) => new(
        conversations?.Dialogs?.ToArray() ?? [],
        conversations?.Chats?.ToArray() ?? [],
        conversations?.Channels?.ToArray() ?? []);

    public DtoUserConversations ToCacheRecord(DateTime? fetchedAtUtc) => new()
    {
        Dialogs = Dialogs,
        Chats = Chats,
        Channels = Channels,
        FetchedAtUtc = fetchedAtUtc,
    };
}

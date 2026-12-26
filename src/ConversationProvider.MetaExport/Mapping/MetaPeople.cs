using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

/// <summary>An export names people only by display name, so a person's id is made from it: the same in every chat and
/// every import, and namesakes share it. Imported sessions keep these ids, so the way they are made never changes.</summary>
internal static class MetaPeople
{
    /// <summary>What the app calls the chat with oneself, which an export does not name.</summary>
    public const string OwnChatName = "Your own chat";

    public static string IdOf(string name) => ExportIds.Of(name);

    public static DtoUser UserOf(string name) => ExportUsers.OfDisplayName(IdOf(name), name);
}

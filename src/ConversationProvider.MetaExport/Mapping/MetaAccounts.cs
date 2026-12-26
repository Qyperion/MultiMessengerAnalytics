using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

/// <summary>Whether two imports whose owners share a name are of one account. A wrong "no" leaves two accounts side by
/// side, a wrong "yes" replaces the chats of one with the other's, so in doubt the answer is no.</summary>
internal static class MetaAccounts
{
    // A username both know settles it: a group two accounts of one person are in has the same id in both exports.
    // Without one, two exports of an account share chats, whose ids stay from one export to the next. Parts are compared
    // each with its own kind, for the two archives of Messenger give one chat different ids.
    public static AccountMatch MatchOf(ImportedAccount signedIn, ImportedAccount earlier)
    {
        if (signedIn.Owner?.UserName is { Length: > 0 } userName && earlier.Owner?.UserName is { Length: > 0 } earlierUserName)
            return string.Equals(userName, earlierUserName, StringComparison.OrdinalIgnoreCase) ? AccountMatch.Same : AccountMatch.Different;

        var match = AccountMatch.Unknown;
        foreach (var part in signedIn.ChatsByPart.Keys.Intersect(earlier.ChatsByPart.Keys))
        {
            var chats = ChatsWithOthersOf(signedIn, part);
            var earlierChats = ChatsWithOthersOf(earlier, part);
            if (chats.Count == 0 && earlierChats.Count == 0)
                continue;

            if (!chats.Overlaps(earlierChats))
                return AccountMatch.Different;

            match = AccountMatch.Same;
        }

        return match;
    }

    // The chat with oneself takes its owner's id, the same for every account of the name.
    private static HashSet<(ConversationKind Kind, string Id)> ChatsWithOthersOf(ImportedAccount account, int part) =>
        [.. account.ChatsByPart[part].Where(chat => chat.Kind != ConversationKind.Private || chat.Id != account.Owner?.Id.Id)];
}

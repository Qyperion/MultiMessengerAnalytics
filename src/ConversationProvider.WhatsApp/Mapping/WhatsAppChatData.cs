using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>What one chat's file tells beyond its texts, authors and times: the sources of WhatsApp write different
/// things, so each chat lists its own, and the provider's profile is the most any of them tells.</summary>
internal static class WhatsAppChatData
{
    /// <summary>Every kind a chat of some source can list.</summary>
    public const ProviderData AtMost =
        ProviderData.Seconds | ProviderData.ReplyLinks | ProviderData.Albums | ProviderData.Edits | ProviderData.Forwards | Calls
        | ProviderData.MemberEvents | ProviderData.Formatting;

    private const ProviderData Calls = ProviderData.Calls | ProviderData.CallKinds | ProviderData.CallDurations;

    // Every source writes a line before an album's photos; Web takes the marks of formatting out of the texts it writes.
    public static ProviderData Of(WhatsAppChat chat, WhatsAppReplies replies, bool isGroup) =>
        (chat.HasSeconds ? ProviderData.Seconds : ProviderData.None)
        | (replies.IsRead ? ProviderData.ReplyLinks : ProviderData.None)
        | ProviderData.Albums
        | (chat.Source != WhatsAppSource.Web ? ProviderData.Formatting : ProviderData.None)
        | (AreEditsToldIn(chat) ? ProviderData.Edits : ProviderData.None)
        | (AreForwardsToldIn(chat) ? ProviderData.Forwards : ProviderData.None)
        | (AreCallsToldIn(chat) ? Calls : ProviderData.None)
        | (isGroup && AreMemberEventsToldIn(chat) ? ProviderData.MemberEvents : ProviderData.None);

    // A member's coming and going is told only where every way of it is known in the file's language for its source:
    // a leave read as none would keep the member forever.
    public static bool AreMemberEventsToldIn(WhatsAppChat chat) =>
        IsKnownInTheFilesLanguage(chat, language => language.MemberAdded)
        && IsKnownInTheFilesLanguage(chat, language => language.JoinedByLink)
        && IsKnownInTheFilesLanguage(chat, language => language.MemberRemoved)
        && IsKnownInTheFilesLanguage(chat, language => language.MemberLeft);

    // iPhone writes every call with its kind and length, in words of its language; Android writes only a missed call,
    // Web a call of no kind.
    public static bool AreCallsToldIn(WhatsAppChat chat) =>
        chat.Source == WhatsAppSource.IPhone && IsKnownInTheFilesLanguage(chat, language => language.VoiceCall);

    // A phone marks an edit in the words of its language, so a chat tells its edits only when the reader knows them in
    // the language the file is written in; else an edit would read as a message never edited.
    private static bool AreEditsToldIn(WhatsAppChat chat) =>
        chat.Source != WhatsAppSource.Web && IsKnownInTheFilesLanguage(chat, language => language.Edited);

    // Web marks a forward at the text's start, in words of its language too, and names neither its source nor its date.
    private static bool AreForwardsToldIn(WhatsAppChat chat) =>
        chat.Source == WhatsAppSource.Web && IsKnownInTheFilesLanguage(chat, language => language.Forwarded);

    private static bool IsKnownInTheFilesLanguage(WhatsAppChat chat, Func<WhatsAppLanguage, SourceWords> words) =>
        chat.Diagnostics.Languages is { Count: > 0 } languages
        && languages.All(code => words(WhatsAppLanguages.OfCode(code))[chat.Source].Items.Count > 0);
}

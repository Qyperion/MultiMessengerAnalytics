using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

internal enum TelegramExportChatType
{
    Unknown,
    Personal,
    Bot,
    SavedMessages,
    Group,
    Channel,

    /// <summary>What Telegram turns a group into once it outgrows a basic one or takes a setting that one lacks — a public
    /// link, the history shown to newcomers, an admin's own rights: it says nothing of the group's size.</summary>
    Supergroup,

    /// <summary>“Replies” or “Verification codes”, where Telegram itself puts answers to the account's comments and codes of
    /// other services.</summary>
    Service,
}

internal static class TelegramExportChatTypes
{
    public static TelegramExportChatType Parse(string? type) => type switch
    {
        "personal_chat" => TelegramExportChatType.Personal,
        "bot_chat" => TelegramExportChatType.Bot,
        "saved_messages" => TelegramExportChatType.SavedMessages,
        "private_group" => TelegramExportChatType.Group,
        "private_channel" or "public_channel" => TelegramExportChatType.Channel,
        "private_supergroup" or "public_supergroup" => TelegramExportChatType.Supergroup,
        "replies" or "verification_codes" => TelegramExportChatType.Service,
        _ => TelegramExportChatType.Unknown,
    };

    extension(TelegramExportChatType type)
    {
        public bool IsGroup => type is TelegramExportChatType.Group or TelegramExportChatType.Supergroup;
    }

    /// <param name="type">Of a chat the reader keeps: neither unknown nor Telegram's own.</param>
    public static ExportChatShape ShapeOf(TelegramExportChatType type) => type switch
    {
        TelegramExportChatType.Personal => ExportChatShape.WithOnePerson,
        TelegramExportChatType.Bot => ExportChatShape.WithBot,
        TelegramExportChatType.SavedMessages => ExportChatShape.WithSelf,
        TelegramExportChatType.Group or TelegramExportChatType.Supergroup => ExportChatShape.Group,
        TelegramExportChatType.Channel => ExportChatShape.Channel,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "No chat of this type is kept."),
    };
}

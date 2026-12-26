using TL;
using TL.Methods;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram;

/// <summary>Telegram with one message in every chat, which serves the same file for whatever is downloaded.</summary>
internal sealed class FileServingClient(MessageMedia? media, byte[] file) : OfflineTelegramClient(_ => null)
{
    /// <summary>The copies asked for, in order: a thumbnail's type, or empty for the file itself.</summary>
    public List<string> Downloaded { get; } = [];

    protected override object Answer(object query)
    {
        switch (query)
        {
            case Messages_GetMessages:
                return new Messages_Messages
                {
                    messages = [new Message { id = 31, peer_id = new PeerUser { user_id = 6 }, media = media }],
                    chats = [],
                    users = [],
                };
            case Upload_GetFile { location: var location }:
                Downloaded.Add(location switch
                {
                    InputDocumentFileLocation document => document.thumb_size ?? string.Empty,
                    InputPhotoFileLocation photo => photo.thumb_size,
                    _ => location.GetType().Name,
                });
                return new Upload_File { type = Storage_FileType.jpeg, bytes = file };
            default:
                return new RpcException(400, "NOT_EXPECTED");
        }
    }
}

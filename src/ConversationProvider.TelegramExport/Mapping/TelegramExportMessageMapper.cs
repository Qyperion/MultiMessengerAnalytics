using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <param name="AuthorUserId">Empty when the author is not a person (a channel, or nobody).</param>
/// <param name="MemberNames">Set for a membership action whose members still have to be matched to ids.</param>
internal readonly record struct ExportMappedMessage(DtoMessage Message, string AuthorUserId, string? AuthorName, string?[]? MemberNames);

/// <summary>Fills each field the way the live Telegram mapping does for the same situation, so one analysis reads
/// both sources alike.</summary>
internal sealed class TelegramExportMessageMapper(TelegramExportChatType chatType, string chatId, TelegramExportDiagnostics diagnostics)
{
    private const string ServiceType = "service";
    private const string MessageType = "message";

    private static readonly long MaxUnixTimeSeconds = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    private readonly string? _ownPeer = TelegramExportPeer.OfChat(chatType, chatId);

    private readonly HashSet<long> _topicIds = [];

    /// <exception cref="TelegramExportFormatException">The file is of a Telegram Desktop that wrote no exact times.</exception>
    public ExportMappedMessage? Map(JsonElement message)
    {
        if (message.Has("date") && !message.Has("date_unixtime"))
            throw new TelegramExportFormatException(TelegramExportFormatProblem.WithoutExactTimes);

        if (message.Int64OrDigitsOf("id") is not { } id || ToUtc(message.Int64OrDigitsOf("date_unixtime")) is not { } date)
            return null;

        var messageId = id.ToString(CultureInfo.InvariantCulture);
        var type = message.StringOf("type");
        if (type == ServiceType)
            return MapService(message, messageId, date);

        if (type is not null && type != MessageType)
            diagnostics.UnknownMessageTypes.Add(type);

        return MapMessage(message, messageId, date);
    }

    private ExportMappedMessage MapMessage(JsonElement message, string messageId, DateTime date)
    {
        var authorPeer = message.StringOf("from_id");
        var reactions = TelegramExportReactions.Read(message);
        var (text, entities) = TelegramExportText.Read(message, diagnostics);
        var isForwarded = message.Has("forwarded_from") || message.Has("forwarded_from_id");
        var isEdit = TelegramExportEditRule.IsEdit(isForwarded, message.Has("inline_bot_buttons"), message.StringOf("edited"), reactions);

        var dto = ExportMessages.Message(
            messageId, AuthorIdOf(authorPeer), date, text, TelegramExportMedia.Read(message, diagnostics), new DtoCall(), reactions.Reactions);
        dto.ForwardInfo = isForwarded
            ? new DtoForwardInfo
            {
                SourceUserId = TelegramExportPeer.UserIdOf(message.StringOf("forwarded_from_id")),
                SourceName = message.StringOf("forwarded_from") ?? string.Empty,
            }
            : null;
        dto.ReplyToMessageId = RepliedMessageId(message);
        dto.EditDate = isEdit ? ToUtc(message.Int64OrDigitsOf("edited_unixtime")) : null;
        dto.Entities = entities;
        // The export names the bot by its username; the API gives its id.
        dto.ViaBotId = (message.StringOf("via_bot") ?? string.Empty).TrimStart('@');
        dto.ViaBotName = message.StringOf("via_bot");
        dto.PostAuthor = message.StringOf("author") ?? string.Empty;
        dto.IsPost = chatType == TelegramExportChatType.Channel;

        return new ExportMappedMessage(dto, TelegramExportPeer.UserIdOf(authorPeer), message.StringOf("from"), MemberNames: null);
    }

    private ExportMappedMessage MapService(JsonElement message, string messageId, DateTime date)
    {
        var actorPeer = message.StringOf("actor_id");
        var actorId = AuthorIdOf(actorPeer);
        var actorUserId = TelegramExportPeer.UserIdOf(actorPeer);
        var action = message.StringOf("action");
        if (action == TelegramExportServiceActions.TopicCreated && message.Int64OrDigitsOf("id") is { } topicId)
            _topicIds.Add(topicId);

        var serviceAction = TelegramExportServiceActions.ReadMembership(action, message, actorId, out var memberNames);
        var call = TelegramExportServiceActions.ReadCall(action, message);
        // Only a call stays attributed; any other service line is no one's message and carries its actor on what it tells.
        var dto = call.Type == DtoCallType.None
            ? ExportMessages.Event(messageId, date, serviceAction)
            : ExportMessages.Message(messageId, actorId, date, string.Empty, new DtoMedia(), call, reactions: []);
        if (serviceAction is null && call.Type == DtoCallType.None)
            dto.ServiceEvent = TelegramExportServiceActions.ReadEvent(action, message, actorUserId);

        if (action is not null && dto.ServiceEvent is { Kind: DtoServiceEventKind.Other } && !TelegramExportServiceActions.IsKnownOther(action))
            diagnostics.UnknownActions.Add(action);

        return new ExportMappedMessage(dto, actorUserId, message.StringOf("actor"), memberNames);
    }

    // The message answered may be of another chat, whose ids would name an unrelated message here. In a supergroup with
    // topics every message of a topic that answers no other one names the line that opened the topic: no answer either.
    private string? RepliedMessageId(JsonElement message)
    {
        if (message.Int64OrDigitsOf("reply_to_message_id") is not { } repliedId || repliedId == 0 || _topicIds.Contains(repliedId))
            return null;

        var repliedPeer = message.StringOf("reply_to_peer_id");
        var isOfThisChat = repliedPeer is null || string.Equals(repliedPeer, _ownPeer, StringComparison.Ordinal);
        return isOfThisChat ? repliedId.ToString(CultureInfo.InvariantCulture) : null;
    }

    // The live provider leaves a channel's own posts without an author; only a post signed by a profile carries one.
    private string AuthorIdOf(string? peer) =>
        chatType == TelegramExportChatType.Channel && string.Equals(peer, _ownPeer, StringComparison.Ordinal)
            ? string.Empty
            : TelegramExportPeer.IdOf(peer);

    private static DateTime? ToUtc(long? unixTimeSeconds) =>
        unixTimeSeconds is { } seconds and >= 0 && seconds <= MaxUnixTimeSeconds
            ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime
            : null;
}

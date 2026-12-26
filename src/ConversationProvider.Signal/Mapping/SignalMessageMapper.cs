using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <summary>A chat item read as far as every message of it shares: what it holds and the one key naming that.</summary>
/// <param name="SentMs">When it was first sent, by its sender's clock: of an edited message, its first version's time. A
/// quote or a pin finds the message by it.</param>
/// <param name="DatedMs"><paramref name="SentMs"/>, but no later than the export: a sender's clock that runs ahead would put
/// the chat's last day in the future.</param>
/// <param name="EditedMs">When its last version was sent, for an edited message, as <paramref name="DatedMs"/>.</param>
internal readonly record struct SignalItem(
    string Kind, JsonElement Content, ulong AuthorRecipientId, long SentMs, long DatedMs, long? EditedMs, bool IsPinned);

/// <summary>A message before it takes its place in its chat.</summary>
/// <param name="Credited">Who wrote it or took the action it records.</param>
internal readonly record struct SignalDraft(DtoMessage Message, DtoUser? Credited);

/// <summary>Fills each field the way the other providers do for the same situation, so one analysis reads all sources
/// alike.</summary>
internal sealed class SignalMessageMapper(SignalPeople people, SignalDiagnostics diagnostics)
{
    private readonly SignalUpdates _updates = new(people, diagnostics);

    /// <returns>Nothing for an item dropped, whose reason is counted; a change of a group may give a message for each
    /// kind of change it holds.</returns>
    public IReadOnlyList<SignalDraft> Map(SignalItem item, SignalChat chat)
    {
        var author = people.AuthorOf(item.AuthorRecipientId);
        var content = item.Content;
        switch (item.Kind)
        {
            case SignalKeys.StandardMessage:
                return [Standard(content, chat, author)];

            case SignalKeys.StickerMessage:
                return [Draft(author, string.Empty, [], content, SignalStickers.Of(content.ObjectOf("sticker")))];

            case SignalKeys.ContactMessage:
                return [Draft(author, string.Empty, [], content, new DtoMedia { Type = DtoMediaType.Contact })];

            case SignalKeys.Poll:
                return [Draft(author, content.StringOf("question") ?? string.Empty, [], content, new DtoMedia { Type = DtoMediaType.Poll })];

            case SignalKeys.DirectStoryReplyMessage:
                return [StoryReply(content, author)];

            // Like a group's event, the trace of a message its author deleted is credited to them, though it is no message;
            // it is counted once kept.
            case SignalKeys.RemoteDeletedMessage:
                return [new SignalDraft(ExportMessages.Unsent(messageId: string.Empty, date: default, author.Id.Id), author)];

            // The item names the message's author, not the admin who deleted it.
            case SignalKeys.AdminDeletedMessage:
                diagnostics.AdminDeletedMessages++;
                return [];

            case SignalKeys.UpdateMessage:
                return _updates.Map(content, item, chat, author);

            // Something was sent that the export does not hold: a photo to view once, a payment, a gift badge.
            case SignalKeys.ViewOnceMessage or SignalKeys.PaymentNotification or SignalKeys.GiftBadge:
                return [Draft(author, string.Empty, [], content, new DtoMedia { Type = DtoMediaType.Other })];

            default:
                diagnostics.UnknownMessageTypes.Add(item.Kind);
                return [];
        }
    }

    /// <summary>A message the reader names and dates once it knows the item's place in the chat.</summary>
    public static DtoMessage MessageOf(string fromId, string text, List<DtoTextEntity> entities, DtoMedia media, DtoCall call, IReadOnlyList<DtoReaction> reactions)
    {
        var message = ExportMessages.Message(messageId: string.Empty, fromId, date: default, text, media, call, reactions);
        message.Entities = entities;
        return message;
    }

    // Several attachments sent together are one message: the export marks no album. The text stays the sender's when a
    // link's preview stands for the message.
    private SignalDraft Standard(JsonElement content, SignalChat chat, DtoUser author)
    {
        content.NoteUnknownKeys(SignalKeys.StandardMessageFields, $"{SignalKeys.StandardMessage}.", diagnostics.UnknownKeys);

        var (text, entities) = SignalText.Read(content.ObjectOf("text"), people, diagnostics);
        if (content.Has("longText"))
            diagnostics.TruncatedTexts++;

        var media = MediaOf(content);
        if (media is null && text.Length == 0)
            media = new DtoMedia { Type = DtoMediaType.Other };

        var draft = Draft(author, text, entities, content, media ?? new DtoMedia());
        draft.Message.ReplyToMessageId = ReplyOf(content.ObjectOf("quote"), chat);
        return draft;
    }

    private DtoMedia? MediaOf(JsonElement content)
    {
        foreach (var attachment in content.ItemsOf("attachments"))
            return SignalMedia.Of(attachment, diagnostics);

        foreach (var preview in content.ItemsOf("linkPreview"))
            return new DtoMedia { Type = DtoMediaType.WebLink, Url = preview.StringOf("url") };

        return null;
    }

    // A quote names its message by the author and the time it was first sent.
    private string? ReplyOf(JsonElement? quote, SignalChat chat)
    {
        if (quote is not { } value)
            return null;

        if (value.MillisecondsOf("targetSentTimestamp") is { } targetSentMs && chat.Find(value.UInt64Of("authorId") ?? 0, targetSentMs) is { } id)
            return id.ToString(CultureInfo.InvariantCulture);

        diagnostics.UnlinkedReplies++;
        return null;
    }

    // An answer to a story is a text, or an emoji alone.
    private SignalDraft StoryReply(JsonElement content, DtoUser author)
    {
        var (text, entities) = (content.StringOf("emoji") ?? string.Empty, new List<DtoTextEntity>());
        if (content.ObjectOf("textReply") is { } reply)
        {
            (text, entities) = SignalText.Read(reply.ObjectOf("text"), people, diagnostics);
            if (reply.Has("longText"))
                diagnostics.TruncatedTexts++;
        }

        var media = text.Length == 0 ? new DtoMedia { Type = DtoMediaType.Other } : new DtoMedia();

        return Draft(author, text, entities, content, media);
    }

    private SignalDraft Draft(DtoUser author, string text, List<DtoTextEntity> entities, JsonElement content, DtoMedia media) =>
        new(MessageOf(author.Id.Id, text, entities, media, new DtoCall(), ReactionsOf(content)), author);

    private IReadOnlyList<DtoReaction> ReactionsOf(JsonElement content) =>
        ExportReactions.Grouped(
            content.ItemsOf("reactions"),
            reaction => reaction.StringOf("emoji") ?? string.Empty,
            reaction => people.AuthorOf(reaction.UInt64Of("authorId") ?? 0).Id.Id);
}

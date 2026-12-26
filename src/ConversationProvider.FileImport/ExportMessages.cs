using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>The rows an import writes, with what every import fills the same way, so one analysis reads every source
/// alike. A format sets what else it tells on the row it gets.</summary>
public static class ExportMessages
{
    /// <summary>A message of someone. Every reaction names who left it, and nothing more can be asked for later.</summary>
    public static DtoMessage Message(
        string messageId, string fromId, DateTime date, string? text, DtoMedia media, DtoCall call, IEnumerable<DtoReaction> reactions) => new()
        {
            MessageId = messageId,
            FromId = fromId,
            Date = date,
            Text = text,
            Media = media,
            Call = call,
            Reactions = [.. reactions],
            ReactorsFetched = true,
            ViaBotId = string.Empty,
            GroupedId = string.Empty,
            PostAuthor = string.Empty,
        };

    /// <summary>A group's event, which stays out of every member's own messages: its people are on its action.</summary>
    /// <param name="action">Null for a line of the service that is no event, kept only as a row of the history.</param>
    public static DtoMessage Event(string messageId, DateTime date, DtoServiceAction? action) => new()
    {
        MessageId = messageId,
        FromId = string.Empty,
        Date = date,
        Text = string.Empty,
        Media = new DtoMedia(),
        Call = new DtoCall(),
        Reactions = [],
        ServiceAction = action,
        ViaBotId = string.Empty,
        GroupedId = string.Empty,
        PostAuthor = string.Empty,
    };

    /// <summary>What is left of a message its author deleted for everyone: who and when, as no one's message.</summary>
    /// <param name="authorId">Empty when the export does not tell who the author is.</param>
    public static DtoMessage Unsent(string messageId, DateTime date, string authorId) => new()
    {
        MessageId = messageId,
        FromId = string.Empty,
        Date = date,
        Text = string.Empty,
        Media = new DtoMedia(),
        Call = new DtoCall(),
        Reactions = [],
        ServiceEvent = new DtoServiceEvent { Kind = DtoServiceEventKind.MessageUnsent, ActorUserId = authorId.Length > 0 ? authorId : null },
        ViaBotId = string.Empty,
        GroupedId = string.Empty,
        PostAuthor = string.Empty,
    };
}

/// <summary>Meta and Signal write one reaction both with and without the emoji presentation selector after it (❤ and
/// ❤️); Telegram, whose reactions the analysis also reads, writes it without.</summary>
public static class ReactionEmoji
{
    private static readonly string PresentationSelector = char.ConvertFromUtf32(0xFE0F);

    public static string Normalized(string emoji) => emoji.Replace(PresentationSelector, string.Empty, StringComparison.Ordinal);
}

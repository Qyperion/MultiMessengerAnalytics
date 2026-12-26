using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Live;

/// <summary>A line of a world's history as a live messenger writes it into a <see cref="DtoMessage"/>: every field the
/// live Telegram mapping fills for the same situation, and nothing a live messenger leaves out.</summary>
internal static class LiveMessages
{
    private const long StickerIdsPerPack = 1000;
    private const long StickerSetAccessHashFactor = 15485863;

    public static DtoMessage Map(LiveChat chat, Entry entry, long id) => entry switch
    {
        Message message => Message(chat, message, id),
        Call call => Call(chat.People, call, id),
        GroupEvent change => GroupEvent(chat.People, change, id),
        Pin pin => Pin(chat, pin, id),
        ChatEvent happened => ChatEvent(chat.People, happened, id),
        _ => throw new ArgumentOutOfRangeException(nameof(entry), entry.GetType().Name, "No live line is known for this entry."),
    };

    /// <summary>A custom emoji goes by its picture's id, as a live messenger names it.</summary>
    public static string EmojiOf(Reaction reaction) =>
        reaction.CustomEmojiId is { } documentId ? LiveAccount.Text(documentId) : reaction.Emoji;

    private static DtoMessage Message(LiveChat chat, Message message, long id)
    {
        var people = chat.People;
        var isPost = chat.Source.Kind == ChatKind.Channel;
        var reactions = message.Reactions.Select(reaction => new DtoReaction
        {
            Emoji = EmojiOf(reaction),
            Count = reaction.Count,
            IsCustomEmoji = reaction.CustomEmojiId is not null,
            ReactorUserIds = NamesInline(chat.Source.Kind) ? [.. reaction.By.Select(people.UserIdOf)] : [],
        }).ToList();

        return new DtoMessage
        {
            MessageId = LiveAccount.Text(id),
            // A channel writes its posts itself: who wrote one is only a signature.
            FromId = isPost ? string.Empty : people.UserIdOf(message.Author),
            Date = message.AtUtc,
            Text = message.Text,
            Media = message.Attachment is { } attachment ? Media(message, attachment) : new DtoMedia(),
            Call = new DtoCall(),
            ReplyToMessageId = message.Answers is { } answered ? LiveAccount.Text(chat.IdOf(answered)) : null,
            EditDate = message.EditedAtUtc,
            Reactions = reactions,
            ReactorsFetched = reactions.Count > 0 && reactions.Sum(reaction => reaction.ReactorUserIds!.Count) == reactions.Sum(reaction => reaction.Count),
            ForwardInfo = message.Forwarded is { } forward
                ? new DtoForwardInfo
                {
                    SourceUserId = forward.From is { } from ? people.UserIdOf(from) : string.Empty,
                    SourceName = forward.FromName,
                    OriginalDate = forward.OriginalAtUtc,
                }
                : null,
            Entities = [.. message.Marks.Select(mark => Entity(people, mark))],
            ViaBotId = message.ViaBot is { } bot ? people.UserIdOf(bot) : string.Empty,
            ViaBotName = message.ViaBot is { } viaBot ? viaBot.Username is { } username ? "@" + username : viaBot.FullName : null,
            GroupedId = message.Album ?? string.Empty,
            IsPinned = chat.IsPinned(message),
            Views = message.Counters?.Views,
            ForwardsCount = message.Counters?.Forwards,
            CommentsCount = message.Counters?.Comments,
            PostAuthor = isPost && chat.Source.SignsPosts ? message.Author.FullName : string.Empty,
            IsPost = isPost,
        };
    }

    // A chat with one person names each reactor at once; a group names them only when asked, and a channel never.
    private static bool NamesInline(ChatKind kind) => kind is ChatKind.Private or ChatKind.Bot or ChatKind.Self;

    private static DtoMedia Media(Message message, Attachment attachment)
    {
        var media = new DtoMedia
        {
            Type = TypeOf(attachment.Kind),
            Size = attachment.SizeBytes ?? 0,
            FileName = attachment.FileName,
            DurationSeconds = attachment.Length?.TotalSeconds ?? 0,
        };

        switch (attachment)
        {
            case { Sticker: { } sticker }:
                media.StickerAltEmoji = sticker.Emoji;
                media.StickerId = StickerIdOf(sticker);
                media.StickerSetId = sticker.Pack.Id;
                media.StickerSetAccessHash = sticker.Pack.Id * StickerSetAccessHashFactor;
                break;
            case { Poll: { } poll }:
                media.Poll = new DtoPoll
                {
                    Question = poll.Question,
                    IsClosed = poll.IsClosed,
                    TotalVoters = poll.Voters,
                    Options = [.. poll.Options.Select(option => new DtoPollOption { Text = option.Text, Voters = option.Voters, IsChosen = option.IsOwnersChoice })],
                };
                break;
            case { Die: var (emoji, value) }:
                media.DiceEmoji = emoji;
                media.DiceValue = value;
                break;
            case { Kind: AttachmentKind.LinkPreview }:
                media.Url = message.Marks.FirstOrDefault(mark => mark.Kind == MarkKind.Link) is { } link
                    ? message.Text.Substring(link.Start, link.Length)
                    : null;
                break;
        }

        return media;
    }

    public static long StickerIdOf(Sticker sticker) => (sticker.Pack.Id * StickerIdsPerPack) + char.ConvertToUtf32(sticker.Emoji, 0) % StickerIdsPerPack;

    private static DtoMediaType TypeOf(AttachmentKind kind) => kind switch
    {
        AttachmentKind.Photo => DtoMediaType.Photo,
        AttachmentKind.Video => DtoMediaType.Video,
        AttachmentKind.VideoMessage => DtoMediaType.VideoMsg,
        AttachmentKind.VoiceMessage => DtoMediaType.VoiceMsg,
        AttachmentKind.Audio => DtoMediaType.Audio,
        AttachmentKind.File => DtoMediaType.File,
        AttachmentKind.Animation => DtoMediaType.Gif,
        AttachmentKind.Sticker => DtoMediaType.Sticker,
        AttachmentKind.Location => DtoMediaType.Geo,
        AttachmentKind.Contact => DtoMediaType.Contact,
        AttachmentKind.Poll => DtoMediaType.Poll,
        AttachmentKind.Die => DtoMediaType.Dice,
        AttachmentKind.LinkPreview => DtoMediaType.WebLink,
        _ => DtoMediaType.Other,
    };

    private static DtoTextEntity Entity(LivePeople people, TextMark mark) => new()
    {
        Type = mark.Kind switch
        {
            MarkKind.Link => DtoTextEntityType.Url,
            MarkKind.HiddenLink => DtoTextEntityType.TextUrl,
            MarkKind.Mention => DtoTextEntityType.Mention,
            MarkKind.NameMention => DtoTextEntityType.MentionName,
            MarkKind.Hashtag => DtoTextEntityType.Hashtag,
            MarkKind.BotCommand => DtoTextEntityType.BotCommand,
            MarkKind.Bold => DtoTextEntityType.Bold,
            MarkKind.Italic => DtoTextEntityType.Italic,
            MarkKind.Code => DtoTextEntityType.Code,
            _ => DtoTextEntityType.Other,
        },
        Offset = mark.Start,
        Length = mark.Length,
        Url = mark.Url ?? string.Empty,
        UserId = mark is { Kind: MarkKind.NameMention, Person: { } person } ? people.UserIdOf(person) : string.Empty,
    };

    // Only a call stays someone's line; any other line of the service carries its actor on what it describes.
    private static DtoMessage Call(LivePeople people, Call call, long id) => Service(id, call.AtUtc, people.UserIdOf(call.Author), message =>
        message.Call = call.Kind == CallKind.Group
            ? new DtoCall { Type = DtoCallType.GroupCall, Duration = SecondsOf(call.Length) }
            : new DtoCall
            {
                Type = call.Kind == CallKind.Video ? DtoCallType.VideoCall : DtoCallType.AudioCall,
                Duration = SecondsOf(call.Length),
                DiscardReason = call.Outcome switch
                {
                    CallOutcome.Missed => DtoCallDiscardReason.Missed,
                    CallOutcome.Declined => DtoCallDiscardReason.Busy,
                    CallOutcome.Dropped => DtoCallDiscardReason.Disconnect,
                    _ => DtoCallDiscardReason.Hangup,
                },
            });

    private static DtoMessage GroupEvent(LivePeople people, GroupEvent change, long id)
    {
        var actor = people.UserIdOf(change.Author);
        List<string> members = [.. change.Members.Select(people.UserIdOf)];
        var action = change.Change switch
        {
            GroupChange.Created or GroupChange.Added => Membership(DtoMembershipEventType.Joined, members, actor),
            GroupChange.JoinedByLink => Membership(DtoMembershipEventType.Joined, [actor], actor),
            GroupChange.Left => Membership(DtoMembershipEventType.Left, [actor], actor),
            GroupChange.Removed => Membership(DtoMembershipEventType.Left, members, actor),
            _ => new DtoServiceAction { Type = DtoMembershipEventType.TitleChanged, NewTitle = change.Title, ActorUserId = actor },
        };
        return Service(id, change.AtUtc, string.Empty, message => message.ServiceAction = action);
    }

    private static DtoServiceAction Membership(DtoMembershipEventType type, List<string> members, string actor) =>
        new() { Type = type, AffectedUserIds = members, ActorUserId = actor };

    private static DtoMessage Pin(LiveChat chat, Pin pin, long id) => Service(id, pin.AtUtc, string.Empty, message =>
        message.ServiceEvent = new DtoServiceEvent
        {
            Kind = DtoServiceEventKind.Pinned,
            ActorUserId = chat.People.UserIdOf(pin.Author),
            TargetMessageId = LiveAccount.Text(chat.IdOf(pin.Pinned)),
        });

    private static DtoMessage ChatEvent(LivePeople people, ChatEvent happened, long id) => Service(id, happened.AtUtc, string.Empty, message =>
        message.ServiceEvent = new DtoServiceEvent
        {
            Kind = happened.Kind switch
            {
                ChatEventKind.PhotoChanged => DtoServiceEventKind.ChatPhotoChanged,
                ChatEventKind.ThemeChanged => DtoServiceEventKind.ThemeChanged,
                ChatEventKind.TimerChanged => DtoServiceEventKind.AutoDeleteTimerChanged,
                ChatEventKind.ScreenshotTaken => DtoServiceEventKind.Screenshot,
                _ => DtoServiceEventKind.GroupCallInvite,
            },
            ActorUserId = people.UserIdOf(happened.Author),
            Value = happened.Timer is { } timer ? LiveAccount.Text(SecondsOf(timer)) : happened.Theme,
        });

    private static DtoMessage Service(long id, DateTime at, string fromId, Action<DtoMessage> describe)
    {
        var message = new DtoMessage
        {
            MessageId = LiveAccount.Text(id),
            FromId = fromId,
            Date = at,
            Media = new DtoMedia(),
            Call = new DtoCall(),
        };
        describe(message);
        return message;
    }

    private static int SecondsOf(TimeSpan length) => (int)Math.Round(length.TotalSeconds, MidpointRounding.AwayFromZero);
}

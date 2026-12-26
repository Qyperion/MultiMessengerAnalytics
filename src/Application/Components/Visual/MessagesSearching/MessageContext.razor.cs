using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;
using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class MessageContextComponent : ComponentBase
{
    public const string TargetElementId = "ctx-target";

    // Both set by the caller on every render.
    [Parameter, EditorRequired] public ConversationSource Source { get; set; } = default!;
    [Parameter, EditorRequired] public ConversationTarget Target { get; set; } = default!;

    // Built in OnParametersSet, which runs before every render.
    protected ConversationWindow Window { get; private set; } = default!;

    private ConversationSource? _windowSource;
    private ConversationTarget? _windowTarget;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_windowSource, Source) && ReferenceEquals(_windowTarget, Target))
            return;

        _windowSource = Source;
        _windowTarget = Target;
        Window = ConversationWindow.Around(Source, Target.MessageId, Target.Before, Target.After);
    }

    protected void ShowEarlier() => Window = Window.WithEarlier();

    protected void ShowLater() => Window = Window.WithLater();

    protected string EarlierText => $"Show {ConversationWindow.Step} earlier {ItemsNoun}";

    protected string LaterText => $"Show {ConversationWindow.Step} later {ItemsNoun}";

    protected string NotLoadedText => $"This {ItemNoun} is not in the loaded history.";

    private string ItemNoun => Source.IsChannel ? "post" : "message";

    private string ItemsNoun => Source.IsChannel ? "posts" : "messages";

    protected static string DayText(ConversationItem item) => item.NewDay is { } day
        ? ConversationLabels.Day(day) + (item.Pause is { } pause ? $" · {pause}" : string.Empty)
        : string.Empty;

    protected string MessageClass(ConversationItem item)
    {
        var classes = Source.IsOwn(item.Message) ? "ctx-msg ctx-msg--own" : "ctx-msg";
        if (item.SenderChanged)
            classes += " ctx-msg--first";
        if (item.IsTarget)
            classes += " ctx-msg--target";
        if (MarksAuthors)
            classes += " ctx-msg--marked";
        return classes;
    }

    protected bool NamesSenders => !Source.IsChannel;

    protected bool ShowsSender(ConversationItem item) => NamesSenders && item.SenderChanged && !Source.IsOwn(item.Message);

    // A group's members stand apart by a circle at the start of each run; a private chat has its two sides for that.
    private bool MarksAuthors => Source.IsGroup;

    protected bool ShowsAuthorMark(ConversationItem item) => MarksAuthors && item.SenderChanged;

    /// <summary>The first letter of a member's name; null where it has none, such as a number, emoji alone or a member
    /// without a name, which get the person glyph instead.</summary>
    protected string? AuthorInitialOf(string userId)
    {
        var name = Source.NameOf(userId);
        if (MemberDisplayName.NamelessIdOf(name, userId) is not null)
            return null;

        var letter = name.FirstOrDefault(char.IsLetter);
        return letter == default ? null : char.ToUpper(letter, CultureInfo.CurrentCulture).ToString();
    }

    protected string? SignatureOf(Message message) =>
        Source.IsChannel && !string.IsNullOrEmpty(message.PostAuthor) ? message.PostAuthor : null;

    protected static string? ViewsOf(Message message) => message.Views is { } views ? NumberFormat.Integer(views) : null;

    protected string? ServiceLineOf(Message message)
    {
        if (!ConversationLabels.IsServiceLine(message))
            return null;

        var line = ConversationLabels.ServiceLine(message, Source.Names);
        return message.ServiceAction is null ? $"{line} · {DateFormat.Time(message.Date)}" : line;
    }

    /// <summary>A sticker the provider can be asked to draw; null for one known only by its emoji.</summary>
    protected (long Id, MessagePlace Place)? StickerOf(Message message) =>
        Source.Tells(SourceData.StickerPacks) && Source.Conversation is var (kind, conversationId)
        && message.Media is { Type: MediaType.Sticker, StickerId: { } stickerId }
            ? (stickerId, new MessagePlace(kind, conversationId, message.MessageId))
            : null;

    /// <summary>Null where the source keeps only that a message was a poll.</summary>
    protected Poll? PollOf(Message message) => TellsPolls ? message.Media.Poll : null;

    private bool TellsPolls => Source.Tells(SourceData.Polls);

    protected static string PollCaptionOf(Poll poll) =>
        PollOptionBars.KindsOf(poll) is { Length: > 0 } kinds ? $"Poll · {kinds}" : "Poll";

    protected static string? PollVotersOf(Poll poll) =>
        poll.TotalVoters is { } voters ? $"{NumberFormat.Integer(voters)} voted" : null;

    protected static Icon AttachmentIcon(Message message) =>
        message.Call.Type == CallType.None ? Fas.Paperclip : Fas.Phone;

    protected IReadOnlyList<TextSegment> SegmentsOf(ConversationItem item) =>
        item.IsTarget && Target.Highlight is { Count: > 0 } highlight
            ? highlight
            : [TextSegment.Plain(item.Message.Text)];

    protected static IEnumerable<string> ReactionsOf(Message message) =>
        message.Reactions.RankByEmoji().Select(reaction =>
            $"{(reaction.IsCustomEmoji ? ReactionLabel.CustomEmojiLabel : reaction.Emoji)} {NumberFormat.Integer(reaction.Count)}");

    protected static string TimeText(Message message) =>
        (message.EditDate is not null ? "edited " : string.Empty) + DateFormat.Time(message.Date);
}

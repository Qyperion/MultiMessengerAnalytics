using MultiMessengerAnalytics.Application.Services.Export.Models;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MultiMessengerAnalytics.Application.Services.Export;

public class ExportService : IExportService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task WriteMessagesJsonAsync(
        Stream destination,
        string dialogId,
        string dialogName,
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        ZoneTimeline zones,
        CancellationToken cancellationToken = default)
    {
        var exportData = new ExportedDialog
        {
            DialogId = dialogId,
            DialogName = dialogName,
            ExportedAt = DateTime.UtcNow,
            TimeZone = zones.Default.Id,
            TimeZonePeriods = zones.Periods is { Count: > 0 } periods
                ? periods.Select(period => new ExportedZonePeriod
                {
                    FirstDay = period.FirstDay,
                    LastDay = period.LastDay,
                    TimeZone = period.Zone.Id,
                }).ToList()
                : null,
            TotalMessages = messages.Count,
            Users = users.Select(u => new ExportedUser
            {
                Id = u.Id,
                FirstName = u.FirstName,
                LastName = u.LastName
            }).ToList(),
            Messages = messages.Select(ToExportedMessage).ToList()
        };

        // Streamed: no giant intermediate string, and the bytes leave in chunks, not one large SignalR frame.
        await JsonSerializer.SerializeAsync(destination, exportData, JsonOptions, cancellationToken).ConfigureAwait(false);
    }

    private static ExportedMessage ToExportedMessage(Message message) => new()
    {
        MessageId = message.MessageId,
        FromId = message.FromId,
        Date = message.Date,
        Text = message.Text,
        IsForwarded = message.IsForwarded,
        ReplyToMessageId = NullIfEmpty(message.ReplyToMessageId),
        EditDate = message.EditDate,
        ServiceEvent = ToExportedServiceEvent(message),
        MediaType = message.Media.Type.ToString(),
        CallType = message.Call is { Type: not Domain.Models.CallType.None } call ? call.Type.ToString() : null,
        CallDuration = message.Call?.Duration > 0 ? message.Call.Duration : null,
        Reactions = message.Reactions is { Count: > 0 } reactions
            ? reactions.Select(r => new ExportedReaction
            {
                Emoji = r.Emoji,
                Count = r.Count,
                IsCustomEmoji = r.IsCustomEmoji,
                ReactorUserIds = r.ReactorUserIds is { Count: > 0 } ids ? ids.ToList() : null,
            }).ToList()
            : null,
        MediaDurationSeconds = message.Media.DurationSeconds > 0 ? message.Media.DurationSeconds : null,
        MediaFileName = NullIfEmpty(message.Media.FileName),
        MediaUrl = NullIfEmpty(message.Media.Url),
        MediaSizeBytes = message.Media.Size.Bytes > 0 ? message.Media.Size.Bytes : null,
        StickerEmoji = NullIfEmpty(message.Media.StickerAltEmoji),
        StickerSetId = message.Media.StickerSetId?.ToString(CultureInfo.InvariantCulture),
        DiceEmoji = NullIfEmpty(message.Media.DiceEmoji),
        DiceValue = message.Media.DiceValue > 0 ? message.Media.DiceValue : null,
        Poll = message.Media.Poll is { } poll ? ToExportedPoll(poll) : null,
        CallDiscardReason = message.Call is { DiscardReason: not CallDiscardReason.None }
            ? message.Call.DiscardReason.ToString()
            : null,
        Forward = message.ForwardInfo is { } forward ? ToExportedForward(forward) : null,
        Entities = message.Entities is { Count: > 0 } entities
            ? entities.Select(e => new ExportedTextEntity
            {
                Type = e.Type.ToString(),
                Offset = e.Offset,
                Length = e.Length,
                Url = NullIfEmpty(e.Url),
                UserId = NullIfEmpty(e.UserId),
            }).ToList()
            : null,
        ViaBotId = NullIfEmpty(message.ViaBotId),
        ViaBotName = NullIfEmpty(message.ViaBotName),
        GroupedId = NullIfEmpty(message.GroupedId),
        IsPinned = message.IsPinned ? true : null,
        Views = message.Views,
        ForwardsCount = message.ForwardsCount,
        CommentsCount = message.CommentsCount,
        PostAuthor = NullIfEmpty(message.PostAuthor),
        IsPost = message.IsPost ? true : null,
    };

    private static ExportedForwardInfo ToExportedForward(ForwardInfo forward) => new()
    {
        SourceUserId = NullIfEmpty(forward.SourceUserId),
        SourceName = NullIfEmpty(forward.SourceName),
        OriginalDate = forward.OriginalDate == default ? null : forward.OriginalDate,
    };

    private static ExportedPoll ToExportedPoll(Poll poll) => new()
    {
        Question = poll.Question,
        IsClosed = poll.IsClosed,
        IsQuiz = poll.IsQuiz,
        IsMultipleChoice = poll.IsMultipleChoice,
        TotalVoters = poll.TotalVoters,
        Options = poll.Options.Select(option => new ExportedPollOption
        {
            Text = option.Text,
            Voters = option.Voters,
            IsChosen = option.IsChosen,
        }).ToList(),
    };

    private static ExportedServiceEvent? ToExportedServiceEvent(Message message) => message switch
    {
        { ServiceAction: { } action } => new ExportedServiceEvent
        {
            Kind = action.Type.ToString(),
            ActorUserId = NullIfEmpty(action.ActorUserId),
            AffectedUserIds = action.AffectedUserIds is { Count: > 0 } affected ? affected.ToList() : null,
            NewTitle = NullIfEmpty(action.NewTitle),
        },
        { ServiceEvent: { } serviceEvent } => new ExportedServiceEvent
        {
            Kind = serviceEvent.Kind.ToString(),
            ActorUserId = NullIfEmpty(serviceEvent.ActorUserId),
            Value = NullIfEmpty(serviceEvent.Value),
            TargetMessageId = NullIfEmpty(serviceEvent.TargetMessageId),
        },
        _ => null,
    };

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}

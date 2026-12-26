namespace MultiMessengerAnalytics.Application.Services.Export.Models;

public class ExportedDialog
{
    public string DialogId { get; set; } = string.Empty;
    public string DialogName { get; set; } = string.Empty;

    /// <summary>In UTC, unlike every other date of the file, which is in <see cref="TimeZone"/>.</summary>
    public DateTime ExportedAt { get; set; }

    public string? TimeZone { get; set; }

    /// <summary>The days whose dates are in another zone.</summary>
    public List<ExportedZonePeriod>? TimeZonePeriods { get; set; }

    public int TotalMessages { get; set; }
    public List<ExportedUser> Users { get; set; } = [];
    public List<ExportedMessage> Messages { get; set; } = [];
}

public class ExportedZonePeriod
{
    public DateOnly FirstDay { get; set; }
    public DateOnly LastDay { get; set; }
    public string TimeZone { get; set; } = string.Empty;
}

public class ExportedUser
{
    public string Id { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}

public class ExportedMessage
{
    public string MessageId { get; set; } = string.Empty;
    public string FromId { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string? Text { get; set; }
    public bool IsForwarded { get; set; }
    public string? MediaType { get; set; }
    public string? CallType { get; set; }
    public int? CallDuration { get; set; }

    // Optional fields stay null and so out of the JSON, keeping the base shape BenchmarkDataLoader also reads.
    public List<ExportedReaction>? Reactions { get; set; }

    public string? ReplyToMessageId { get; set; }
    public DateTime? EditDate { get; set; }
    public ExportedServiceEvent? ServiceEvent { get; set; }

    public double? MediaDurationSeconds { get; set; }
    public string? MediaFileName { get; set; }
    public string? MediaUrl { get; set; }
    public long? MediaSizeBytes { get; set; }
    public string? StickerEmoji { get; set; }

    /// <summary>A string, as every other id of the file: a number this long loses digits in a JavaScript reader.</summary>
    public string? StickerSetId { get; set; }

    public string? DiceEmoji { get; set; }
    public int? DiceValue { get; set; }
    public ExportedPoll? Poll { get; set; }
    public string? CallDiscardReason { get; set; }
    public ExportedForwardInfo? Forward { get; set; }
    public List<ExportedTextEntity>? Entities { get; set; }

    /// <inheritdoc cref="MultiMessengerAnalytics.Domain.Models.Message.ViaBotId"/>
    public string? ViaBotId { get; set; }

    public string? ViaBotName { get; set; }

    public string? GroupedId { get; set; }
    public bool? IsPinned { get; set; }

    public int? Views { get; set; }
    public int? ForwardsCount { get; set; }
    public int? CommentsCount { get; set; }
    public string? PostAuthor { get; set; }
    public bool? IsPost { get; set; }
}

/// <summary>What a service line tells: a join, a leave, a rename or any other event of the chat. Calls stay in their
/// own fields.</summary>
public class ExportedServiceEvent
{
    public string Kind { get; set; } = string.Empty;
    public string? ActorUserId { get; set; }
    public List<string>? AffectedUserIds { get; set; }
    public string? NewTitle { get; set; }

    /// <inheritdoc cref="MultiMessengerAnalytics.Domain.Models.MessageServiceEvent.Value"/>
    public string? Value { get; set; }

    public string? TargetMessageId { get; set; }
}

/// <inheritdoc cref="MultiMessengerAnalytics.Domain.Models.Poll"/>
public class ExportedPoll
{
    public string Question { get; set; } = string.Empty;
    public bool IsClosed { get; set; }
    public bool IsQuiz { get; set; }
    public bool IsMultipleChoice { get; set; }

    /// <inheritdoc cref="MultiMessengerAnalytics.Domain.Models.Poll.TotalVoters"/>
    public int? TotalVoters { get; set; }

    public List<ExportedPollOption> Options { get; set; } = [];
}

public class ExportedPollOption
{
    public string Text { get; set; } = string.Empty;

    /// <inheritdoc cref="MultiMessengerAnalytics.Domain.Models.PollOption.Voters"/>
    public int? Voters { get; set; }

    /// <inheritdoc cref="MultiMessengerAnalytics.Domain.Models.PollOption.IsChosen"/>
    public bool IsChosen { get; set; }
}

public class ExportedForwardInfo
{
    public string? SourceUserId { get; set; }
    public string? SourceName { get; set; }
    public DateTime? OriginalDate { get; set; }
}

public class ExportedTextEntity
{
    public string Type { get; set; } = string.Empty;
    public int Offset { get; set; }
    public int Length { get; set; }
    public string? Url { get; set; }
    public string? UserId { get; set; }
}

public class ExportedReaction
{
    public string Emoji { get; set; } = string.Empty;
    public int Count { get; set; }
    public bool IsCustomEmoji { get; set; }

    public List<string>? ReactorUserIds { get; set; }
}

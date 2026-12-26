using System.Diagnostics.CodeAnalysis;

namespace MultiMessengerAnalytics.Domain.Models;

public class Message
{
    public string MessageId { get; set; } = string.Empty;
    public string FromId { get; set; } = string.Empty;
    public bool IsForwarded { get; set; }

    /// <summary>
    /// Providers emit UTC; the provider→domain boundary projects it once into the user's selected time zone, so every
    /// hour, day, week and month is counted there — mixing zones would shift counts around the day boundary.
    /// </summary>
    public DateTime Date { get; set; }
    public string? Text { get; set; }

    /// <summary>The single text-message rule every text statistic builds on.</summary>
    [MemberNotNullWhen(true, nameof(Text))]
    public bool IsTextMessage => !IsForwarded && !string.IsNullOrWhiteSpace(Text);

    public Media Media { get; set; } = new();
    public Call Call { get; set; } = new();
    public string? ReplyToMessageId { get; set; }
    public DateTime? EditDate { get; set; }
    public IList<Reaction> Reactions { get; set; } = [];

    /// <summary>Non-null only for a service message, which carries an empty <see cref="FromId"/>.</summary>
    public MessageServiceAction? ServiceAction { get; set; }

    /// <summary>Set only on a service line that <see cref="ServiceAction"/> and <see cref="Call"/> do not describe.</summary>
    public MessageServiceEvent? ServiceEvent { get; set; }

    /// <summary>What a dialog counts as a message: a service message (a member event, a rename) is no one's, so no count
    /// of a dialog's messages takes it. A channel's own posts carry no author either, and its analysis counts them all.</summary>
    public bool IsAuthored => !string.IsNullOrEmpty(FromId);

    public ForwardInfo? ForwardInfo { get; set; }

    public IList<TextEntity> Entities { get; set; } = [];

    /// <summary>The bot's numeric id, except in a chat imported from a Telegram Desktop export: the export names the bot
    /// only by its username, which this then holds without the "@".</summary>
    public string ViaBotId { get; set; } = string.Empty;

    /// <summary>The bot's "@username", or its name when it has none; empty when unknown.</summary>
    public string ViaBotName { get; set; } = string.Empty;

    /// <summary>Shared by the messages of one album; empty = none.</summary>
    public string GroupedId { get; set; } = string.Empty;

    public bool IsPinned { get; set; }

    // Channel-post counters: null off channel posts, snapshots as of the fetch.

    public int? Views { get; set; }

    /// <summary>Outbound shares of this post, unlike the inbound <see cref="IsForwarded"/>.</summary>
    public int? ForwardsCount { get; set; }

    /// <summary>Null = no comment section, 0 = an empty one.</summary>
    public int? CommentsCount { get; set; }

    /// <summary>A display name, not an id; <see cref="FromId"/> wins when set.</summary>
    public string PostAuthor { get; set; } = string.Empty;

    public bool IsPost { get; set; }

    /// <summary>The same message answering nothing; its lists stay shared, as no analysis changes a message.</summary>
    public Message WithoutReply()
    {
        var copy = (Message)MemberwiseClone();
        copy.ReplyToMessageId = null;
        return copy;
    }

    /// <summary>The same message holding another call; its lists stay shared, as in <see cref="WithoutReply"/>.</summary>
    public Message WithCall(Call call)
    {
        var copy = (Message)MemberwiseClone();
        copy.Call = call;
        return copy;
    }

    public override bool Equals(object? obj)
    {
        if (obj is null)
            return false;
        if (ReferenceEquals(this, obj))
            return true;
        if (obj.GetType() != GetType())
            return false;
        return Equals((Message)obj);
    }

    public override int GetHashCode()
        => MessageId is null ? 0 : StringComparer.Ordinal.GetHashCode(MessageId);

    protected bool Equals(Message other)
        => other is not null && string.Equals(MessageId, other.MessageId, StringComparison.Ordinal);
}
